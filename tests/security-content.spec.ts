import { expect, test, type APIRequestContext } from '@playwright/test';
import { PAYMENTS, newStudent, seed } from './helpers';

const s = seed();
const auth = (token: string) => ({ Authorization: `Bearer ${token}` });

async function ebook(request: APIRequestContext, extra = {}) {
  const owner = await newStudent(request);
  const res = await request.post(`${PAYMENTS}/payments`, {
    headers: auth(owner.accessToken),
    data: { courseId: s.courseId, productType: 'Ebook', payerName: 'Nova Osoba', ...extra },
  });
  expect(res.status()).toBe(201);
  const body = await res.json();
  return { id: body.paymentId as string, amount: body.amount as number, owner };
}

test.describe('uplate: pristup preko API-ja', () => {
  for (const [name, method, path] of [['otkaže', 'POST', '/cancel'], ['pročita', 'GET', ''], ['preuzme uplatnicu za', 'GET', '/slip']]) {
    test(`[BUG-22] student ne može da ${name} tuđu uplatu`, async ({ request }) => {
      const { id } = await ebook(request);
      const res = await request.fetch(`${PAYMENTS}/payments/${id}${path}`, { method, headers: auth(s.active.accessToken) });
      expect([403, 404]).toContain(res.status());
    });
  }
  test('[BUG-22] iznos ne određuje klijent', async ({ request }) => {
    const [normal, cheated] = await Promise.all([ebook(request), ebook(request, { amount: 1, currency: 'EUR' })]);
    expect(cheated.amount).toBe(normal.amount);
    expect(cheated.amount).not.toBe(1);
  });
  test('student ne može da potvrdi uplatu ni da čita sve planove', async ({ request }) => {
    const { id, owner } = await ebook(request);
    expect((await request.post(`${PAYMENTS}/payments/${id}/confirm`, { headers: auth(owner.accessToken) })).status()).toBe(403);
    expect((await request.get(`${PAYMENTS}/payments/plans`, { headers: auth(owner.accessToken) })).status()).toBe(403);
  });
});

for (const route of ['/uslovi-koriscenja', '/politika-privatnosti']) {
  test(`[BUG-23] ${route}: podaci o vlasniku su popunjeni`, async ({ page }) => {
    // Namerno pada i dok stoji napomena o demo podacima, da se ne zaborave pre puštanja.
    await page.goto(route);
    await expect(page.locator('main')).not.toContainText(/\[[^\]]+\]|TODO|XXX|UPISATI|uskoro|demo verzija/i);
  });
}
