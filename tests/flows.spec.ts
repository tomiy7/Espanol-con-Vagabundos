import { expect, test } from '@playwright/test';
import { AUTH, GROUPS, alerts, loginAs, mailToken, newGroup, newStudent, seed, uid } from './helpers';

// Bez mokova: pravi Auth, Courses, Groups, Payments i Notifications (izolovana QA baza).
const s = seed();

async function uiRegister(page: import('@playwright/test').Page, change: Record<string, string> = {}) {
  const username = uid('r');
  const v = { firstName: 'Ana', lastName: 'Test', username, email: `${username}@example.test`, phone: '0612345678', password: 'Lozinka1!', confirmPassword: 'Lozinka1!', ...change };
  await page.goto('/register');
  for (const [id, value] of Object.entries(v)) await page.locator(`#${id}`).fill(value);
  await page.locator('#gender').selectOption('Female');
  await page.getByRole('button', { name: 'Registruj se' }).click();
  return v;
}

test('registracija -> mejl -> potvrda -> automatska prijava -> ponovna prijava', async ({ page, request }) => {
  const v = await uiRegister(page);
  await expect(page.getByRole('heading', { name: /Proveri svoj mejl/ })).toBeVisible();

  await page.goto('/login');
  await page.locator('#identifier').fill(v.username);
  await page.locator('#password').fill(v.password);
  await page.getByRole('button', { name: 'Prijavi se' }).click();
  await expect(page.getByText('još nije potvrđena')).toBeVisible();

  const token = await mailToken(request, v.email, 'verify-email');
  await page.goto(`/verify-email?token=${token}`);
  await expect(page.getByRole('heading', { name: /Email je potvrđen/ })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Vagabunda Ana' })).toBeVisible();
  await expect(page).toHaveURL(/3100\/$/);

  await page.goto(`/verify-email?token=${token}`); // link je jednokratan
  await expect(page.getByRole('heading', { name: 'Link više ne važi' })).toBeVisible();
});

test('[BUG-03] registracija sa imenom od 51 znaka: razumljiva greška uz polje, ne 500', async ({ page }) => {
  const response = page.waitForResponse((r) => r.url() === `${AUTH}/auth/register` && r.request().method() === 'POST', { timeout: 5000 }).catch(() => null);
  await uiRegister(page, { firstName: 'A'.repeat(51) });
  const res = await response;
  if (res) expect(res.status()).not.toBe(500);
  await expect(page.locator('#firstName-error')).toBeVisible();
});

test('nova lozinka: mejl -> promena -> stara ne radi, nova radi', async ({ page, request }) => {
  const u = await newStudent(request);
  await page.goto('/forgot-password');
  await page.locator('#email').fill(u.email);
  await page.getByRole('button', { name: 'Pošalji link' }).click();
  await expect(page.getByRole('heading', { name: /Proveri svoj mejl/ })).toBeVisible();
  const token = await mailToken(request, u.email, 'reset-password');
  await page.goto(`/reset-password?token=${token}`);
  await page.locator('#password').fill('NovaLoz2?');
  await page.locator('#confirmPassword').fill('NovaLoz2?');
  await page.getByRole('button', { name: 'Sačuvaj lozinku' }).click();
  await expect(page.getByRole('heading', { name: /Lozinka je promenjena/ })).toBeVisible();
  const login = (password: string) => request.post(`${AUTH}/auth/login`, { data: { identifier: u.username, password } });
  expect((await login(u.password)).status()).toBe(401);
  expect((await login('NovaLoz2?')).status()).toBe(200);
});

test('[BUG-04] zaboravljena lozinka sa drugačijom veličinom slova u mejlu šalje link', async ({ page, request }) => {
  const u = await newStudent(request);
  await page.goto('/forgot-password');
  await page.locator('#email').fill(u.email.replace('example', 'Example'));
  await page.getByRole('button', { name: 'Pošalji link' }).click();
  await expect(page.getByRole('heading', { name: /Proveri svoj mejl/ })).toBeVisible();
  await mailToken(request, u.email, 'reset-password');
});

test('[BUG-20] lozinka duža od 72 bajta se odbija pri registraciji', async ({ request }) => {
  const password = 'Aa1!' + 'x'.repeat(69);
  const username = `b20${Date.now().toString(36)}`;
  const res = await request.post(`${AUTH}/auth/register`, {
    data: { username, email: `${username}@example.test`, phone: '0612345678', password, confirmPassword: password, firstName: 'Nova', lastName: 'Osoba', gender: 'Female' },
  });
  expect(res.status()).toBe(400);
});

test('student: ulazak u grupu na rate -> promena plana -> otkazivanje', async ({ page, request }) => {
  const [u, group] = [await newStudent(request), await newGroup(request)];
  await loginAs(page, u);
  page.on('dialog', (d) => d.accept());
  await page.goto('/enrollment');
  await page.getByRole('button', { name: /^Grupno/ }).click();
  await page.getByRole('radio', { name: /Na rate/ }).check();
  await page.locator('li').filter({ hasText: `Utorak u ${group.time}` }).getByRole('button', { name: 'Prijavi se u ovu grupu' }).click();
  await expect(page.getByText('Uspešno si se prijavio/la u grupu!')).toBeVisible();

  await page.goto('/my-account');
  await expect(page.getByText('Čeka popunu grupe')).toBeVisible();
  await expect(page.getByText('Na rate', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: /Promeni na/ }).click();
  await expect(page.getByText('Način plaćanja je sada: odjednom.')).toBeVisible();
  await page.getByRole('button', { name: 'Otkaži prijavu' }).click();
  await expect(page.getByText(/je otkazana/)).toBeVisible();
  await expect(page.getByText('Otkazane prijave (1)')).toBeVisible();
});

test('admin: dodavanje polaznika -> pokretanje ispod minimuma -> zamrzavanje -> odmrzavanje', async ({ page, request }) => {
  const [u, group] = [await newStudent(request), await newGroup(request)];
  await loginAs(page, s.admin);
  page.on('dialog', (d) => d.accept());
  await page.goto(`/admin/groups/${group.id}`);
  await page.getByLabel('Pronađi polaznika').fill(u.username);
  await page.getByRole('button', { name: new RegExp(u.email) }).click();
  await page.getByRole('button', { name: 'Dodaj u grupu' }).click();
  await expect(page.getByText('Dodato u grupu: Nova Osoba.')).toBeVisible();
  await page.getByRole('button', { name: 'Pokreni grupu' }).click();
  await expect(page.getByText('Grupa je pokrenuta.')).toBeVisible();
  await page.getByRole('button', { name: 'Zamrzni' }).click();
  await expect(page.getByText('Upis je zamrznut: Nova Osoba.')).toBeVisible();
  await page.getByRole('button', { name: 'Odmrzni' }).click();
  await expect(page.getByText('Upis je odmrznut: Nova Osoba.')).toBeVisible();
  await page.getByRole('button', { name: 'Završi grupu' }).click();
  await expect(page.getByText('Grupa je završena.')).toBeVisible();
});

test('admin pravi grupu kroz formu, profesor je vidi', async ({ page, request }) => {
  const time = (await newGroup(request)).time; // zauzeto vreme: dokaz da se preklapanje odbija
  await loginAs(page, s.admin);
  await page.goto('/admin/groups');
  await page.getByRole('button', { name: '+ Nova grupa' }).click();
  for (const i of [1, 2, 3]) {
    await page.getByLabel(`Profesor, termin ${i}`).selectOption(s.professor.id);
    await page.getByLabel(`Vreme, termin ${i}`).fill(time);
  }
  await page.getByLabel('Dan, termin 1').selectOption('Tuesday');
  await page.getByRole('button', { name: 'Napravi grupu' }).click();
  await expect(alerts(page)).toHaveText(/Proveri termine i profesore/);
  for (const i of [1, 2, 3]) {
    await page.getByLabel(`Dan, termin ${i}`).selectOption('Sunday');
    await page.getByLabel(`Vreme, termin ${i}`).fill(`${String(Math.floor(Math.random() * 7) + i * 7 - 7).padStart(2, '0')}:${String(Math.floor(Math.random() * 60)).padStart(2, '0')}`);
  }
  await page.getByRole('button', { name: 'Napravi grupu' }).click();
  await expect(page.getByText('Grupa je napravljena.')).toBeVisible();
  const mine = await request.get(`${GROUPS}/groups?professorId=${s.professor.id}`, { headers: { Authorization: `Bearer ${s.professor.accessToken}` } });
  expect((await mine.json()).length).toBeGreaterThan(0);
});

test('profesor vidi kontakte polaznika svoje grupe', async ({ page }) => {
  await loginAs(page, s.professor);
  await page.goto(`/professor/groups/${s.activeGroup}`);
  await expect(page.getByRole('link', { name: s.active.email })).toHaveAttribute('href', `mailto:${s.active.email}`);
  await expect(page.getByRole('link', { name: '0612345678' }).first()).toHaveAttribute('href', 'tel:0612345678');
});

test.describe('lekcije', () => {
  const lesson = `/courses/${s.courseId}/lessons/${s.lessons[0].id}`;
  test('gost ne vidi sadržaj', async ({ page }) => {
    await page.goto(lesson);
    await expect(page.getByText('Lekcije su dostupne polaznicima kursa.')).toBeVisible();
  });
  test('student bez upisa ne vidi sadržaj', async ({ page }) => {
    await loginAs(page, s.student);
    await page.goto(lesson);
    await expect(page.getByText('Lekcije se otvaraju kad se upišeš')).toBeVisible();
  });
  test('API ne daje lekciju bez upisa', async ({ request }) => {
    const res = await request.get(`http://localhost:5102/courses/lessons/${s.lessons[0].id}`, { headers: { Authorization: `Bearer ${s.student.accessToken}` } });
    expect(res.status()).toBe(403);
  });
  test('upisan student: sadržaj, zadaci, progres se pamti i vraća', async ({ page }) => {
    await loginAs(page, s.active);
    await page.goto(`/courses/${s.courseId}`);
    await page.getByRole('link', { name: new RegExp(s.lessons[0].title) }).click();
    await expect(page).toHaveURL(new RegExp(s.lessons[0].id));
    await expect(page.getByRole('heading', { name: 'Zadaci za vežbu' })).toBeVisible();
    await page.getByRole('button', { name: 'Označi sekciju kao završenu' }).first().click();
    await expect(page.getByRole('progressbar', { name: 'Progres' })).toHaveAttribute('aria-valuenow', '50');
    await page.reload();
    await expect(page.getByRole('progressbar', { name: 'Progres' })).toHaveAttribute('aria-valuenow', '50');
    await page.getByRole('button', { name: 'Vrati sekciju na nezavršeno' }).click();
    await expect(page.getByRole('progressbar', { name: 'Progres' })).toHaveAttribute('aria-valuenow', '0');
    await page.getByRole('button', { name: new RegExp(s.lessons[1].title) }).click();
    await expect(page).toHaveURL(new RegExp(s.lessons[1].id));
  });
});
