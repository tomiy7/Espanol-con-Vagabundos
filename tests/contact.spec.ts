import { expect, test, type Page } from '@playwright/test';
import { mock } from './helpers';

// Pravila (ContactForm.tsx i api/contact/route.ts): ime 2-80, email do 254, poruka 10-2000.
const VALID = { name: 'Ana', email: 'ana@example.test', message: 'Zanima me kurs.' };
const mail = (n: number) => 'a'.repeat(n - '@example.test'.length) + '@example.test';

type Case = [string, Partial<typeof VALID>, boolean];
const CASES: Case[] = [
  ['ime prazno', { name: '' }, false], ['ime min-1 (1)', { name: 'A' }, false], ['ime min (2)', { name: 'An' }, true],
  ['ime max (80)', { name: 'A'.repeat(80) }, true], ['ime max+1 (81)', { name: 'A'.repeat(81) }, false],
  ['ime unicode', { name: 'Жељка Ñandú 🎉' }, true], ['ime samo razmaci', { name: '     ' }, false],
  ['email prazan', { email: '' }, false], ['email bez tačke (a@b)', { email: 'a@b' }, false], ['email najkraći (a@b.c)', { email: 'a@b.c' }, true],
  ['email max+1 (255)', { email: mail(255) }, false],
  ['poruka prazna', { message: '' }, false], ['poruka min-1 (9)', { message: 'x'.repeat(9) }, false], ['poruka min (10)', { message: 'x'.repeat(10) }, true],
  ['poruka max (2000)', { message: 'x'.repeat(2000) }, true], ['poruka max+1 (2001)', { message: 'x'.repeat(2001) }, false],
  ['poruka predugačka (100000)', { message: 'x'.repeat(100000) }, false], ['poruka unicode', { message: '¿Qué tal? Здраво 🎉🎉' }, true],
];

// U QA okruzenju RESEND_API_KEY je prazan: ispravan unos prolazi validaciju i staje na 500
// "nije podešeno", pa se nijedan mejl ne salje.
test.describe('server /api/contact', () => {
  for (const [name, change, ok] of [...CASES, ['email max (254)', { email: mail(254) }, true] as Case]) {
    test(`${name}: ${ok ? 'prolazi validaciju' : '400'}`, async ({ request }) => {
      const res = await request.post('/api/contact', { data: { ...VALID, ...change } });
      if (!ok) return expect(res.status()).toBe(400);
      expect(res.status()).toBe(500);
      expect((await res.json()).message).toContain('nije podešeno');
    });
  }
  test('neispravan JSON: 400', async ({ request }) => {
    const res = await request.post('/api/contact', { headers: { 'content-type': 'application/json' }, data: Buffer.from('{nije json') });
    expect(res.status()).toBe(400);
  });
  test('honeypot: tiho 200', async ({ request }) => {
    expect((await request.post('/api/contact', { data: { website: 'x' } })).status()).toBe(200);
  });
  test('GET nije dozvoljen: 405', async ({ request }) => {
    expect((await request.get('/api/contact')).status()).toBe(405);
  });
});

async function open(page: Page) {
  await page.goto('/');
  await page.getByRole('button', { name: 'Kontaktiraj nas.' }).click();
  return page.getByRole('dialog');
}

test.describe('forma u modalu', () => {
  // Kucanje je sporo za velike vrednosti; insertText se ponasa kao lepljenje i postuje maxlength.
  for (const [name, change, ok] of CASES.filter(([n]) => !/max\+1|predug|razmaci|bez tačke/.test(n))) {
    test(`${name}: ${ok ? 'šalje se' : 'blokirano u pregledaču'}`, async ({ page }) => {
      const calls = await mock(page, '**/api/contact', { json: { ok: true } });
      const dialog = await open(page);
      for (const [field, value] of Object.entries({ ...VALID, ...change })) {
        await dialog.locator(`[name=${field}]`).focus();
        if (field === Object.keys(change)[0] && /min-1|min \(/.test(name)) await page.keyboard.type(value);
        else if (value) await page.keyboard.insertText(value);
      }
      await dialog.getByRole('button', { name: 'Pošalji poruku' }).click();
      if (ok) {
        await expect(dialog.getByRole('status')).toHaveText(/Poruka je poslata/);
        expect(calls[0].body).toMatchObject({ ...VALID, ...change });
        await expect(dialog.locator('[name=message]')).toHaveValue('');
      } else {
        expect(await dialog.locator('form').evaluate((f: HTMLFormElement) => f.checkValidity())).toBe(false);
        expect(calls).toHaveLength(0);
      }
    });
  }
  for (const [field, max] of [['name', 80], ['email', 254], ['message', 2000]] as const) {
    test(`${field} max+1 (${max + 1}): polje prima najviše ${max}`, async ({ page }) => {
      const dialog = await open(page);
      await dialog.locator(`[name=${field}]`).focus();
      await page.keyboard.insertText('x'.repeat(max + 1));
      expect((await dialog.locator(`[name=${field}]`).inputValue()).length).toBe(max);
    });
  }
  test('poruka od samih razmaka: greška servera se prikazuje, unos ostaje', async ({ page }) => {
    const dialog = await open(page);
    await dialog.locator('[name=name]').fill('Ana');
    await dialog.locator('[name=email]').fill('ana@example.test');
    await dialog.locator('[name=message]').fill(' '.repeat(12));
    await dialog.getByRole('button', { name: 'Pošalji poruku' }).click();
    await expect(dialog.getByRole('status')).toHaveText(/između 10 i 2000/);
    await expect(dialog.locator('[name=name]')).toHaveValue('Ana');
  });
  test('[BUG-13] polja imaju vidljivu ili aria oznaku (ne samo placeholder)', async ({ page }) => {
    const dialog = await open(page);
    for (const field of ['name', 'email', 'message']) {
      const labelled = await dialog.locator(`[name=${field}]`).evaluate((e: HTMLInputElement) => Boolean(e.labels?.length || e.getAttribute('aria-label') || e.getAttribute('aria-labelledby')));
      expect.soft(labelled, field).toBe(true);
    }
  });
});
