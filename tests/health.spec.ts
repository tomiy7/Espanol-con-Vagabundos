import { expect, test } from '@playwright/test';
import { FAULT_SITE, loginAs, seed, type Role } from './helpers';

const s = seed();
const DEV_URL = process.env.DEV_URL ?? 'http://localhost:3000';

test('[BUG-01] radna kopija aplikacije (next dev, :3000) se kompajlira i otvara', async ({ page }) => {
  const response = await page.goto(DEV_URL + '/');
  expect(response!.status()).toBe(200);
});

const PUBLIC: [string, number, RegExp][] = [
  ['/', 200, /Español con Vagabundos/],
  ['/courses', 200, /Naši kursevi/],
  [`/courses/${s.courseId}`, 200, /Kurs španskog/],
  [`/courses/${s.courseId}/lessons/${s.lessons[0].id}`, 200, /Lekcije/],
  ['/enrollment', 200, /Prijava na kurs/],
  ['/login', 200, /Prijava/],
  ['/register', 200, /Pridruži nam se/],
  ['/forgot-password', 200, /Zaboravljena lozinka/],
  ['/reset-password', 200, /Link više ne važi/],
  ['/reset-password?token=x', 200, /Postavi novu lozinku/],
  ['/verify-email', 200, /Link više ne važi/],
  ['/uslovi-koriscenja', 200, /Uslovi korišćenja/],
  ['/politika-privatnosti', 200, /Politika privatnosti/],
  ['/invitations/nepostojeci-token', 200, /Učitavanje poziva|Poziv ne postoji/],
  ['/ova-strana-ne-postoji', 404, /Stranica nije pronađena/],
  ['/courses/nije-uuid', 404, /Stranica nije pronađena/],
  ['/courses/00000000-0000-0000-0000-000000000000', 404, /Stranica nije pronađena/],
];

for (const [route, status, heading] of PUBLIC) {
  test(`ruta ${route.replace(s.courseId, ':id').replace(s.lessons[0].id, ':lessonId')} -> ${status}, bez grešaka u konzoli`, async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));
    page.on('console', (m) => m.type() === 'error' && !/404/.test(m.text()) && errors.push(m.text()));
    const response = await page.goto(route);
    expect(response!.status()).toBe(status);
    await expect(page.locator('h1').first()).toHaveText(heading);
    await page.waitForLoadState('load');
    expect(errors).toEqual([]);
  });
}

test('nepostojeća lekcija postojećeg kursa -> 404', async ({ page }) => {
  const response = await page.goto(`/courses/${s.courseId}/lessons/00000000-0000-0000-0000-000000000000`);
  expect(response!.status()).toBe(404);
});

for (const route of ['/my-account', '/admin', '/admin/payments', '/admin/groups', '/admin/users', '/professor', '/professor/groups', '/professor/payments', `/admin/groups/${s.openGroup}`, `/professor/groups/${s.openGroup}`]) {
  test(`gost na ${route.replace(s.openGroup, ':id')} ide na /login`, async ({ page }) => {
    await page.goto(route);
    await expect(page).toHaveURL(/\/login$/);
  });
}

const FORBIDDEN: [Role, string][] = [
  ['student', '/admin/users'], ['student', '/professor/groups'], ['professor', '/admin/payments'], ['admin', '/professor/groups'],
];
for (const [role, route] of FORBIDDEN) {
  test(`${role} nema pristup ${route}`, async ({ page }) => {
    await loginAs(page, s[role]);
    await page.goto(route);
    await expect(page.getByRole('heading', { name: 'Nemaš pristup ovoj stranici' })).toBeVisible();
  });
}

const ALLOWED: [Role, string, RegExp][] = [
  ['admin', '/admin', /^Uplate$/], ['professor', '/professor/payments', /^Uplate$/], ['admin', '/admin/groups', /^Grupe$/], ['admin', '/admin/users', /^Korisnici$/],
  ['admin', `/admin/groups/${s.openGroup}`, /Kurs španskog/], ['professor', '/professor', /Moje grupe/],
  ['professor', `/professor/groups/${s.activeGroup}`, /Kurs španskog/], ['student', '/my-account', /Moji kursevi/],
];
for (const [role, route, heading] of ALLOWED) {
  test(`${role} otvara ${route.replace(/[0-9a-f-]{36}/, ':id')}`, async ({ page }) => {
    await loginAs(page, s[role]);
    await page.goto(route);
    await expect(page.locator('h2').filter({ hasText: heading }).first()).toBeVisible();
  });
}

test('istekao token se tretira kao odjava', async ({ page }) => {
  const part = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  await loginAs(page, { accessToken: `${part({ alg: 'HS256' })}.${part({ sub: '1', role: 'admin', exp: 1 })}.x`, refreshToken: 'x' });
  await page.goto('/admin/users');
  await expect(page).toHaveURL(/\/login$/);
});

test('[BUG-15] naslov stranice kursa ima naziv sajta kao i ostale strane', async ({ page }) => {
  await page.goto(`/courses/${s.courseId}`);
  await expect(page).toHaveTitle(/\| Español con Vagabundos$/);
});

test('robots.txt i sitemap.xml', async ({ request }) => {
  const robots = await (await request.get('/robots.txt')).text();
  expect(robots).toContain('Disallow: /admin');
  const map = await (await request.get('/sitemap.xml')).text();
  expect(map).toContain(`/courses/${s.courseId}`);
});

test('sitemap radi i kad Courses servis vraća 500', async ({ request }) => {
  const res = await request.get(`${FAULT_SITE}/sitemap.xml`);
  expect(res.status()).toBe(200);
  expect(await res.text()).toContain('/register');
});
