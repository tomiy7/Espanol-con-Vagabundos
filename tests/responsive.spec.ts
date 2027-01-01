import { expect, test, type Page } from '@playwright/test';
import { AUTH, loginAs, mock, seed, type Role } from './helpers';

const s = seed();
const WIDTHS = [320, 768, 1024, 1440, 2560];
const PAGES: [Role | 'guest', string][] = [
  ['guest', '/'], ['guest', '/courses'], ['guest', `/courses/${s.courseId}`], ['guest', '/enrollment'], ['guest', '/login'], ['guest', '/register'],
  ['guest', '/forgot-password'], ['guest', '/reset-password?token=x'], ['guest', '/verify-email'], ['guest', '/uslovi-koriscenja'], ['guest', '/politika-privatnosti'], ['guest', '/nema-strane'],
  ['student', '/my-account'], ['active', '/my-account'], ['active', `/courses/${s.courseId}`], ['active', `/courses/${s.courseId}/lessons/${s.lessons[0].id}`], ['student', '/enrollment'],
  ['professor', '/professor/groups'], ['professor', '/professor/payments'], ['professor', `/professor/groups/${s.activeGroup}`],
  ['admin', '/admin/payments'], ['admin', '/admin/groups'], ['admin', `/admin/groups/${s.openGroup}`], ['admin', '/admin/users'],
];

async function layoutProblems(page: Page) {
  return page.evaluate(() => {
    const W = document.documentElement.clientWidth;
    const out: string[] = [];
    if (document.documentElement.scrollWidth > W + 1) out.push(`horizontalni skrol: ${document.documentElement.scrollWidth} > ${W}`);
    const visible = (e: Element) => { const b = e.getBoundingClientRect(); return b.width > 0 && b.height > 0 && getComputedStyle(e).visibility !== 'hidden'; };
    const name = (e: Element) => `${e.tagName.toLowerCase()}${e.id ? '#' + e.id : ''} „${(e.textContent || '').trim().slice(0, 25)}”`;
    for (const e of document.querySelectorAll('a,button,input,select,textarea,h1,h2,h3,p,img')) {
      if (!visible(e)) continue;
      const b = e.getBoundingClientRect();
      if (b.right > W + 1 || b.left < -1) out.push(`van ekrana: ${name(e)}`);
      // Kontrola koja viri iz svoje kartice.
      const card = e.matches('input,select,textarea,button') ? e.closest('form')?.parentElement ?? e.closest('form') : null;
      if (card) {
        const c = card.getBoundingClientRect(); const pad = parseFloat(getComputedStyle(card).paddingRight);
        if (b.right > c.right - pad + 1) out.push(`izlazi iz kartice: ${name(e)} za ${Math.round(b.right - c.right + pad)}px`);
      }
    }
    const controls = [...document.querySelectorAll('header a, header button, main a, main button, main input, main select, main textarea')].filter(visible);
    for (let i = 0; i < controls.length; i++) for (let j = i + 1; j < controls.length; j++) {
      const [x, y] = [controls[i], controls[j]];
      if (x.contains(y) || y.contains(x) || !!x.closest('header') !== !!y.closest('header')) continue;
      // getClientRects: link prelomljen u dva reda ima dva okvira (jedan zajednicki daje lazno preklapanje).
      const hit = [...x.getClientRects()].some((a) => [...y.getClientRects()].some((b) => Math.min(a.right, b.right) - Math.max(a.left, b.left) > 2 && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > 2));
      if (hit) out.push(`preklapanje: ${name(x)} i ${name(y)}`);
    }
    return out;
  });
}

for (const [role, route] of PAGES) {
  const label = route.replace(/[0-9a-f-]{36}/g, ':id');
  for (const width of WIDTHS) {
    const bug = width === 320 && (route === '/register' || route.startsWith('/admin/groups/')) ? '[BUG-06] ' : '';
    test(`${bug}${width}px ${role} ${label}`, async ({ page }) => {
      await page.setViewportSize({ width, height: 900 });
      if (role !== 'guest') await loginAs(page, s[role]);
      await page.goto(route);
      await expect(page.locator('h1').first()).toBeVisible();
      await page.waitForLoadState('networkidle');
      expect(await layoutProblems(page)).toEqual([]);
    });
  }
}

const part = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
const longName = { accessToken: `${part({ alg: 'HS256' })}.${part({ sub: '1', role: 'student', gender: 'Female', firstName: 'Aleksandra-Anastasija Maksimilijana Konstantinović', exp: 4102444800 })}.x`, refreshToken: 'x' };
for (const width of WIDTHS) {
  test(`${width === 768 ? '[BUG-06] ' : ''}${width}px header sa najdužim dozvoljenim imenom (50 znakova)`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await loginAs(page, longName);
    await page.goto('/courses');
    await expect(page.locator('header').getByRole('button').first()).toBeVisible();
    expect(await layoutProblems(page)).toEqual([]);
  });
}
test('[BUG-06] 640px gost: header staje na ekran', async ({ page }) => {
  await page.setViewportSize({ width: 640, height: 900 });
  await page.goto('/courses');
  await expect(page.locator('header').getByRole('link', { name: 'Registracija' })).toBeVisible();
  expect(await layoutProblems(page)).toEqual([]);
});
test('[BUG-06] 640px (prelom sa mobilnog na desktop meni): header staje na ekran', async ({ page }) => {
  await page.setViewportSize({ width: 640, height: 900 });
  await loginAs(page, s.student);
  await page.goto('/courses');
  await expect(page.getByRole('button', { name: /^Vagabunda/ })).toBeVisible();
  expect(await layoutProblems(page)).toEqual([]);
});

for (const width of WIDTHS) {
  test(`${width}px: sve funkcije menija su dostupne`, async ({ page }) => {
    await page.setViewportSize({ width, height: 700 });
    await loginAs(page, s.admin);
    await page.goto('/');
    const header = page.locator('header');
    if (width < 640) await header.getByRole('button', { name: 'Meni' }).click();
    else await header.getByRole('button', { name: /^Vagabunda/ }).click();
    for (const name of ['O nama', 'Kursevi', 'Prijava na kurs', 'Moj nalog', 'Admin panel']) await expect(header.getByRole('link', { name, exact: true })).toBeInViewport();
    await expect(header.getByRole('button', { name: 'Odjavi se' })).toBeInViewport();
    await header.getByRole('link', { name: 'Admin panel' }).click();
    await expect(page).toHaveURL(/\/admin\/payments$/);
  });
  test(`${width}px: kontakt modal staje na ekran i može da se pošalje`, async ({ page }) => {
    await page.setViewportSize({ width, height: 568 });
    await page.goto('/');
    await page.getByRole('button', { name: 'Kontaktiraj nas.' }).click();
    const box = (await page.getByRole('dialog').boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.y).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(width);
    expect(box.y + box.height).toBeLessThanOrEqual(568);
    await page.getByRole('button', { name: 'Pošalji poruku' }).click({ trial: true });
  });
}

// Dugi podaci koje sistem dozvoljava (ime do 50, email do 254 znaka).
test.describe('dugi podaci u admin panelu', () => {
  const user = (firstName: string, lastName: string, email: string) => ({ id: 'u1', username: 'ana', email, phone: '0612345678', role: 'student', firstName, lastName, createdAt: '2026-12-01T10:00:00Z' });
  const people = {
    'uobičajeno dugo ime': user('Aleksandra', 'Konstantinović-Stojanović', 'aleksandra.konstantinovic.stojanovic@gmail.com'),
    'ime od 50 znakova bez razmaka': user('A'.repeat(50), 'Test', 'ana@example.test'),
  };
  for (const [name, person] of Object.entries(people)) {
    for (const width of [320, 768, 1024]) {
      for (const route of ['/admin/users', `/admin/groups/${s.openGroup}`]) {
        test(`[BUG-21] ${width}px ${route.replace(/[0-9a-f-]{36}/, ':id')}: ${name}`, async ({ page }) => {
          await page.setViewportSize({ width, height: 900 });
          await loginAs(page, s.admin);
          await mock(page, `${AUTH}/auth/admin/users`, { json: [person] }, 'GET');
          await mock(page, /\/auth\/users\/search/, { json: [{ id: person.id, fullName: `${person.firstName} ${person.lastName}`, username: 'ana', email: person.email }] });
          await page.goto(route);
          if (route === '/admin/users') await expect(page.getByText('@ana')).toBeVisible();
          else {
            await page.getByLabel('Pronađi polaznika').fill('ana');
            await expect(page.getByRole('button', { name: new RegExp(person.email) })).toBeVisible();
          }
          expect((await layoutProblems(page)).filter((p) => !p.startsWith('izlazi iz kartice: input'))).toEqual([]);
        });
      }
    }
  }
});
