import { expect, test } from '@playwright/test';

// Spora mreza: HTML je vidljiv i polja primaju unos, a JavaScript jos stize.
for (const [route, fields, next] of [
  ['/register', { '#firstName': 'Ana', '#username': 'ana_t' }, '#email'],
  ['/login', { '#identifier': 'ana_t' }, '#password'],
] as const) {
  test(`[BUG-24] ${route}: tekst unet pre učitavanja JavaScript-a ostaje u poljima`, async ({ page }) => {
    let release = () => {};
    const gate = new Promise<void>((resolve) => { release = resolve; });
    await page.route('**/_next/static/**/*.js', async (r) => { await gate; await r.continue(); });
    await page.goto(route, { waitUntil: 'commit' });
    for (const [selector, value] of Object.entries(fields)) await page.locator(selector).fill(value);
    release();
    await page.waitForLoadState('load');
    await page.waitForTimeout(2000);
    // Korisnik nastavlja u sledecem polju; tada React ponovo iscrta formu.
    await page.locator(next).pressSequentially('a@b.rs');
    for (const [selector, value] of Object.entries(fields)) await expect(page.locator(selector)).toHaveValue(value);
  });
}
