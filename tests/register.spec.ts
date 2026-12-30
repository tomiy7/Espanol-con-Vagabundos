import { expect, test, type Page } from '@playwright/test';
import { AUTH, alerts, mock } from './helpers';

// Pravila: app/register/page.tsx + src/lib/auth/password.ts, RegisterRequestDto.cs,
// i users tabela (first_name, last_name varchar(50)).
// API je mokovan (da granicne vrednosti ne prave naloge); prave naloge pravi flows.spec.ts.

const VALID = {
  firstName: 'Ana', lastName: 'Petrović', gender: 'Female', username: 'ana_test', email: 'ana@example.test',
  phone: '0612345678', password: 'Lozinka1!', confirmPassword: 'Lozinka1!',
};
type Form = typeof VALID;

async function submit(page: Page, change: Partial<Form>) {
  await mock(page, /\/auth\/check-(username|email)/, { json: { available: true } });
  const calls = await mock(page, `${AUTH}/auth/register`, { status: 201, json: { email: 'ana@example.test' } }, 'POST');
  await page.goto('/register');
  const values = { ...VALID, ...change };
  for (const [id, value] of Object.entries(values)) {
    if (id === 'gender') await page.locator('#gender').selectOption(value);
    else await page.locator(`#${id}`).fill(value);
  }
  await page.getByRole('button', { name: 'Registruj se' }).click();
  return calls;
}

async function expectAccepted(page: Page, change: Partial<Form>) {
  const calls = await submit(page, change);
  await expect(page.getByRole('heading', { name: /Proveri svoj mejl/ })).toBeVisible();
  expect(calls).toHaveLength(1);
  return calls[0].body as Form;
}

async function expectRejected(page: Page, change: Partial<Form>, field: keyof Form, message: RegExp) {
  const calls = await submit(page, change);
  await expect(page.locator(`#${field}-error`)).toHaveText(message);
  await expect(page.locator(`#${field}`)).toBeFocused();
  await expect(page.locator(`#${field}`)).toHaveAttribute('aria-invalid', 'true');
  expect(calls).toHaveLength(0);
}

test.describe('korisničko ime: [A-Za-z0-9_]{3,30}', () => {
  const msg = /između 3 i 30/;
  test('prazno', ({ page }) => expectRejected(page, { username: '' }, 'username', msg));
  test('min-1 (2)', ({ page }) => expectRejected(page, { username: 'ab' }, 'username', msg));
  test('min (3)', async ({ page }) => { await expectAccepted(page, { username: 'abc' }); });
  test('max-1 (29)', async ({ page }) => { await expectAccepted(page, { username: 'a'.repeat(29) }); });
  test('max (30)', async ({ page }) => { await expectAccepted(page, { username: 'a'.repeat(30) }); });
  test('max+1 (31): polje ne prima više od 30', async ({ page }) => {
    await page.goto('/register');
    await page.locator('#username').pressSequentially('a'.repeat(31));
    await expect(page.locator('#username')).toHaveValue('a'.repeat(30));
  });
  test('unicode', ({ page }) => expectRejected(page, { username: 'žana_ñ' }, 'username', msg));
  test('emoji', ({ page }) => expectRejected(page, { username: 'ana🎉🎉' }, 'username', msg));
  test('razmak u sredini', ({ page }) => expectRejected(page, { username: 'ana test' }, 'username', msg));
  test('razmaci oko vrednosti se skidaju', async ({ page }) => {
    expect((await expectAccepted(page, { username: '  ana  ' })).username).toBe('ana');
  });
});

test.describe('email: obavezan, format, max 254', () => {
  const mail = (n: number) => 'a'.repeat(n - '@example.test'.length) + '@example.test';
  test('prazno', ({ page }) => expectRejected(page, { email: '' }, 'email', /validnu email/));
  test('bez tačke u domenu', ({ page }) => expectRejected(page, { email: 'a@b' }, 'email', /validnu email/));
  test('dva @', ({ page }) => expectRejected(page, { email: 'a@b@c.rs' }, 'email', /validnu email/));
  test('najkraći (a@b.c)', async ({ page }) => { await expectAccepted(page, { email: 'a@b.c' }); });
  test('max-1 (253)', async ({ page }) => { await expectAccepted(page, { email: mail(253) }); });
  test('max (254)', async ({ page }) => { await expectAccepted(page, { email: mail(254) }); });
  test('max+1 (255): polje ne prima više od 254', async ({ page }) => {
    await page.goto('/register');
    await page.locator('#email').focus();
    await page.keyboard.insertText(mail(255));
    expect((await page.locator('#email').inputValue()).length).toBeLessThanOrEqual(254);
  });
  test('unicode u lokalnom delu', async ({ page }) => { await expectAccepted(page, { email: 'žana@example.test' }); });
});

test.describe('telefon: API pravilo (+381|0)6 + 7 ili 8 cifara', () => {
  const msg = /formatu 06/;
  test('prazno', ({ page }) => expectRejected(page, { phone: '' }, 'phone', msg));
  test('min-1 (06 + 6 cifara)', ({ page }) => expectRejected(page, { phone: '06123456' }, 'phone', msg));
  test('[BUG-02] min (06 + 7 cifara, npr. 063 123 456)', async ({ page }) => { await expectAccepted(page, { phone: '063123456' }); });
  test('[BUG-02] min sa +381 (+3816 + 7 cifara)', async ({ page }) => { await expectAccepted(page, { phone: '+38163123456' }); });
  test('max (06 + 8 cifara)', async ({ page }) => { await expectAccepted(page, { phone: '0612345678' }); });
  test('max sa +381', async ({ page }) => { await expectAccepted(page, { phone: '+381612345678' }); });
  test('max+1 (06 + 9 cifara)', ({ page }) => expectRejected(page, { phone: '06123456789' }, 'phone', msg));
  test('predugačko (500 cifara)', ({ page }) => expectRejected(page, { phone: '06' + '1'.repeat(498) }, 'phone', msg));
  test('unicode cifre', ({ page }) => expectRejected(page, { phone: '06١٢٣٤٥٦٧٨' }, 'phone', msg));
  test('fiksni broj', ({ page }) => expectRejected(page, { phone: '0112345678' }, 'phone', msg));
});

test.describe('lozinka: min 8, malo, veliko, broj, specijalni; max 72 bajta (bcrypt)', () => {
  const pw = (password: string) => ({ password, confirmPassword: password });
  test('prazno', ({ page }) => expectRejected(page, pw(''), 'password', /najmanje 8 karaktera, malo slovo, veliko slovo, broj, specijalni/));
  test('min-1 (7)', ({ page }) => expectRejected(page, pw('Lozin1!'), 'password', /najmanje 8 karaktera/));
  test('min (8)', async ({ page }) => { await expectAccepted(page, pw('Lozink1!')); });
  test('min+1 (9)', async ({ page }) => { await expectAccepted(page, pw('Lozinka1!')); });
  test('bez malog slova', ({ page }) => expectRejected(page, pw('LOZINKA1!'), 'password', /malo slovo/));
  test('bez velikog slova', ({ page }) => expectRejected(page, pw('lozinka1!'), 'password', /veliko slovo/));
  test('bez broja', ({ page }) => expectRejected(page, pw('Lozinkaa!'), 'password', /broj/));
  test('bez specijalnog', ({ page }) => expectRejected(page, pw('Lozinka12'), 'password', /specijalni/));
  test('razmak nije specijalni', ({ page }) => expectRejected(page, pw('Lozinka 12'), 'password', /specijalni/));
  test('unicode (ñ, emoji)', async ({ page }) => { await expectAccepted(page, pw('Contraseña1🎉')); });
  test('max (72)', async ({ page }) => { await expectAccepted(page, pw('Aa1!' + 'x'.repeat(68))); });
  test('[BUG-20] max+1 (73)', ({ page }) => expectRejected(page, pw('Aa1!' + 'x'.repeat(69)), 'password', /najviše 72/));
  test('[BUG-20] predugačko (1000)', ({ page }) => expectRejected(page, pw('Aa1!' + 'x'.repeat(996)), 'password', /najviše 72/));
  test('potvrda prazna', ({ page }) => expectRejected(page, { confirmPassword: '' }, 'confirmPassword', /ne podudaraju/));
  test('potvrda se razlikuje u jednom znaku', ({ page }) => expectRejected(page, { confirmPassword: 'Lozinka1?' }, 'confirmPassword', /ne podudaraju/));
});

for (const [field, label] of [['firstName', 'Ime'], ['lastName', 'Prezime']] as const) {
  test.describe(`${label}: obavezno; baza varchar(50)`, () => {
    test('prazno', ({ page }) => expectRejected(page, { [field]: '' }, field, /je obavezno/));
    test('samo razmaci', ({ page }) => expectRejected(page, { [field]: '   ' }, field, /je obavezno/));
    test('min (1)', async ({ page }) => { await expectAccepted(page, { [field]: 'A' }); });
    test('max (50)', async ({ page }) => { await expectAccepted(page, { [field]: 'A'.repeat(50) }); });
    test('[BUG-03] max+1 (51): polje ili forma to spreče pre slanja', async ({ page }) => {
      const calls = await submit(page, { [field]: 'A'.repeat(51) });
      await page.waitForTimeout(1000);
      const sent = calls[0]?.body?.[field] ?? '';
      expect(sent.length, 'dužina poslata API-ju (baza prima 50)').toBeLessThanOrEqual(50);
    });
    test('unicode (ćirilica, ñ, emoji)', async ({ page }) => {
      expect((await expectAccepted(page, { [field]: 'Жељка Ñandú 🎉' }))[field]).toBe('Жељка Ñandú 🎉');
    });
  });
}

test.describe('pol: obavezan, Female ili Male', () => {
  test('nije izabran', ({ page }) => expectRejected(page, { gender: '' }, 'gender', /Izaberi pol/));
  test('Žensko', async ({ page }) => { expect((await expectAccepted(page, { gender: 'Female' })).gender).toBe('Female'); });
  test('Muško', async ({ page }) => { expect((await expectAccepted(page, { gender: 'Male' })).gender).toBe('Male'); });
});

test.describe('zauzete vrednosti i greške servera', () => {
  for (const kind of ['username', 'email'] as const) {
    test(`zauzet ${kind} pri proveri`, async ({ page }) => {
      const calls = await mock(page, `${AUTH}/auth/register`, { status: 201, json: {} });
      await submitWithTaken(page, kind);
      await expect(page.locator(`#${kind}-error`)).toHaveText(/već zauzet/);
      expect(calls).toHaveLength(0);
    });
    test(`409 za ${kind} posle provere`, async ({ page }) => {
      await submit(page, {});
      await page.unrouteAll();
      await mock(page, /\/auth\/check-/, { json: { available: true } });
      await mock(page, `${AUTH}/auth/register`, { status: 409, json: { message: `${kind === 'username' ? 'Username' : 'Email'} already exists` } });
      await page.goto('/register');
      await fill(page);
      await page.getByRole('button', { name: 'Registruj se' }).click();
      await expect(page.locator(`#${kind}-error`)).toHaveText(/već zauzet/);
    });
  }

  test('greška polja nestaje čim korisnik počne da ispravlja', async ({ page }) => {
    await expectRejected(page, { username: 'ab' }, 'username', /između 3 i 30/);
    await page.locator('#username').fill('abc');
    await expect(alerts(page)).toHaveCount(0);
  });

  test('[BUG-14] prazna forma prijavljuje grešku na prvom polju forme (Ime)', async ({ page }) => {
    await page.goto('/register');
    await page.getByRole('button', { name: 'Registruj se' }).click();
    await expect(alerts(page).first()).toBeVisible();
    await expect(page.locator('#firstName')).toBeFocused();
  });
});

async function fill(page: Page) {
  for (const [id, value] of Object.entries(VALID)) {
    if (id === 'gender') await page.locator('#gender').selectOption(value);
    else await page.locator(`#${id}`).fill(value);
  }
}

async function submitWithTaken(page: Page, taken: 'username' | 'email') {
  for (const kind of ['username', 'email']) await mock(page, new RegExp(`/auth/check-${kind}`), { json: { available: kind !== taken } });
  await page.goto('/register');
  await fill(page);
  await page.getByRole('button', { name: 'Registruj se' }).click();
}
