import { expect, test, type Page } from '@playwright/test';
import { GROUPS, loginAs, mock, seed } from './helpers';

const s = seed();
const form = (page: Page) => page.locator('main form');

async function choosePair(page: Page, email: string) {
  await page.goto('/enrollment');
  await page.getByRole('button', { name: /^U paru/ }).click();
  await page.locator('#partner-email').fill(email);
  await page.getByRole('button', { name: 'Nastavi', exact: true }).click();
}

test('„Nastavi” je onemogućeno dok način nije izabran', async ({ page }) => {
  await page.goto('/enrollment');
  await expect(page.getByText('Izabrani kurs:')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Nastavi', exact: true })).toBeDisabled();
});

test('individualno: prijava se šalje kao poruka sa nazivom kursa', async ({ page }) => {
  const calls = await mock(page, '**/api/contact', { json: { ok: true } });
  await page.goto(`/enrollment?courseId=${s.courseId}`);
  await page.getByRole('button', { name: /^Individualno/ }).click();
  await page.getByRole('button', { name: 'Nastavi', exact: true }).click();
  await form(page).locator('[name=name]').fill('Ana');
  await form(page).locator('[name=email]').fill('ana@example.test');
  await page.getByRole('button', { name: 'Pošalji prijavu' }).click();
  await expect(form(page).getByRole('status')).toHaveText(/poslata/);
  expect(calls[0].body.message).toContain('individualna nastava');
});

test('prijavljenom korisniku su ime i email popunjeni', async ({ page }) => {
  await loginAs(page, s.student);
  await page.goto('/enrollment');
  await page.getByRole('button', { name: /^Individualno/ }).click();
  await page.getByRole('button', { name: 'Nastavi', exact: true }).click();
  await expect(form(page).locator('[name=email]')).toHaveValue(s.student.email);
});

test.describe('email prijatelja (type=email, tekst: „Unesi e-mail adresu…”)', () => {
  for (const [name, value] of [['prazno', ''], ['neispravan format', 'nije-mejl'], ['samo razmaci', '   ']]) {
    test(`[BUG-07] ${name}: ne prolazi dalje`, async ({ page }) => {
      await choosePair(page, value);
      await expect(page.getByRole('heading', { name: 'Pošalji prijavu' })).toBeHidden();
    });
  }
  for (const [name, value] of [['najkraći (a@b.c)', 'a@b.c'], ['max (254)', 'a'.repeat(241) + '@example.test'], ['unicode', 'žana@example.test']]) {
    test(`${name}: ulazi u poruku`, async ({ page }) => {
      await choosePair(page, value);
      const message = await form(page).locator('[name=message]').inputValue();
      // WebKit/Chromium mogu unicode domen prevesti u punycode; lokalni deo ostaje.
      expect(message).toContain(value.split('@')[1]);
    });
  }
  test('[BUG-07] predugačko (3000): poruka ne prelazi granicu od 2000', async ({ page }) => {
    await choosePair(page, 'a'.repeat(3000) + '@example.test');
    const box = form(page).locator('[name=message]');
    if (await box.isVisible()) expect((await box.inputValue()).length).toBeLessThanOrEqual(2000);
  });
});

test('promena načina sakriva započetu prijavu', async ({ page }) => {
  await choosePair(page, 'a@b.rs');
  await expect(page.getByRole('heading', { name: 'Pošalji prijavu' })).toBeVisible();
  await page.getByRole('button', { name: /^Individualno/ }).click();
  await expect(page.getByRole('heading', { name: 'Pošalji prijavu' })).toBeHidden();
});

test('nepoznat courseId u adresi: bira se postojeći kurs', async ({ page }) => {
  await page.goto('/enrollment?courseId=nepostojeci');
  await expect(page.getByText(/Izabrani kurs: Kurs/)).toBeVisible();
});

test.describe('grupno', () => {
  test('gost dobija link za prijavu', async ({ page }) => {
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await expect(page.locator('main').getByRole('link', { name: 'Prijavi se' })).toHaveAttribute('href', '/login');
  });
  test('već prijavljen student ne može ponovo', async ({ page }) => {
    await loginAs(page, s.active);
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await expect(page.getByText('Već si prijavljen/a na ovaj kurs.')).toBeVisible();
  });
  test('popunjena grupa: dugme onemogućeno', async ({ page }) => {
    await loginAs(page, s.student);
    await mock(page, /\/enrollments\/mine/, { json: [] });
    await mock(page, new RegExp(`${GROUPS}/groups/available`), { json: [{ id: 'g', courseId: s.courseId, type: 'Group', status: 'Ready', memberCount: 6, minSize: 3, maxSize: 6, formationWindowEndsAt: null, slots: [] }] });
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await expect(page.getByText('0 slobodnih mesta')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Prijavi se u ovu grupu' })).toBeDisabled();
  });
  test('odustajanje u potvrdi ne šalje prijavu', async ({ page }) => {
    await loginAs(page, s.student);
    const calls = await mock(page, `${GROUPS}/enrollments/group`, { json: {} }, 'POST');
    page.on('dialog', (d) => d.dismiss());
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await page.getByRole('button', { name: 'Prijavi se u ovu grupu' }).first().click();
    expect(calls).toHaveLength(0);
  });
  test('[BUG-08] broj rata je isti na početnoj i pri prijavi', async ({ page }) => {
    await page.goto('/');
    const home = await page.locator('main, body').first().innerText();
    const homeRates = /u (dve|tri|četiri|pet|šest) (?:jednake )?mesečne rate/i.exec(home)?.[1].toLowerCase();
    await loginAs(page, s.student);
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await expect(page.getByText(/rate; rokove/)).toBeVisible();
    const pickerRates = /(dve|tri|četiri|pet|šest) rate/i.exec(await page.locator('fieldset').innerText())?.[1].toLowerCase();
    expect(homeRates, 'početna strana pominje rate').toBeTruthy();
    expect(pickerRates).toBe(homeRates);
  });
});
