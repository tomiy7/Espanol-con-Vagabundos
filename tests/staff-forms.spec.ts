import { expect, test, type Page } from '@playwright/test';
import { AUTH, GROUPS, PAYMENTS, alerts, localInput, loginAs, mock, newGroup, seed } from './helpers';

const s = seed();

// CreateGroupForm.tsx: ceo broj >= 1, 3 razlicita termina; Group.cs: 1-90 dana.
test.describe('nova grupa', () => {
  async function open(page: Page) {
    await loginAs(page, s.admin);
    await page.goto('/admin/groups');
    await page.getByRole('button', { name: '+ Nova grupa' }).click();
    for (const i of [1, 2, 3]) await page.getByLabel(`Profesor, termin ${i}`).selectOption(s.professor.id);
  }
  const days = (page: Page) => page.getByLabel('Rok za popunu (dana)');
  const save = (page: Page) => page.getByRole('button', { name: 'Napravi grupu' }).click();
  const post = (page: Page) => mock(page, `${GROUPS}/groups`, { status: 201, json: { groupId: 'x' } }, 'POST');

  for (const value of ['1', '2', '89', '90']) {
    test(`rok ${value}: prihvaćeno`, async ({ page }) => {
      const calls = await post(page);
      await open(page); await days(page).fill(value); await save(page);
      await expect(page.getByText('Grupa je napravljena.')).toBeVisible();
      expect(calls[0].body.formationWindowDays).toBe(Number(value));
      expect(calls[0].body.slots).toHaveLength(3);
    });
  }
  for (const [name, value] of [['min-1 (0)', '0'], ['negativan (-1)', '-1'], ['decimalan (1.5)', '1.5'], ['prazno', '']]) {
    test(`rok ${name}: odbijeno pre slanja`, async ({ page }) => {
      const calls = await post(page);
      await open(page); await days(page).fill(value); await save(page);
      const native = await days(page).evaluate((e: HTMLInputElement) => !e.checkValidity());
      if (!native) await expect(alerts(page)).toHaveText(/bar 1 dan/);
      expect(calls).toHaveLength(0);
    });
  }
  for (const [name, value] of [['max+1 (91)', '91'], ['predugačko (999999999)', '999999999']]) {
    test(`[BUG-09] rok ${name}: poruka kaže da je problem rok (najviše 90 dana)`, async ({ page }) => {
      await open(page); await days(page).fill(value); await save(page); // pravi API odbija
      const native = await days(page).evaluate((e: HTMLInputElement) => !e.checkValidity());
      if (native) return;
      await expect(alerts(page)).toHaveText(/90|rok/i);
    });
  }
  test('bez profesora', async ({ page }) => {
    const calls = await post(page);
    await open(page); await page.getByLabel('Profesor, termin 2').selectOption(''); await save(page);
    await expect(alerts(page)).toHaveText(/sva 3 termina/);
    expect(calls).toHaveLength(0);
  });
  test('prazno vreme', async ({ page }) => {
    const calls = await post(page);
    await open(page); await page.getByLabel('Vreme, termin 1').fill(''); await save(page);
    await expect(alerts(page)).toHaveText(/sva 3 termina/);
    expect(calls).toHaveLength(0);
  });
  test('dva ista termina', async ({ page }) => {
    const calls = await post(page);
    await open(page); await page.getByLabel('Dan, termin 2').selectOption('Monday'); await save(page);
    await expect(alerts(page)).toHaveText(/drugačiji dan ili vreme/);
    expect(calls).toHaveLength(0);
  });
  for (const time of ['00:00', '23:59']) {
    test(`granično vreme ${time}`, async ({ page }) => {
      const calls = await post(page);
      await open(page); await page.getByLabel('Vreme, termin 1').fill(time); await save(page);
      await expect(page.getByText('Grupa je napravljena.')).toBeVisible();
      expect(calls[0].body.slots[0].time).toBe(`${time}:00`);
    });
  }
  test('„Odustani” zatvara formu', async ({ page }) => {
    await open(page);
    await page.getByRole('button', { name: 'Odustani' }).click();
    await expect(page.getByRole('heading', { name: 'Nova grupa' })).toBeHidden();
  });
});

// PlannedStartForm.tsx: > sada; Group.cs: najvise 365 dana. Pravi API, svaki test svoja grupa.
test.describe('datum prvog časa', () => {
  async function submit(page: Page, value: string) {
    await page.getByLabel(/Postavi datum|Pomeri na/).fill(value);
    await page.getByRole('button', { name: 'Sačuvaj datum' }).click();
  }
  const inMinutes = (m: number) => localInput(new Date(Date.now() + m * 60_000));
  const DAY = 24 * 60;

  for (const [name, minutes, message] of [
    ['prošlost (-1 dan)', -DAY, /mora biti u budućnosti/], ['min-1 (tekući minut)', 0, /mora biti u budućnosti/],
    ['min (+2 minuta)', 2, /je sačuvan/], ['max-1 (+364 dana)', 364 * DAY, /je sačuvan/], ['max+1 (+366 dana)', 366 * DAY, /najviše godinu dana/],
  ] as const) {
    test(name, async ({ page, request }) => {
      const group = await newGroup(request);
      await loginAs(page, s.admin);
      await page.goto(`/admin/groups/${group.id}`);
      await submit(page, inMinutes(minutes));
      const text = page.locator('main [role=alert], main [role=status]').filter({ hasText: message });
      // Posle uspeha se forma ponovo montira (key), pa se poruka moze izgubiti: vidi BUG-10.
      if (/sačuvan/.test(message.source)) await expect(page.getByText('Datum još nije postavljen.')).toBeHidden();
      else await expect(text).toBeVisible();
    });
  }
  test('prazno', async ({ page, request }) => {
    const group = await newGroup(request);
    await loginAs(page, s.professor);
    await page.goto(`/professor/groups/${group.id}`);
    await page.getByRole('button', { name: 'Sačuvaj datum' }).click();
    await expect(alerts(page)).toHaveText(/Izaberi datum/);
  });
  test('[BUG-10] posle čuvanja ostaje vidljiva potvrda „Datum prvog časa je sačuvan.”', async ({ page, request }) => {
    const group = await newGroup(request);
    await loginAs(page, s.professor);
    await page.goto(`/professor/groups/${group.id}`);
    await submit(page, inMinutes(10 * DAY));
    await expect(page.getByText('Datum još nije postavljen.')).toBeHidden();
    await page.waitForTimeout(500);
    await expect(page.getByText('Datum prvog časa je sačuvan.')).toBeVisible();
  });
});

test.describe('korisnici', () => {
  test.beforeEach(async ({ page }) => { await loginAs(page, s.admin); });

  for (const [name, query, found] of [
    ['korisničko ime', 'qa_prof', true], ['velika slova', 'QA_PROF', true], ['razmaci oko', '  qa_prof  ', true],
    ['1 znak', 'q', true], ['bez rezultata', 'nema-takvog-korisnika', false], ['predugačko (5000)', 'x'.repeat(5000), false], ['unicode', 'Ж🎉', false],
    ['regex znakovi', '.*[(', false],
  ] as const) {
    test(`pretraga: ${name}`, async ({ page }) => {
      await mock(page, `${AUTH}/auth/admin/users`, { json: [
        { id: 'p1', username: 'qa_prof', email: 'qa_prof@example.test', phone: '0612345678', role: 'professor', firstName: 'Qaprof', lastName: 'Test', createdAt: '2026-12-01T10:00:00Z' },
      ] }, 'GET');
      await page.goto('/admin/users');
      await expect(page.getByText('@qa_prof')).toBeVisible();
      await page.getByLabel('Pretraga korisnika').fill(query);
      if (found) await expect(page.getByText('@qa_prof')).toBeVisible();
      else await expect(page.getByText('Nijedan korisnik ne odgovara pretrazi.')).toBeVisible();
    });
  }
  test('filter po ulozi', async ({ page }) => {
    await page.goto('/admin/users');
    await page.getByRole('button', { name: /^Profesori/ }).click();
    await expect(page.getByText('@qa_prof')).toBeVisible();
    await expect(page.getByText('@qa_student')).toBeHidden();
  });
  test('svoja uloga ne može da se menja', async ({ page }) => {
    await page.goto('/admin/users');
    await expect(page.getByLabel('Uloga za Qaadmin Test')).toBeDisabled();
  });
  test('promena uloge: odustajanje ne šalje, potvrda šalje', async ({ page }) => {
    const calls = await mock(page, /\/auth\/admin\/users\/.+\/role/, { json: {} }, 'PATCH');
    let accept = false;
    page.on('dialog', (d) => (accept ? d.accept() : d.dismiss()));
    await page.goto('/admin/users');
    const select = page.getByLabel('Uloga za Qapending Test');
    await select.selectOption('professor');
    expect(calls).toHaveLength(0);
    await expect(select).toHaveValue('student');
    accept = true;
    await select.selectOption('professor');
    await expect(page.getByText(/je sada profesor/)).toBeVisible();
    expect(calls[0].body).toEqual({ role: 'professor' });
  });
});

test.describe('uplate', () => {
  const payment = { id: 'pay1', userId: s.student.id, courseId: s.courseId, productType: 'Course', amount: 39400, currency: 'RSD', referenceNumber: '2026-1', createdAt: '2026-12-01T10:00:00Z' };
  for (const [action, button, text] of [['confirm', 'Potvrdi uplatu', /Uplata potvrđena/], ['cancel', 'Otkaži', /Uplata otkazana/]] as const) {
    test(`${button}: red nestaje i stiže potvrda`, async ({ page }) => {
      await loginAs(page, s.admin);
      await mock(page, `${PAYMENTS}/payments/plans`, { json: [] });
      let done = false;
      await page.route(`${PAYMENTS}/payments/pending`, (r) => r.fulfill({ json: done ? [] : [payment], headers: { 'access-control-allow-origin': '*' } }));
      const calls = await mock(page, `${PAYMENTS}/payments/pay1/${action}`, { status: 204, body: '' }, 'POST');
      page.on('request', (r) => { if (r.url().endsWith(`/pay1/${action}`) && r.method() === 'POST') done = true; });
      page.on('dialog', (d) => d.accept());
      await page.goto('/admin/payments');
      await expect(page.getByText('39.400 RSD')).toBeVisible();
      await page.getByRole('button', { name: button, exact: true }).click();
      await expect(page.getByText(text)).toBeVisible();
      await expect(page.getByText('Nema uplata na čekanju.')).toBeVisible();
      expect(calls).toHaveLength(1);
    });
  }
});
