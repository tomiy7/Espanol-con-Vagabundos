import { expect, test, type APIRequestContext } from '@playwright/test';
import { PAYMENTS, newStudent, seed } from './helpers';

const s = seed();
const auth = (token: string) => ({ Authorization: `Bearer ${token}` });

async function payment(request: APIRequestContext, amount = 39400) {
  const owner = await newStudent(request);
  const res = await request.post(`${PAYMENTS}/payments`, {
    headers: auth(owner.accessToken),
    data: { courseId: s.courseId, productType: 'Course', payerName: 'Nova Osoba', amount, currency: 'RSD' },
  });
  return { res, id: res.ok() ? ((await res.json()).paymentId as string) : '', owner };
}

test.describe('uplate: pristup preko API-ja', () => {
  test('[BUG-22] student ne može da otkaže tuđu uplatu', async ({ request }) => {
    const { id } = await payment(request);
    const res = await request.post(`${PAYMENTS}/payments/${id}/cancel`, { headers: auth(s.active.accessToken) });
    expect([403, 404]).toContain(res.status());
  });
  test('[BUG-22] student ne može da pročita tuđu uplatu', async ({ request }) => {
    const { id } = await payment(request);
    const res = await request.get(`${PAYMENTS}/payments/${id}`, { headers: auth(s.active.accessToken) });
    expect([403, 404]).toContain(res.status());
  });
  test('[BUG-22] iznos ne određuje klijent (1 RSD za kurs od 39.400)', async ({ request }) => {
    const { res } = await payment(request, 1);
    if (!res.ok()) return; // odbijeno: ispravno
    const mine = await request.get(`${PAYMENTS}/payments/${(await res.json()).paymentId}`, { headers: auth(s.admin.accessToken) });
    expect((await mine.json()).amount).not.toBe(1);
  });
  test('student ne može da potvrdi uplatu', async ({ request }) => {
    const { id, owner } = await payment(request);
    expect((await request.post(`${PAYMENTS}/payments/${id}/confirm`, { headers: auth(owner.accessToken) })).status()).toBe(403);
  });
});

for (const route of ['/uslovi-koriscenja', '/politika-privatnosti']) {
  test(`[BUG-23] ${route}: podaci o vlasniku su popunjeni`, async ({ page }) => {
    await page.goto(route);
    await expect(page.locator('main')).not.toContainText(/\[[^\]]+\]|TODO|XXX|UPISATI|uskoro/i);
  });
}
