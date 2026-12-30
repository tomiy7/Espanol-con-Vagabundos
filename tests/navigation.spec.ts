import { expect, test } from '@playwright/test';
import { AUTH, loginAs, mock, newStudent, seed } from './helpers';

const s = seed();

test('header linkovi gosta vode na prave strane', async ({ page }) => {
  const nav = page.getByRole('navigation', { name: 'Glavna navigacija' });
  for (const [name, url] of [['Kursevi', /\/courses$/], ['Prijava na kurs', /\/enrollment$/], ['Prijava', /\/login$/], ['Registracija', /\/register$/]] as const) {
    await page.goto('/');
    await nav.getByRole('link', { name, exact: true }).click();
    await expect(page).toHaveURL(url);
  }
});

test('„O nama” sa druge strane dovodi sekciju u vidno polje', async ({ page }) => {
  await page.goto('/courses');
  await page.getByRole('navigation', { name: 'Glavna navigacija' }).getByRole('link', { name: 'O nama' }).click();
  await expect(page).toHaveURL(/#o-nama$/);
  await expect(page.locator('#o-nama h2').first()).toBeInViewport();
});

test('footer: svi interni linkovi rade, spoljni su bezbedni', async ({ page, request }) => {
  await page.goto('/');
  const links = page.locator('footer a');
  for (const link of await links.all()) {
    const href = (await link.getAttribute('href'))!;
    if (href.startsWith('/')) expect.soft((await request.get(href)).status(), href).toBe(200);
    else {
      expect.soft(await link.getAttribute('target'), href).toBe('_blank');
      expect.soft(await link.getAttribute('rel'), href).toContain('noopener');
    }
  }
});

test.describe('meni naloga', () => {
  for (const [role, items] of [['student', ['Moj nalog']], ['professor', ['Moj nalog', 'Profesorski panel']], ['admin', ['Moj nalog', 'Admin panel']]] as const) {
    test(`${role}: stavke, Escape i klik van menija`, async ({ page }) => {
      await loginAs(page, s[role]);
      await page.goto('/courses');
      const button = page.getByRole('button', { name: /^Vagabund/ });
      await button.click();
      await expect(page.locator('#account-menu a')).toHaveText([...items]);
      await page.keyboard.press('Escape');
      await expect(page.locator('#account-menu')).toBeHidden();
      await button.click();
      await page.mouse.click(300, 600);
      await expect(page.locator('#account-menu')).toBeHidden();
    });
  }
  test('odjava briše tokene i vodi na početnu', async ({ page }) => {
    await loginAs(page, s.student);
    await page.goto('/courses');
    await page.getByRole('button', { name: /^Vagabunda/ }).click();
    await page.getByRole('button', { name: 'Odjavi se' }).click();
    await expect(page).toHaveURL(/3100\/$/);
    await expect(page.getByRole('link', { name: 'Registracija' })).toBeVisible();
    expect(await page.evaluate(() => [localStorage.accessToken, localStorage.refreshToken])).toEqual([undefined, undefined]);
  });
  test('[BUG-11] odjava poništava refresh token na serveru (POST /auth/logout)', async ({ page }) => {
    await loginAs(page, s.student);
    const calls = await mock(page, `${AUTH}/auth/logout`, { json: {} }, 'POST');
    await page.goto('/courses');
    await page.getByRole('button', { name: /^Vagabunda/ }).click();
    await page.getByRole('button', { name: 'Odjavi se' }).click();
    await expect(page.getByRole('link', { name: 'Registracija' })).toBeVisible();
    await page.waitForTimeout(500);
    expect(calls).toHaveLength(1);
  });
  test('odjava sa strane „Moj nalog”', async ({ page }) => {
    await loginAs(page, s.student);
    await page.goto('/my-account');
    await page.locator('main').getByRole('button', { name: 'Odjavi se' }).click();
    await expect(page).toHaveURL(/3100\/$/);
  });
});

test('[BUG-11] istekao access token se obnavlja refresh tokenom', async ({ page }) => {
  // Kurs traje mesecima, a access token na produkciji 30 min; refresh token (60 dana) se cuva, ali se ne koristi.
  const part = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  await loginAs(page, { accessToken: `${part({ alg: 'HS256' })}.${part({ sub: s.student.id, exp: 1 })}.x`, refreshToken: s.student.refreshToken });
  const calls = await mock(page, `${AUTH}/auth/refresh`, { json: { accessToken: s.student.accessToken, refreshToken: 'novi' } }, 'POST');
  await page.goto('/my-account');
  await page.waitForTimeout(1500);
  expect(calls.length).toBeGreaterThan(0);
});

test.describe('[BUG-11] obnavljanje sesije', () => {
  const part = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  const expired = `${part({ alg: 'HS256' })}.${part({ sub: '1', exp: 1 })}.x`;
  const stored = (page: import('@playwright/test').Page) => page.evaluate(() => localStorage.getItem('refreshToken'));

  test('pravi API: istekla sesija se obnovi, korisnik ostaje na strani, token je zamenjen', async ({ page, request }) => {
    const u = await newStudent(request);
    await loginAs(page, { accessToken: expired, refreshToken: u.refreshToken });
    await page.goto('/my-account');
    await expect(page.getByText(u.email)).toBeVisible();
    await expect(page).toHaveURL(/my-account$/);
    expect(await stored(page)).not.toBe(u.refreshToken);
  });

  test('pravi API: dva taba istovremeno ne odjavljuju korisnika', async ({ page, context, request }) => {
    const u = await newStudent(request);
    await page.goto('/robots.txt');
    await page.evaluate(([a, r]) => { localStorage.setItem('accessToken', a); localStorage.setItem('refreshToken', r); }, [expired, u.refreshToken]);
    const second = await context.newPage();
    await Promise.all([page.goto('/my-account'), second.goto('/my-account')]);
    for (const tab of [page, second]) await expect(tab.getByText(u.email)).toBeVisible();
  });

  test('pravi API: posle odjave refresh token više ne važi', async ({ page, request }) => {
    const u = await newStudent(request);
    await loginAs(page, u);
    await page.goto('/my-account');
    const done = page.waitForResponse((r) => r.url() === `${AUTH}/auth/logout` && r.request().method() === 'POST');
    await page.locator('main').getByRole('button', { name: 'Odjavi se' }).click();
    expect((await done).status()).toBe(200);
    expect((await request.post(`${AUTH}/auth/refresh`, { data: { refreshToken: u.refreshToken } })).status()).toBe(401);
  });

  test('server odbije refresh token: odjava i prijava', async ({ page }) => {
    await loginAs(page, { accessToken: expired, refreshToken: 'nevazeci' });
    await page.goto('/my-account');
    await expect(page).toHaveURL(/\/login$/);
    expect(await stored(page)).toBeNull();
  });

  test('server privremeno ne radi: refresh token ostaje sačuvan, bez zahteva u krug', async ({ page }) => {
    await loginAs(page, { accessToken: expired, refreshToken: 'r1' });
    const calls = await mock(page, `${AUTH}/auth/refresh`, { status: 500, json: {} }, 'POST');
    await page.goto('/my-account');
    await expect(page).toHaveURL(/\/login$/);
    await page.waitForTimeout(1500);
    expect(await stored(page)).toBe('r1');
    expect(calls).toHaveLength(1);
  });
});

test('[BUG-16] pozdrav na „Moj nalog” isti je kao u headeru (Vagabunda)', async ({ page }) => {
  await loginAs(page, s.student);
  await page.goto('/my-account');
  await expect(page.getByRole('button', { name: 'Vagabunda Qastudent' })).toBeVisible();
  await expect(page.locator('h1')).toHaveText(/Zdravo, Vagabunda Qastudent/);
});

test.describe('kontakt modal', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/');
    await page.getByRole('button', { name: 'Kontaktiraj nas.' }).click();
    await expect(page.getByRole('dialog')).toBeVisible();
  });
  test('zatvaranje: X, Escape, klik na pozadinu', async ({ page }) => {
    const dialog = page.getByRole('dialog');
    const open = page.getByRole('button', { name: 'Kontaktiraj nas.' });
    await dialog.getByRole('button', { name: 'Zatvori' }).click();
    await expect(dialog).toBeHidden();
    await open.click(); await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await open.click(); await page.mouse.click(5, 5);
    await expect(dialog).toBeHidden();
    expect(await page.evaluate(() => document.body.style.overflow)).toBe('');
  });
  test('[BUG-12] fokus ulazi u modal pri otvaranju', async ({ page }) => {
    expect(await page.evaluate(() => Boolean(document.activeElement?.closest('[role=dialog]')))).toBe(true);
  });
  test('[BUG-12] Tab ne izlazi iz modala', async ({ page }) => {
    await page.getByRole('dialog').locator('[name=name]').focus();
    for (let i = 0; i < 8; i++) {
      await page.keyboard.press('Tab');
      expect(await page.evaluate(() => Boolean(document.activeElement?.closest('[role=dialog]'))), `Tab ${i + 1}`).toBe(true);
    }
  });
});
