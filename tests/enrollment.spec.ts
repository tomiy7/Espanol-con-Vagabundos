import { expect, test, type Page } from '@playwright/test';
import { AUTH, GROUPS, alerts, loginAs, mock, seed } from './helpers';

const s = seed();
const main = (page: Page) => page.locator('main');

async function choose(page: Page, type: RegExp) {
  await page.goto('/enrollment');
  await page.getByRole('button', { name: type }).click();
}

for (const type of [/^Individualno/, /^U paru/, /^Grupno/]) {
  test(`gost (${type.source}): link za prijavu vraća na isti kurs`, async ({ page }) => {
    await choose(page, type);
    await expect(main(page).getByRole('link', { name: 'Prijavi se' })).toHaveAttribute('href', `/login?next=${encodeURIComponent(`/enrollment?courseId=${s.courseId}`)}`);
  });
}

test('posle prijave se vraća na započet upis', async ({ page }) => {
  await choose(page, /^Individualno/);
  await main(page).getByRole('link', { name: 'Prijavi se' }).click();
  await page.locator('#identifier').fill(s.student.username);
  await page.locator('#password').fill(s.password);
  await page.getByRole('button', { name: 'Prijavi se' }).click();
  await expect(page).toHaveURL(new RegExp(`/enrollment\\?courseId=${s.courseId}$`));
});

for (const next of ['https://example.com/x', '//example.com', '/\\example.com', 'javascript:alert(1)']) {
  test(`?next=${next} ne vodi van sajta`, async ({ page }) => {
    await page.goto(`/login?next=${encodeURIComponent(next)}`);
    await page.locator('#identifier').fill(s.student.username);
    await page.locator('#password').fill(s.password);
    await page.getByRole('button', { name: 'Prijavi se' }).click();
    await expect(page).toHaveURL(/^http:\/\/localhost:3100\/$/);
  });
}

test('individualno: bez izabranog profesora se ne šalje', async ({ page }) => {
  await loginAs(page, s.student);
  const calls = await mock(page, `${GROUPS}/enrollments/individual`, { json: {} }, 'POST');
  await choose(page, /^Individualno/);
  await page.getByRole('button', { name: 'Pošalji prijavu' }).click();
  await expect(alerts(page)).toHaveText('Izaberi profesora.');
  expect(calls).toHaveLength(0);
});

test('individualno: šalje profesora i način plaćanja, samo jednom', async ({ page }) => {
  await loginAs(page, s.student);
  const calls = await mock(page, `${GROUPS}/enrollments/individual`, { json: { enrollmentId: 'e', groupId: 'g' }, delay: 800 }, 'POST');
  await choose(page, /^Individualno/);
  await page.getByLabel('Profesor').selectOption(s.professor.id);
  await page.getByRole('radio', { name: /Na rate/ }).check();
  await page.getByRole('button', { name: 'Pošalji prijavu' }).dblclick();
  await expect(page.getByText('Prijava je poslata!')).toBeVisible();
  expect(calls.map((c) => c.body)).toEqual([{ courseId: s.courseId, professorId: s.professor.id, paymentPlan: 'Installments' }]);
});

test('individualno: kad nema profesora, upućuje na kontakt', async ({ page }) => {
  await loginAs(page, s.student);
  await mock(page, `${AUTH}/auth/professors`, { json: [] });
  await choose(page, /^Individualno/);
  await expect(page.getByText('Trenutno nema slobodnih profesora')).toBeVisible();
});

test.describe('e-mail partnera', () => {
  for (const [name, value] of [['prazno', ''], ['neispravan format', 'nije-mejl'], ['samo razmaci', '   '], ['svoja adresa', s.student.email.toUpperCase()]]) {
    test(`[BUG-07] ${name}: ne šalje se`, async ({ page }) => {
      await loginAs(page, s.student);
      const calls = await mock(page, `${GROUPS}/enrollments/invite-partner`, { json: {} }, 'POST');
      await choose(page, /^U paru/);
      await page.locator('#partner-email').fill(value);
      await page.getByRole('button', { name: 'Pošalji poziv' }).click();
      await expect(alerts(page)).toHaveText(/Unesi/);
      expect(calls).toHaveLength(0);
    });
  }
  test('greška servera je na srpskom, a unos ostaje', async ({ page }) => {
    await loginAs(page, s.student);
    await mock(page, `${GROUPS}/enrollments/invite-partner`, { status: 400, json: { code: 'INVALID_INVITATION', detail: 'Too many invitations' } }, 'POST');
    await choose(page, /^U paru/);
    await page.locator('#partner-email').fill('a@b.rs');
    await page.getByRole('button', { name: 'Pošalji poziv' }).click();
    await expect(alerts(page)).toHaveText(/Poziv nije moguće poslati/);
    await expect(page.locator('#partner-email')).toHaveValue('a@b.rs');
  });
});

for (const type of [/^Individualno/, /^U paru/]) {
  test(`već upisan student ne može ponovo (${type.source})`, async ({ page }) => {
    await loginAs(page, s.active);
    await choose(page, type);
    await expect(page.getByText('Već si prijavljen/a na ovaj kurs.')).toBeVisible();
  });
}

test('nepoznat courseId u adresi: bira se postojeći kurs', async ({ page }) => {
  await page.goto('/enrollment?courseId=nepostojeci');
  await expect(main(page).getByRole('button', { name: /^Kurs/, pressed: true })).toBeVisible();
});

test.describe('grupno', () => {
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
