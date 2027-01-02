import { expect, test, type Browser } from '@playwright/test';
import { execFileSync } from 'node:child_process';
import { COURSES, GROUPS, MAILPIT, PAYMENTS, api, confirmedGroup, loginAs, mock, newGroup, newStudent, seed } from './helpers';

// Akcije, e-knjiga, napredak na serveru, kasnjenje i zamrzavanje (docs/FRONTEND-INTEGRATION.md, "Sta je novo").
const s = seed();
const sql = (db: string, q: string) => execFileSync('docker', ['exec', 'qa-ecv-db-1', 'psql', '-U', 'postgres', '-d', db, '-tAc', q], { encoding: 'utf8' }).trim();

async function staffPage(browser: Browser, path: string) {
  const page = await (await browser.newContext({ baseURL: 'http://localhost:3100', locale: 'sr-RS' })).newPage();
  page.on('dialog', (d) => d.accept());
  await loginAs(page, s.admin);
  await page.goto(path);
  return page;
}

test('akcija: unos -> precrtana cena na sajtu -> prekid i poništavanje', async ({ page, browser }) => {
  const name = `Akcija ${Date.now()}`;
  const staff = await staffPage(browser, '/admin/promotions');
  await staff.getByLabel('Naziv').fill(name);
  await staff.getByLabel('Popust (%)').fill('20');
  await staff.locator('select[name=courseId]').selectOption(s.courseId);
  await staff.locator('select[name=type]').selectOption('Group');
  const now = new Date();
  const today = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  await staff.getByLabel('Poslednji dan').fill(today);
  await staff.getByRole('button', { name: 'Sačuvaj akciju' }).click();
  await expect(staff.getByText('Akcija je uneta.')).toBeVisible();
  const row = staff.locator('main li').filter({ hasText: name });
  await expect(row).toContainText('Aktivna');

  await page.goto(`/courses/${s.courseId}`);
  await expect(page.getByText(`${name}: 20% popusta.`)).toBeVisible();
  await expect(page.locator('dl del')).toHaveCount(1);
  await page.goto('/enrollment');
  await expect(page.getByText(`${name}: 20% popusta.`)).toBeVisible();

  await row.getByRole('button', { name: 'Prekini' }).click();
  await expect(staff.getByText('Akcija je prekinuta.')).toBeVisible();
  await expect(row).toContainText('Završena');
  await row.getByRole('button', { name: 'Poništi' }).click();
  await expect(staff.getByText('Akcija je poništena.')).toBeVisible();
  await page.goto(`/courses/${s.courseId}`);
  await expect(page.locator('dl dd').first()).toBeVisible();
  await expect(page.getByText(name)).toHaveCount(0);
  await staff.context().close();
});

test('napredak: oznaka je na serveru i vidi se na drugom uređaju; greška vraća oznaku', async ({ page, browser }) => {
  const progress = await (await fetch(`${COURSES}/progress/courses/${s.courseId}`, { headers: { Authorization: `Bearer ${s.active.accessToken}` } })).json();
  const done = new Set(progress.completedSectionIds);
  const detail = await (await fetch(`${COURSES}/courses/${s.courseId}`)).json();
  const lesson = detail.lessons.slice(0, 3).find((l: any) => l.sectionIds.some((id: string) => !done.has(id)));
  test.skip(!lesson, 'nema neoznacene sekcije');
  await loginAs(page, s.active);
  await page.goto(`/courses/${s.courseId}/lessons/${lesson.id}`);
  const undo = page.getByRole('button', { name: 'Vrati sekciju na nezavršeno' });
  const mark = page.getByRole('button', { name: 'Označi sekciju kao završenu' });
  await expect(mark.first()).toBeVisible();
  const before = await undo.count();
  const saved = page.waitForResponse((r) => r.url().endsWith('/complete') && r.request().method() === 'POST');
  await mark.first().click();
  expect((await saved).status()).toBe(204);
  await expect(undo).toHaveCount(before + 1);

  const other = await (await browser.newContext({ baseURL: 'http://localhost:3100' })).newPage();
  await loginAs(other, s.active);
  await other.goto(`/courses/${s.courseId}/lessons/${lesson.id}`);
  await expect(other.getByRole('button', { name: 'Vrati sekciju na nezavršeno' })).toHaveCount(before + 1);

  await mock(other, /\/progress\/sections\//, { status: 503, json: { code: 'ACCESS_CHECK_UNAVAILABLE' } } as any);
  await other.getByRole('button', { name: 'Vrati sekciju na nezavršeno' }).first().click();
  await expect(other.getByText(/Napredak nije sačuvan/)).toBeVisible();
  await expect(other.getByRole('button', { name: 'Vrati sekciju na nezavršeno' })).toHaveCount(before + 1);
  await other.context().close();

  const removed = page.waitForResponse((r) => r.url().endsWith('/complete') && r.request().method() === 'DELETE');
  await undo.first().click();
  expect((await removed).status()).toBe(204);
});

test('e-knjiga: kupovina -> potvrda -> dugme za preuzimanje', async ({ page, request }) => {
  sql('coursesdb', `update courses set ebook_price=coalesce(nullif(ebook_price,0),1500) where id='${s.courseId}'`);
  const u = await newStudent(request);
  const bought = await api(request, u.accessToken, 'POST', `${PAYMENTS}/payments`, { courseId: s.courseId, productType: 'Ebook', payerName: 'Nova Osoba' });
  await loginAs(page, u);
  await page.goto(`/courses/${s.courseId}`);
  await expect(page.getByText('E-book uz kurs')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Preuzmi e-knjigu' })).toHaveCount(0);
  await api(request, s.admin.accessToken, 'POST', `${PAYMENTS}/payments/${bought.paymentId}/confirm`);
  await page.reload();
  await expect(page.getByRole('button', { name: 'Preuzmi e-knjigu' })).toBeVisible();
  await page.goto('/my-account#uplate');
  const button = page.locator('#uplate').getByRole('button', { name: 'Preuzmi e-knjigu' });
  await page.route(/\/ebook$/, (route) => route.fulfill({ status: 200, contentType: 'application/pdf', headers: { 'access-control-allow-origin': '*' }, body: '%PDF-1.4' }));
  const [download] = await Promise.all([page.waitForEvent('download'), button.click()]);
  expect(download.suggestedFilename()).toBe('e-knjiga.pdf');
});

test('kašnjenje -> ponovno izdavanje -> istorija', async ({ browser, request }) => {
  test.setTimeout(120_000);
  const { students: [u] } = await confirmedGroup(request);
  const old = (await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0].payments[0];
  const table = sql('paymentsdb', `select quote_ident(table_schema)||'.'||quote_ident(table_name)||'|'||quote_ident(column_name) from information_schema.columns where lower(replace(column_name,'_',''))='dueat' and lower(table_name)='payments'`).split('|');
  sql('paymentsdb', `update ${table[0]} set ${table[1]}=now()-interval '5 days' where id='${old.id}'`);
  const staff = await staffPage(browser, '/admin/payments');
  await staff.getByRole('button', { name: /kasn/i }).click();
  const row = staff.locator('main li').filter({ hasText: u.email });
  await expect(row).toContainText('kasni');
  await expect(row).toContainText(old.referenceNumber);
  await row.getByRole('button', { name: 'Izdaj ponovo' }).click();
  await expect(staff.getByText('Nova uplatnica je izdata.')).toBeVisible();
  await expect(row).toHaveCount(0);
  const payments = (await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0].payments;
  expect(payments.filter((p: any) => p.status === 'Pending')).toHaveLength(1);
  expect(payments.find((p: any) => p.status === 'Pending').referenceNumber).not.toBe(old.referenceNumber);
  await staff.context().close();
});

test('zamrznut upis je na spisku osoblja, a polaznik vidi otvorene lekcije', async ({ page, browser, request }) => {
  const enrollment = (await api(request, s.active.accessToken, 'GET', `${GROUPS}/enrollments/mine`)).find((e: any) => e.status === 'Active');
  await api(request, s.admin.accessToken, 'POST', `${GROUPS}/enrollments/${enrollment.id}/freeze`);
  try {
    const staff = await staffPage(browser, '/admin/groups');
    await staff.getByText(/^Zamrznuti upisi/).click();
    await expect(staff.getByRole('link', { name: 'Otvori grupu' }).first()).toBeVisible();
    await staff.context().close();
    await loginAs(page, s.active);
    await page.goto(`/courses/${s.courseId}`);
    await expect(page.getByText(/Kurs ti je pauziran/)).toBeVisible();
    await expect(page.locator('a[href*="/lessons/"]').first()).toBeVisible();
  } finally {
    await api(request, s.admin.accessToken, 'POST', `${GROUPS}/enrollments/${enrollment.id}/unfreeze`);
  }
});

test('mejl sa uplatnicom stiže sa PDF-om u prilogu', async ({ request }) => {
  test.setTimeout(150_000);
  const { students: [u] } = await confirmedGroup(request);
  let files: string[] = [];
  await expect.poll(async () => {
    const found = await (await request.get(`${MAILPIT}/api/v1/search`, { params: { query: `to:"${u.email}"` } })).json();
    for (const m of found.messages ?? []) {
      const full = await (await request.get(`${MAILPIT}/api/v1/message/${m.ID}`)).json();
      files = files.concat((full.Attachments ?? []).map((a: any) => a.FileName));
    }
    return files.some((f) => f.endsWith('.pdf'));
  }, { timeout: 110_000, intervals: [3000] }).toBe(true);
});

test('osoblje zatvara praznu grupu', async ({ browser, request }) => {
  const group = await newGroup(request);
  const staff = await staffPage(browser, `/admin/groups/${group.id}`);
  await staff.getByRole('button', { name: 'Zatvori praznu grupu' }).click();
  await expect(staff.getByText('Grupa je zatvorena.')).toBeVisible();
  await expect(staff.getByRole('button', { name: 'Zatvori praznu grupu' })).toHaveCount(0);
  await staff.context().close();
});
