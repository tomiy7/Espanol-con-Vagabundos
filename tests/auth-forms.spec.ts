import { expect, test, type Page } from '@playwright/test';
import { AUTH, alerts, mock, seed } from './helpers';

const s = seed();

async function login(page: Page, identifier: string, password: string) {
  await page.goto('/login');
  await page.locator('#identifier').fill(identifier);
  await page.locator('#password').fill(password);
  await page.getByRole('button', { name: 'Prijavi se' }).click();
}

// Polja imaju samo "required" (login/page.tsx, LoginRequestDto.cs); min/max nisu definisani.
test.describe('prijava', () => {
  for (const [name, id, pw, invalid] of [
    ['oba polja prazna', '', '', '#identifier'], ['prazan identifikator', '', 'x', '#identifier'], ['prazna lozinka', 'x', '', '#password'],
  ]) {
    test(`${name}: forma se ne šalje`, async ({ page }) => {
      const calls = await mock(page, `${AUTH}/auth/login`, { json: {} });
      await login(page, id, pw);
      expect(await page.locator(invalid).evaluate((e: HTMLInputElement) => e.validity.valueMissing)).toBe(true);
      expect(calls).toHaveLength(0);
    });
  }

  for (const [name, id, pw] of [
    ['1 znak', 'a', 'b'], ['samo razmaci', '   ', '   '], ['predugačko (10000)', 'a'.repeat(10000), 'b'.repeat(10000)],
    ['unicode', 'žana_ñ_Ана🎉', 'šifraÑ🎉'], ['SQL/HTML znakovi', `' OR 1=1 --`, '<script>alert(1)</script>'],
  ]) {
    test(`${name}: odbijeno sa porukom, bez prijave`, async ({ page }) => {
      await login(page, id, pw);
      await expect(alerts(page)).toBeVisible();
      await expect(page).toHaveURL(/\/login$/);
      expect(await page.evaluate(() => localStorage.getItem('accessToken'))).toBeNull();
    });
  }

  test('ispravno korisničko ime', async ({ page }) => {
    await login(page, s.student.username, s.password);
    await expect(page).toHaveURL(/3100\/$/);
    await expect(page.getByRole('button', { name: /Vagabunda Qastudent/ })).toBeVisible();
  });
  test('ispravan email', async ({ page }) => {
    await login(page, s.student.email, s.password);
    await expect(page).toHaveURL(/3100\/$/);
  });
  test('[BUG-04] email napisan velikim slovima (registracija ih smatra istim)', async ({ page }) => {
    await login(page, s.student.email.toUpperCase(), s.password);
    await expect(page).toHaveURL(/3100\/$/);
  });
  test('[BUG-04] email sa razmakom na kraju (česta greška autofill-a)', async ({ page }) => {
    await login(page, s.student.email + ' ', s.password);
    await expect(page).toHaveURL(/3100\/$/);
  });
  test('[BUG-05] poruka za pogrešnu lozinku je na srpskom', async ({ page }) => {
    await login(page, s.student.username, 'pogresna');
    await expect(alerts(page)).toHaveText(/Pogrešn/);
  });
  test('nepotvrđen mejl: poruka i ponovno slanje', async ({ page }) => {
    await mock(page, `${AUTH}/auth/login`, { status: 403, json: { error: 'EMAIL_NOT_CONFIRMED' } });
    const resend = await mock(page, `${AUTH}/auth/resend-confirmation`, { json: {} });
    await login(page, 'ana@example.test', 'x');
    await expect(page.getByText('još nije potvrđena')).toBeVisible();
    await page.getByRole('button', { name: /Pošalji ponovo/ }).click();
    await expect(page.getByText('Poslali smo novi link')).toBeVisible();
    expect(resend[0].body).toEqual({ email: 'ana@example.test' });
  });
  test('nepotvrđen mejl uz korisničko ime: traži email', async ({ page }) => {
    await mock(page, `${AUTH}/auth/login`, { status: 403, json: { error: 'EMAIL_NOT_CONFIRMED' } });
    await login(page, 'ana', 'x');
    await expect(page.getByText(/upiši svoju email adresu/)).toBeVisible();
  });
});

// forgot-password/page.tsx: regex; EmailRequestDto: MaxLength(254).
test.describe('zaboravljena lozinka: email', () => {
  const mail = (n: number) => 'a'.repeat(n - '@example.test'.length) + '@example.test';
  async function submit(page: Page, email: string) {
    await page.goto('/forgot-password');
    await page.locator('#email').fill(email);
    await page.getByRole('button', { name: 'Pošalji link' }).click();
  }
  for (const [name, value] of [['prazno', ''], ['bez domena', 'ana'], ['bez tačke', 'a@b'], ['razmak u sredini', 'a b@c.rs']]) {
    test(`${name}: odbijeno`, async ({ page }) => {
      const calls = await mock(page, `${AUTH}/auth/forgot-password`, { json: {} });
      await submit(page, value);
      await expect(alerts(page)).toHaveText(/ispravnu email/);
      expect(calls).toHaveLength(0);
    });
  }
  for (const [name, value] of [['najkraći a@b.c', 'a@b.c'], ['max-1 (253)', mail(253)], ['max (254)', mail(254)], ['unicode', 'žana@example.test']]) {
    test(`${name}: prihvaćeno (pravi API)`, async ({ page }) => {
      await submit(page, value);
      await expect(page.getByRole('heading', { name: /Proveri svoj mejl/ })).toBeVisible();
    });
  }
  for (const n of [255, 5000]) {
    test(`[BUG-05] ${n === 255 ? 'max+1 (255)' : 'predugačko (5000)'}: poruka na srpskom`, async ({ page }) => {
      await submit(page, mail(n));
      await expect(alerts(page)).toBeVisible();
      await expect(alerts(page)).not.toHaveText(/The field|must be/);
    });
  }
});

// Ista pravila kao registracija (password.ts, ResetPasswordRequestDto).
test.describe('nova lozinka', () => {
  async function submit(page: Page, password: string, confirm = password) {
    const calls = await mock(page, `${AUTH}/auth/reset-password`, { json: {} });
    await page.goto('/reset-password?token=t');
    await page.locator('#password').fill(password);
    await page.locator('#confirmPassword').fill(confirm);
    await page.getByRole('button', { name: 'Sačuvaj lozinku' }).click();
    return calls;
  }
  for (const [name, pw, confirm, msg] of [
    ['prazno', '', '', /najmanje 8/], ['min-1 (7)', 'Lozin1!', 'Lozin1!', /najmanje 8/], ['bez broja', 'Lozinkaa!', 'Lozinkaa!', /broj/],
    ['različite', 'Lozinka1!', 'Lozinka1?', /ne podudaraju/], ['max+1 (73)', 'Aa1!' + 'x'.repeat(69), 'Aa1!' + 'x'.repeat(69), /najviše 72/],
  ] as const) {
    test(`${name}: odbijeno`, async ({ page }) => {
      const calls = await submit(page, pw, confirm);
      await expect(alerts(page)).toHaveText(msg);
      expect(calls).toHaveLength(0);
    });
  }
  for (const [name, pw] of [['min (8)', 'Lozink1!'], ['min+1 (9)', 'Lozinka1!'], ['max (72)', 'Aa1!' + 'x'.repeat(68)], ['unicode', 'Contraseña1🎉']]) {
    test(`${name}: prihvaćeno`, async ({ page }) => {
      const calls = await submit(page, pw);
      await expect(page.getByRole('heading', { name: /Lozinka je promenjena/ })).toBeVisible();
      expect(calls[0].body).toEqual({ token: 't', password: pw, confirmPassword: pw });
    });
  }
  test('nevažeći token (pravi API)', async ({ page }) => {
    await page.goto('/reset-password?token=nevazeci');
    await page.locator('#password').fill('Lozinka1!');
    await page.locator('#confirmPassword').fill('Lozinka1!');
    await page.getByRole('button', { name: 'Sačuvaj lozinku' }).click();
    await expect(page.getByRole('heading', { name: 'Link više ne važi' })).toBeVisible();
  });
  test('[BUG-05] token duži od 200 znakova: poruka na srpskom', async ({ page }) => {
    await page.goto(`/reset-password?token=${'t'.repeat(201)}`);
    await page.locator('#password').fill('Lozinka1!');
    await page.locator('#confirmPassword').fill('Lozinka1!');
    await page.getByRole('button', { name: 'Sačuvaj lozinku' }).click();
    await expect(alerts(page).or(page.getByRole('heading', { name: 'Link više ne važi' })).first()).toBeVisible();
    await expect(page.locator('main')).not.toContainText(/The field|must be/);
  });
});

test.describe('potvrda mejla i ponovno slanje', () => {
  test('nevažeći token (pravi API)', async ({ page }) => {
    await page.goto('/verify-email?token=nevazeci');
    await expect(page.getByRole('heading', { name: 'Link više ne važi' })).toBeVisible();
  });
  test('token se šalje samo jednom', async ({ page }) => {
    const calls = await mock(page, `${AUTH}/auth/confirm-email`, { status: 500, json: {} });
    await page.goto('/verify-email?token=abc');
    await expect(page.getByRole('heading', { name: 'Potvrda nije uspela' })).toBeVisible();
    expect(calls).toHaveLength(1);
  });
  test('prazan email', async ({ page }) => {
    await page.goto('/verify-email');
    await page.getByRole('button', { name: /Pošalji ponovo/ }).click();
    await expect(alerts(page)).toHaveText(/Upiši email/);
  });
  test('najkraći email a@b.c: prihvaćeno (pravi API)', async ({ page }) => {
    await page.goto('/verify-email');
    await page.locator('#email').fill('a@b.c');
    await page.getByRole('button', { name: /Pošalji ponovo/ }).click();
    await expect(page.getByText('Poslali smo novi link')).toBeVisible();
  });
  for (const [name, value] of [['neispravan format', 'ana'], ['max+1 (255)', 'a'.repeat(242) + '@example.test']]) {
    test(`[BUG-05] ${name}: poruka na srpskom`, async ({ page }) => {
      await page.goto('/verify-email');
      await page.locator('#email').fill(value);
      await page.getByRole('button', { name: /Pošalji ponovo/ }).click();
      await expect(alerts(page)).toBeVisible();
      await expect(alerts(page)).not.toHaveText(/invalid format|The field|must be/);
    });
  }
});
