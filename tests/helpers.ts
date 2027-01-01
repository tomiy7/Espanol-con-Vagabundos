import { expect, type APIRequestContext, type Page, type Route } from '@playwright/test';
import { readFileSync } from 'node:fs';
import path from 'node:path';

type Account = { id: string; username: string; email: string; accessToken: string; refreshToken: string };
type Seed = {
  password: string; courseId: string; activeGroup: string; openGroup: string;
  lessons: { id: string; title: string }[];
  admin: Account; professor: Account; student: Account; active: Account; pending: Account;
};
export type Role = 'admin' | 'professor' | 'student' | 'active' | 'pending';

export const seed = (): Seed => JSON.parse(readFileSync(path.join(__dirname, '.auth', 'seed.json'), 'utf8'));

export const AUTH = 'http://localhost:5101';
export const COURSES = 'http://localhost:5102';
export const GROUPS = 'http://localhost:5103';
export const PAYMENTS = 'http://localhost:5104';
export const MAILPIT = 'http://localhost:8125';
/** Instanca sajta ciji je Courses servis pokvaren (vidi qa-env/cors-proxy.mjs). */
export const FAULT_SITE = 'http://localhost:3101';
/** Koliko najduze korisnik sme da ceka na poruku kad server ne odgovara. */
export const HANG_LIMIT = 20_000;

/** Prijava preko tokena; upisuje se samo jednom po tabu, pa odjava u testu ostaje odjava. */
export async function loginAs(page: Page, account: Pick<Account, 'accessToken' | 'refreshToken'>) {
  await page.addInitScript(([a, r]) => {
    if (sessionStorage.getItem('qa')) return;
    sessionStorage.setItem('qa', '1');
    localStorage.setItem('accessToken', a);
    localStorage.setItem('refreshToken', r);
  }, [account.accessToken, account.refreshToken]);
}

const CORS = {
  'access-control-allow-origin': '*',
  'access-control-allow-headers': '*, authorization, content-type',
  'access-control-allow-methods': 'GET,POST,PUT,PATCH,DELETE,OPTIONS',
};

type Reply = { status?: number; json?: unknown; body?: string; contentType?: string; delay?: number } | 'hang' | 'offline';

/** Zamenjuje odgovor servisa. Vraca listu presretnutih zahteva (bez preflight-a). */
export async function mock(page: Page, url: string | RegExp, reply: Reply, method?: string) {
  const calls: { method: string; body: any }[] = [];
  await page.route(url, async (route: Route) => {
    const request = route.request();
    if (request.method() === 'OPTIONS') return route.fulfill({ status: 204, headers: CORS });
    if (method && request.method() !== method) return route.fallback();
    let body: unknown = null;
    try { body = request.postDataJSON(); } catch { body = request.postData(); }
    calls.push({ method: request.method(), body });
    if (reply === 'hang') return; // nikad ne odgovara
    if (reply === 'offline') return route.abort('connectionrefused');
    if (reply.delay) await new Promise((r) => setTimeout(r, reply.delay));
    await route.fulfill({
      status: reply.status ?? 200,
      headers: CORS,
      contentType: reply.contentType ?? 'application/json',
      body: reply.body ?? JSON.stringify(reply.json ?? null),
    }).catch(() => {});
  });
  return calls;
}

/** Next ima svoj prazan role=alert (route announcer), zato se traze samo nasi. */
export const alerts = (page: Page) => page.locator('[role="alert"]:not(#__next-route-announcer__)');

export const uid = (prefix = 'q') => `${prefix}${Date.now().toString(36)}${Math.random().toString(36).slice(2, 7)}`;

export async function mailToken(request: APIRequestContext, email: string, route: 'verify-email' | 'reset-password' | 'invitations') {
  let token = '';
  await expect.poll(async () => {
    const found = await (await request.get(`${MAILPIT}/api/v1/search`, { params: { query: `to:"${email}"` } })).json();
    for (const m of found.messages ?? []) {
      const full = await (await request.get(`${MAILPIT}/api/v1/message/${m.ID}`)).json();
      const hit = `${full.HTML} ${full.Text}`.match(new RegExp(route === 'invitations' ? 'invitations/([\\w-]+)' : `${route}\\?token=([\\w-]+)`));
      if (hit) { token = hit[1]; return true; }
    }
    return false;
  }, { timeout: 30_000, message: `mejl ${route} za ${email}` }).toBe(true);
  return token;
}

/** Nov potvrdjen student preko pravog API-ja i mejla. */
export async function newStudent(request: APIRequestContext, password = 'Lozinka1!', username = uid('s')) {
  const email = `${username}@example.test`;
  const created = await request.post(`${AUTH}/auth/register`, {
    data: { username, email, phone: '0612345678', password, confirmPassword: password, firstName: 'Nova', lastName: 'Osoba', gender: 'Female' },
  });
  expect(created.status()).toBe(201);
  const confirmed = await request.post(`${AUTH}/auth/confirm-email`, { data: { token: await mailToken(request, email, 'verify-email') } });
  expect(confirmed.ok()).toBe(true);
  return { username, email, password, ...(await confirmed.json()) as { accessToken: string; refreshToken: string } };
}

/** Poziv pravog API-ja u ime naloga; baca gresku ako ne uspe. */
export async function api(request: APIRequestContext, token: string, method: 'GET' | 'POST' | 'PUT', url: string, data?: unknown) {
  const res = await request.fetch(url, { method, data, headers: { Authorization: `Bearer ${token}` } });
  if (!res.ok()) throw new Error(`${method} ${url} -> ${res.status()} ${await res.text()}`);
  const text = await res.text();
  return text ? JSON.parse(text) : null;
}

/** Potvrdjena grupa (3 polaznika + datum): posle nje Payments pravi planove i uplatnice. */
export async function confirmedGroup(request: APIRequestContext, paymentPlan = 'Full') {
  const s = seed();
  const [group, ...students] = await Promise.all([newGroup(request), newStudent(request), newStudent(request), newStudent(request)]);
  for (const u of students) await api(request, u.accessToken, 'POST', `${GROUPS}/enrollments/group`, { groupId: group.id, paymentPlan });
  await api(request, s.admin.accessToken, 'PUT', `${GROUPS}/groups/${group.id}/planned-start`, { plannedStartAt: new Date(Date.now() + 20 * 864e5).toISOString() });
  for (const u of students) await expect.poll(async () => (await api(request, u.accessToken, 'GET', `${PAYMENTS}/payments/plans/mine`)).length, { timeout: 30_000, message: 'plan placanja' }).toBe(1);
  return { group, students };
}

/** Nova otvorena grupa; termini su nasumicni jer profesor ne sme imati preklapanje. */
export async function newGroup(request: APIRequestContext) {
  const s = seed();
  for (let i = 0; i < 25; i++) {
    const time = `${String(Math.floor(Math.random() * 24)).padStart(2, '0')}:${String(Math.floor(Math.random() * 60)).padStart(2, '0')}:00`;
    const res = await request.post(`${GROUPS}/groups`, {
      headers: { Authorization: `Bearer ${s.admin.accessToken}` },
      data: { courseId: s.courseId, formationWindowDays: 30, slots: ['Tuesday', 'Thursday', 'Saturday'].map((dayOfWeek) => ({ dayOfWeek, time, professorId: s.professor.id })) },
    });
    if (res.ok()) return { id: (await res.json()).groupId as string, time: time.slice(0, 5) };
  }
  throw new Error('grupa nije napravljena');
}

/** Lokalna vrednost za <input type="datetime-local"> u zoni testa (Europe/Belgrade = zona racunara). */
export function localInput(date: Date) {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${p(date.getMonth() + 1)}-${p(date.getDate())}T${p(date.getHours())}:${p(date.getMinutes())}`;
}
