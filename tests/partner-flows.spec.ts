import { expect, test, type Page } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { AUTH, GROUPS, PAYMENTS, alerts, api, confirmedGroup, loginAs, mailToken, mock, newGroup, newStudent, seed, uid } from './helpers';

// Scenariji iz docs/FRONTEND-INTEGRATION.md, deo 7: pravi servisi, bez mokova (osim sesije na kraju).
const s = seed();
const main = (page: Page) => page.locator('main');
const accept = (page: Page) => page.on('dialog', (d) => d.accept());

async function expectPdf(page: Page, button = 'Uplatnica (PDF)') {
  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: button }).first().click()]);
  expect(download.suggestedFilename()).toMatch(/^uplatnica-.+\.pdf$/);
  expect(readFileSync(await download.path()).subarray(0, 5).toString()).toBe('%PDF-');
}

test('grupa -> uplatnica -> dve rate -> osoblje potvrđuje', async ({ page, browser, request }) => {
  test.setTimeout(120_000);
  const { group, students: [u] } = await confirmedGroup(request);
  await loginAs(page, u);
  accept(page);
  await page.goto('/my-account#uplate');
  const payments = page.locator('#uplate');
  await expect(payments.getByText('Cela suma')).toBeVisible();
  await expect(payments.getByText('Čeka uplatu')).toBeVisible();
  await expectPdf(page);

  await payments.getByRole('button', { name: 'Promeni na „na rate”' }).click();
  await expect(payments.getByText('Način plaćanja je sada: na rate.')).toBeVisible();
  await expect(payments.getByText('1. rata')).toBeVisible();
  await expect(payments.getByText('2. rata')).toBeVisible();
  await expect(payments.getByText('19.700 RSD', { exact: true })).toHaveCount(2);

  const plan = (await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0];
  const first = plan.payments.find((p: any) => p.status === 'Pending' && p.installmentNumber === 1);

  // Profesor potvrdjuje (ne samo admin).
  const staff = await (await browser.newContext({ baseURL: 'http://localhost:3100', locale: 'sr-RS' })).newPage();
  await loginAs(staff, s.professor);
  accept(staff);
  await staff.goto('/professor/payments');
  const row = staff.locator('main li').filter({ hasText: first.referenceNumber });
  await expect(row).toContainText('1. rata');
  await expect(row).toContainText(u.email);
  await row.getByRole('button', { name: 'Potvrdi uplatu' }).click();
  await expect(staff.getByText(/Uplata potvrđena/)).toBeVisible();
  await expect(row).toHaveCount(0);
  await staff.context().close();

  await page.reload();
  await expect(payments.getByText('Plaćeno', { exact: true })).toBeVisible();
  await expect(payments.getByRole('button', { name: /^Promeni na/ })).toHaveCount(0);

  // Placeno pa otkazano: plan ide u "Za odluku".
  const enrollment = (await api(request, u.accessToken, 'GET', `${GROUPS}/enrollments/mine`))[0];
  await api(request, s.admin.accessToken, 'POST', `${GROUPS}/enrollments/${enrollment.id}/cancel`);
  await expect.poll(async () => (await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0].needsReview, { timeout: 30_000 }).toBe(true);
  const admin = await (await browser.newContext({ baseURL: 'http://localhost:3100', locale: 'sr-RS' })).newPage();
  await loginAs(admin, s.admin);
  await admin.goto('/admin/payments');
  await admin.getByRole('button', { name: /^Za odluku/ }).click();
  const review = admin.locator('main li').filter({ hasText: u.email }).first();
  await review.getByRole('textbox').fill('Novac vraćen');
  await review.getByRole('button', { name: 'Sačuvaj odluku' }).click();
  await expect(admin.getByText('Odluka je sačuvana.')).toBeVisible();
  await expect(admin.locator('main li').filter({ hasText: u.email })).toHaveCount(0);
  await admin.context().close();
  expect(group.id).toBeTruthy();
});

test('par: poziv na mejl bez naloga -> registracija -> prihvatanje; tuđ nalog ne može', async ({ page, browser, request }) => {
  test.setTimeout(120_000);
  const inviter = await newStudent(request);
  const partnerName = uid('p');
  const partnerEmail = `${partnerName}@example.test`;
  await loginAs(page, inviter);
  await page.goto('/enrollment');
  await page.getByRole('button', { name: /^U paru/ }).click();
  await page.locator('#partner-email').fill(partnerEmail);
  await page.getByRole('button', { name: 'Pošalji poziv' }).click();
  await expect(page.getByText('Poziv je poslat!')).toBeVisible();
  await page.goto('/my-account');
  await expect(page.getByText('Čeka partnera')).toBeVisible();

  const token = await mailToken(request, partnerEmail, 'invitations');

  const wrong = await (await browser.newContext({ baseURL: 'http://localhost:3100' })).newPage();
  await wrong.goto(`/invitations/${token}`);
  await expect(wrong.getByText(/Nova Osoba te poziva/)).toBeVisible();
  await expect(wrong.locator('main').getByRole('link', { name: 'Prijavi se' })).toHaveAttribute('href', /next=%2Finvitations%2F/);
  await wrong.evaluate(([a, r]) => { localStorage.setItem('accessToken', a); localStorage.setItem('refreshToken', r); }, [s.student.accessToken, s.student.refreshToken]);
  await wrong.reload();
  await wrong.getByRole('button', { name: 'Prihvati poziv' }).click();
  await expect(alerts(wrong)).toHaveText(/Poziv nije za nalog/);
  await wrong.context().close();

  const partner = await newStudent(request, undefined, partnerName);
  const other = await (await browser.newContext({ baseURL: 'http://localhost:3100' })).newPage();
  await loginAs(other, partner);
  await other.goto('/my-account');
  await expect(other.getByRole('heading', { name: 'Pozivi za mene' })).toBeVisible();
  await other.getByRole('link', { name: 'Pogledaj poziv' }).click();
  await other.getByRole('radio', { name: /Na rate/ }).check();
  await other.getByRole('button', { name: 'Prihvati poziv' }).click();
  await expect(other.getByRole('heading', { name: 'Poziv je prihvaćen' })).toBeVisible();
  await other.goto(`/invitations/${token}`);
  await expect(other.getByText('Ovaj poziv je već prihvaćen.')).toBeVisible();
  const mine = (await api(request, partner.accessToken, 'GET', `${GROUPS}/enrollments/mine`))[0];
  expect([mine.type, mine.paymentPlan]).toEqual(['Pair', 'Installments']);
  await other.context().close();
});

test('par: odbijanje poziva', async ({ page, request }) => {
  const [inviter, partner] = await Promise.all([newStudent(request), newStudent(request)]);
  await api(request, inviter.accessToken, 'POST', `${GROUPS}/enrollments/invite-partner`, { courseId: s.courseId, inviteeEmail: partner.email });
  const token = await mailToken(request, partner.email, 'invitations');
  await loginAs(page, partner);
  accept(page);
  await page.goto(`/invitations/${token}`);
  await page.getByRole('button', { name: 'Odbij' }).click();
  await expect(page.getByRole('heading', { name: 'Poziv je odbijen' })).toBeVisible();
});

test('individualno: učenik bira profesora -> profesor vidi prijavu i dodeljuje termin', async ({ page, browser, request }) => {
  const u = await newStudent(request);
  await loginAs(page, u);
  await page.goto('/enrollment');
  await page.getByRole('button', { name: /^Individualno/ }).click();
  await page.getByLabel('Profesor').selectOption(s.professor.id);
  await page.getByRole('button', { name: 'Pošalji prijavu' }).click();
  await expect(page.getByText('Prijava je poslata!')).toBeVisible();
  const { groupId } = (await api(request, u.accessToken, 'GET', `${GROUPS}/enrollments/mine`))[0];

  const prof = await (await browser.newContext({ baseURL: 'http://localhost:3100', locale: 'sr-RS' })).newPage();
  await loginAs(prof, s.professor);
  await prof.goto('/professor/groups');
  const card = prof.locator(`a[href="/professor/groups/${groupId}"]`);
  await expect(card).toContainText('Čeka dodelu termina');
  await expect(card).toContainText('izabrao/la je tebe');
  await card.click();
  await expect(prof.getByRole('link', { name: u.email })).toBeVisible();
  await prof.getByRole('button', { name: 'Dodeli termin 1' }).click();
  await expect(prof.getByLabel('Profesor, termin 1')).toHaveValue(s.professor.id);
  for (let i = 0; i < 15; i++) { // zauzeto vreme se odbija, pa probamo drugo
    await prof.getByLabel('Vreme, termin 1').fill(`${String(Math.floor(Math.random() * 24)).padStart(2, '0')}:${String(Math.floor(Math.random() * 60)).padStart(2, '0')}`);
    const done = prof.waitForResponse((r) => r.url().endsWith('/assign-professor-slot') && r.request().method() === 'POST');
    await prof.getByRole('button', { name: 'Sačuvaj termin' }).click();
    if ((await done).ok()) break;
  }
  await expect(prof.getByText('tvoj termin')).toBeVisible();
  await prof.getByText('Istorija izmena').click();
  await expect(prof.getByText('Dodeljen ili izmenjen termin')).toBeVisible();
  await prof.context().close();
});

test('premeštanje: polaznik prelazi u drugu grupu sa istom uplatnicom', async ({ page, request }) => {
  test.setTimeout(120_000);
  const [{ group, students }, target, extra] = await Promise.all([confirmedGroup(request), newGroup(request), newStudent(request)]);
  // Potvrdjena grupa ne sme da padne ispod 3, pa dodajemo cetvrtog.
  await api(request, s.professor.accessToken, 'POST', `${GROUPS}/groups/${group.id}/members`, { userId: (await api(request, extra.accessToken, 'GET', `${AUTH}/auth/me`)).id });
  const mover = students[0];
  const before = (await api(request, mover.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0];
  await loginAs(page, s.professor);
  await page.goto(`/professor/groups/${group.id}`);
  const row = main(page).locator('li').filter({ hasText: mover.email });
  await row.getByRole('button', { name: 'Premesti', exact: true }).click();
  await row.getByRole('combobox').selectOption(target.id);
  await row.getByRole('button', { name: 'Premesti u grupu' }).click();
  await expect(page.getByText(/Premešteno u drugu grupu/)).toBeVisible();
  await expect(row).toHaveCount(0);
  const enrollment = (await api(request, mover.accessToken, 'GET', `${GROUPS}/enrollments/mine`))[0];
  expect([enrollment.groupId, enrollment.id]).toEqual([target.id, before.enrollmentId]);
  const after = (await api(request, mover.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`))[0];
  expect(after.id).toBe(before.id);
});

test('e-knjiga: kupovina, QR, PDF, ponovljen klik i otkazivanje', async ({ page, request }) => {
  const u = await newStudent(request);
  await loginAs(page, u);
  accept(page);
  await page.goto(`/courses/${s.courseId}`);
  await page.getByRole('button', { name: 'Kupi samo e-book' }).click();
  await expect(page.getByText('Uplatnica je spremna')).toBeVisible();
  expect(await page.getByAltText('IPS QR kod za plaćanje').evaluate((i: HTMLImageElement) => i.decode().then(() => i.naturalWidth))).toBeGreaterThan(50);
  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('link', { name: 'Preuzmi uplatnicu (PDF)' }).click()]);
  expect(readFileSync(await download.path()).subarray(0, 5).toString()).toBe('%PDF-');

  await page.reload(); // druga kupovina vraca istu uplatu
  await page.getByRole('button', { name: 'Kupi samo e-book' }).click();
  await expect(page.getByText('Uplatnica je spremna')).toBeVisible();
  expect(await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/my`)).toHaveLength(1);

  await page.getByRole('link', { name: 'Moje uplate' }).click();
  await expect(page.locator('#uplate').getByText('E-knjiga')).toBeVisible();
  await page.locator('#uplate').getByRole('button', { name: 'Otkaži' }).click();
  await expect(page.getByText('Kupovina je otkazana.')).toBeVisible();
  await expect(page.locator('#uplate').getByText('E-knjiga')).toHaveCount(0);
});

test('gost koji kupuje e-knjigu ide na prijavu i vraća se na kurs', async ({ page }) => {
  await page.goto(`/courses/${s.courseId}`);
  await page.getByRole('button', { name: 'Kupi samo e-book' }).click();
  await expect(page).toHaveURL(new RegExp(`/login\\?next=.*${s.courseId}`));
});

test('uplatnice nisu podešene (503): razumljiva poruka', async ({ page }) => {
  await loginAs(page, s.student);
  await mock(page, `${PAYMENTS}/payments`, { status: 503, json: { code: 'PAYMENT_SLIPS_UNAVAILABLE', detail: 'Slips are not configured' } }, 'POST');
  await page.goto(`/courses/${s.courseId}`);
  await page.getByRole('button', { name: 'Kupi samo e-book' }).click();
  await expect(page.locator('aside [role=alert]')).toHaveText('Uplatnice trenutno nisu dostupne. Pokušaj kasnije.');
});

test('profesor pravi grupu: može da izabere samo sebe', async ({ page }) => {
  await loginAs(page, s.professor);
  await page.goto('/professor/groups');
  await page.getByRole('button', { name: '+ Nova grupa' }).click();
  const select = page.getByLabel('Profesor, termin 1');
  await expect(select).toHaveValue(s.professor.id);
  await expect(select.locator('option:not([value=""])')).toHaveCount(1);
});

test('nedozvoljena pretraga polaznika: manje od 3 znaka se ne šalje', async ({ page }) => {
  await loginAs(page, s.professor);
  const calls = await mock(page, /\/auth\/users\/search/, { json: [] });
  await page.goto(`/professor/groups/${s.openGroup}`);
  await page.getByLabel('Pronađi polaznika').fill('qa');
  await expect(page.getByText('Unesi bar 3 znaka.')).toBeVisible();
  await page.waitForTimeout(600);
  expect(calls).toHaveLength(0);
});

// Sesija: jednokratan refresh token (deo 2 uputstva).
test.describe('obnavljanje sesije', () => {
  const part = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  const expired = `${part({ alg: 'HS256' })}.${part({ sub: s.student.id, role: 'student', exp: 1 })}.x`;
  const stored = (page: Page) => page.evaluate(() => localStorage.getItem('refreshToken'));

  test('istekao access token se obnavlja bez odjave, a token se menja', async ({ page, request }) => {
    const u = await newStudent(request);
    await loginAs(page, { accessToken: expired, refreshToken: u.refreshToken });
    await page.goto('/my-account');
    await expect(page.getByRole('heading', { name: 'Moji kursevi' })).toBeVisible();
    expect(await stored(page)).not.toBe(u.refreshToken);
  });
  test('500 pri obnavljanju ne briše sesiju', async ({ page }) => {
    await loginAs(page, { accessToken: expired, refreshToken: 'r1' });
    const calls = await mock(page, `${AUTH}/auth/refresh`, { status: 500, json: {} }, 'POST');
    await page.goto('/');
    await expect.poll(() => calls.length).toBe(1);
    await page.waitForTimeout(500);
    expect(await stored(page)).toBe('r1');
    expect(calls).toHaveLength(1);
  });
  test('bez odgovora: tačno dva pokušaja, pa ponovna prijava', async ({ page }) => {
    await loginAs(page, { accessToken: expired, refreshToken: 'r1' });
    const calls = await mock(page, `${AUTH}/auth/refresh`, 'hang', 'POST');
    await page.goto('/');
    await expect.poll(() => stored(page), { timeout: 15_000 }).toBeNull();
    expect(calls).toHaveLength(2);
  });
  test('401 pri obnavljanju: odjava', async ({ page }) => {
    await loginAs(page, { accessToken: expired, refreshToken: 'r1' });
    await mock(page, `${AUTH}/auth/refresh`, { status: 401, json: { error: 'INVALID_REFRESH_TOKEN' } }, 'POST');
    await page.goto('/my-account');
    await expect(page).toHaveURL(/\/login$/);
    expect(await stored(page)).toBeNull();
  });
});
