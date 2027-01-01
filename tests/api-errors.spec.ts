import { expect, test, type Page } from '@playwright/test';
import { AUTH, COURSES, FAULT_SITE, GROUPS, HANG_LIMIT, PAYMENTS, alerts, loginAs, mock, seed, type Role } from './helpers';

const s = seed();

// ---------- Forme: 500, offline, bez odgovora, neispravan odgovor ----------
type FormCase = { name: string; api: string | RegExp; busy: string; run: (page: Page) => Promise<void>; error: (page: Page) => ReturnType<Page['locator']> };

const FORMS: FormCase[] = [
  {
    name: 'prijava', api: `${AUTH}/auth/login`, busy: 'Prijavljujem...', error: alerts,
    run: async (page) => { await page.goto('/login'); await page.locator('#identifier').fill('ana'); await page.locator('#password').fill('x'); await page.getByRole('button', { name: 'Prijavi se' }).click(); },
  },
  {
    name: 'registracija', api: `${AUTH}/auth/register`, busy: 'Registrujem...', error: alerts,
    run: async (page) => {
      await mock(page, /\/auth\/check-/, { json: { available: true } });
      await page.goto('/register');
      for (const [id, v] of Object.entries({ firstName: 'Ana', lastName: 'Test', username: 'ana_t', email: 'a@b.rs', phone: '0612345678', password: 'Lozinka1!', confirmPassword: 'Lozinka1!' })) await page.locator(`#${id}`).fill(v);
      await page.locator('#gender').selectOption('Female');
      await page.getByRole('button', { name: 'Registruj se' }).click();
    },
  },
  {
    name: 'zaboravljena lozinka', api: `${AUTH}/auth/forgot-password`, busy: 'Šaljem...', error: alerts,
    run: async (page) => { await page.goto('/forgot-password'); await page.locator('#email').fill('a@b.rs'); await page.getByRole('button', { name: 'Pošalji link' }).click(); },
  },
  {
    name: 'nova lozinka', api: `${AUTH}/auth/reset-password`, busy: 'Čuvam...', error: alerts,
    run: async (page) => { await page.goto('/reset-password?token=t'); await page.locator('#password').fill('Lozinka1!'); await page.locator('#confirmPassword').fill('Lozinka1!'); await page.getByRole('button', { name: 'Sačuvaj lozinku' }).click(); },
  },
  {
    name: 'kontakt', api: '**/api/contact', busy: 'Šaljem...', error: (page) => page.getByRole('dialog').getByRole('status'),
    run: async (page) => {
      await page.goto('/'); await page.getByRole('button', { name: 'Kontaktiraj nas.' }).click();
      const d = page.getByRole('dialog');
      await d.locator('[name=name]').fill('Ana'); await d.locator('[name=email]').fill('a@b.rs'); await d.locator('[name=message]').fill('Poruka za test');
      await d.getByRole('button', { name: 'Pošalji poruku' }).click();
    },
  },
];

for (const f of FORMS) {
  test.describe(`forma: ${f.name}`, () => {
    test('500 (JSON)', async ({ page }) => {
      await mock(page, f.api, { status: 500, json: { title: 'x' } });
      await f.run(page);
      await expect(f.error(page)).toBeVisible();
      await expect(page.getByRole('button', { name: f.busy })).toBeHidden();
    });
    test('500 (HTML stek) se ne prikazuje korisniku', async ({ page }) => {
      await mock(page, f.api, { status: 500, body: '<pre>System.Exception SECRET_STACK</pre>', contentType: 'text/html' });
      await f.run(page);
      await expect(f.error(page)).toBeVisible();
      await expect(page.locator('body')).not.toContainText('SECRET_STACK');
    });
    test('offline', async ({ page }) => {
      await mock(page, f.api, 'offline');
      await f.run(page);
      await expect(f.error(page)).toBeVisible();
      await expect(page.getByRole('button', { name: f.busy })).toBeHidden();
    });
    test(`[BUG-17] server ne odgovara: poruka za najviše ${HANG_LIMIT / 1000}s`, async ({ page }) => {
      await mock(page, f.api, 'hang');
      await f.run(page);
      await expect(page.getByRole('button', { name: f.busy })).toBeDisabled();
      await expect(f.error(page)).toBeVisible({ timeout: HANG_LIMIT });
    });
    test('dupli klik i Enter šalju samo jedan zahtev', async ({ page }) => {
      const calls = await mock(page, f.api, { status: 500, json: {}, delay: 1500 });
      await page.addInitScript(() => {
        // Drugi klik odmah posle prvog, kao pravi dupli klik.
        document.addEventListener('click', (e) => {
          const b = (e.target as Element).closest<HTMLButtonElement>('button[type=submit]');
          if (b && !b.dataset.qa) { b.dataset.qa = '1'; setTimeout(() => b.click(), 0); setTimeout(() => b.click(), 60); }
        }, true);
      });
      await f.run(page);
      await page.keyboard.press('Enter');
      await expect(f.error(page)).toBeVisible();
      expect(calls).toHaveLength(1);
    });
  });
}

test.describe('prijava: neispravan odgovor sa statusom 200', () => {
  for (const [name, reply] of [['prazan objekat {}', { json: {} }], ['pogrešna polja', { json: { token: 'x' } }], ['neispravan token', { json: { accessToken: 'nije-jwt', refreshToken: 'x' } }]] as const) {
    test(`[BUG-18] ${name}: ostaje na prijavi uz grešku`, async ({ page }) => {
      await mock(page, `${AUTH}/auth/login`, reply);
      await FORMS[0].run(page);
      await page.waitForTimeout(1500);
      expect.soft(await page.evaluate(() => localStorage.getItem('accessToken')), 'sačuvan token').toBeNull();
      await expect(page).toHaveURL(/\/login$/);
      await expect(alerts(page)).toBeVisible();
    });
  }
  for (const [name, reply] of [['HTML umesto JSON-a', { body: '<html></html>', contentType: 'text/html' }], ['null', { json: null }], ['prekinut JSON', { body: '{"accessToken":' }]] as const) {
    test(`${name}: greška, bez prijave`, async ({ page }) => {
      await mock(page, `${AUTH}/auth/login`, reply);
      await FORMS[0].run(page);
      await expect(alerts(page)).toBeVisible();
      await expect(page).toHaveURL(/\/login$/);
    });
  }
});

test('registracija: provera korisničkog imena vraća 500', async ({ page }) => {
  await mock(page, /\/auth\/check-/, { status: 500, json: {} });
  await page.goto('/register');
  // Zauzetost se proverava tek kad su sva polja ispravna (BUG-14).
  for (const [id, v] of Object.entries({ firstName: 'Ana', lastName: 'Test', username: 'ana_t', email: 'a@b.rs', phone: '0612345678', password: 'Lozinka1!', confirmPassword: 'Lozinka1!' })) await page.locator(`#${id}`).fill(v);
  await page.locator('#gender').selectOption('Female');
  await page.getByRole('button', { name: 'Registruj se' }).click();
  await expect(alerts(page)).toHaveText(/Greška pri povezivanju/);
});

// ---------- Učitavanje podataka ----------
type LoadCase = { name: string; role: Role | 'guest'; route: string; api: string | RegExp; error: RegExp; retry: boolean; open?: (page: Page) => Promise<void> };
const LOADS: LoadCase[] = [
  { name: 'moj nalog: podaci', role: 'student', route: '/my-account', api: `${AUTH}/auth/me`, error: /Nije moguće učitati|Greška pri povezivanju/, retry: true },
  { name: 'moj nalog: moji kursevi', role: 'student', route: '/my-account', api: `${GROUPS}/enrollments/mine`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'moj nalog: uplate', role: 'student', route: '/my-account', api: `${PAYMENTS}/payments/my`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'moj nalog: planovi', role: 'student', route: '/my-account', api: `${PAYMENTS}/payments/plans/mine`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'prijava: profesori', role: 'student', route: '/enrollment', api: `${AUTH}/auth/professors`, error: /Došlo je do greške|nije dostupan/, retry: true, open: (page) => page.getByRole('button', { name: /^Individualno/ }).click() },
  { name: 'profesor: uplate', role: 'professor', route: '/professor/payments', api: `${PAYMENTS}/payments/plans`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'prijava: lista kurseva', role: 'guest', route: '/enrollment', api: `${COURSES}/courses`, error: /grešk/i, retry: false },
  { name: 'prijava: grupe', role: 'student', route: '/enrollment', api: /\/groups\/available/, error: /Došlo je do greške|nije dostupan/, retry: true, open: (page) => page.getByRole('button', { name: /^Grupno/ }).click() },
  { name: 'kurs: provera pristupa', role: 'active', route: `/courses/${s.courseId}`, api: /\/enrollments\/access/, error: /trenutno ne može da se proveri/, retry: false },
  { name: 'lekcija: sadržaj', role: 'active', route: `/courses/${s.courseId}/lessons/${s.lessons[0].id}`, api: /\/courses\/lessons\//, error: /Sadržaj nije učitan/, retry: true },
  { name: 'admin: uplate', role: 'admin', route: '/admin/payments', api: `${PAYMENTS}/payments/pending`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'admin: grupe', role: 'admin', route: '/admin/groups', api: `${GROUPS}/groups`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'admin: grupa', role: 'admin', route: `/admin/groups/${s.openGroup}`, api: `${GROUPS}/groups/${s.openGroup}`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'admin: korisnici', role: 'admin', route: '/admin/users', api: `${AUTH}/auth/admin/users`, error: /Došlo je do greške|nije dostupan/, retry: true },
  { name: 'profesor: grupe', role: 'professor', route: '/professor/groups', api: /5103\/groups\?/, error: /Došlo je do greške|nije dostupan/, retry: true },
];

for (const c of LOADS) {
  test.describe(`učitavanje: ${c.name}`, () => {
    const go = async (page: Page) => {
      if (c.role !== 'guest') await loginAs(page, s[c.role]);
      await page.goto(c.route);
      await c.open?.(page);
    };
    for (const [name, reply] of [['500', { status: 500, json: {} }], ['offline', 'offline']] as const) {
      test(`${name}: poruka${c.retry ? ' i uspešno „Pokušaj ponovo”' : ''}`, async ({ page }) => {
        await mock(page, c.api, reply);
        await go(page);
        await expect(page.locator('main')).toContainText(c.error);
        if (!c.retry) return;
        await page.unrouteAll();
        await page.locator('main').getByRole('button', { name: 'Pokušaj ponovo' }).click();
        await expect(page.locator('main')).not.toContainText(c.error);
      });
    }
    test('[BUG-19] neispravan odgovor (200 sa {}): stranica ne puca i ne prikazuje tehničku grešku', async ({ page }) => {
      const crashes: string[] = [];
      page.on('pageerror', (e) => crashes.push(e.message));
      await mock(page, c.api, { json: {} });
      await go(page);
      await page.waitForTimeout(1500);
      expect.soft(crashes).toEqual([]);
      await expect.soft(page.locator('body')).not.toContainText(/not iterable|Spread syntax|Symbol\.iterator|is not a function|undefined|Cannot read|Nešto nije u redu|Invalid Date/);
      await expect(page.locator('header')).toBeVisible();
    });
  });
}

test('[BUG-17] učitavanje bez odgovora: „Moj nalog” javlja problem', async ({ page }) => {
  await loginAs(page, s.student);
  await mock(page, `${AUTH}/auth/me`, 'hang');
  await page.goto('/my-account');
  await expect(page.getByText('Učitavanje tvog naloga...')).toBeVisible();
  await expect(page.getByText('Učitavanje tvog naloga...')).toBeHidden({ timeout: HANG_LIMIT });
});

test('401 usred sesije: odjava i povratak na prijavu', async ({ page }) => {
  await loginAs(page, s.student);
  await mock(page, `${AUTH}/auth/me`, { status: 401, json: {} });
  await page.goto('/my-account');
  await expect(page).toHaveURL(/\/login$/);
});

test('403 u panelu: razumljiva poruka', async ({ page }) => {
  await loginAs(page, s.admin);
  await mock(page, `${AUTH}/auth/admin/users`, { status: 403, json: {} });
  await page.goto('/admin/users');
  await expect(page.locator('main')).toContainText('Nemaš dozvolu');
});

test('gubitak mreže usred rada: greška, pa oporavak kad se mreža vrati', async ({ page, context }) => {
  await page.goto('/login');
  await page.locator('#identifier').fill(s.student.username);
  await page.locator('#password').fill(s.password);
  await context.setOffline(true);
  await page.getByRole('button', { name: 'Prijavi se' }).click();
  await expect(alerts(page)).toHaveText(/Greška pri povezivanju/);
  await context.setOffline(false);
  await page.getByRole('button', { name: 'Prijavi se' }).click();
  await expect(page).toHaveURL(/3100\/$/);
});

// ---------- Akcije: dupli klik i greška ----------
test.describe('akcije se ne šalju dvaput', () => {
  test.beforeEach(async ({ page }) => { page.on('dialog', (d) => d.accept()); });

  test('potvrda uplate', async ({ page }) => {
    await loginAs(page, s.admin);
    await mock(page, `${PAYMENTS}/payments/pending`, { json: [{ id: 'p1', userId: s.student.id, courseId: s.courseId, productType: 'Course', amount: 1, currency: 'RSD', referenceNumber: '1', createdAt: '2026-12-01T10:00:00Z' }] });
    await mock(page, `${PAYMENTS}/payments/plans`, { json: [] });
    const calls = await mock(page, /\/payments\/p1\/confirm/, { status: 204, body: '', delay: 800 }, 'POST');
    await page.goto('/admin/payments');
    await page.getByRole('button', { name: 'Potvrdi uplatu' }).dblclick();
    await expect(page.getByText(/Uplata potvrđena/)).toBeVisible();
    expect(calls).toHaveLength(1);
  });
  test('ulazak u grupu', async ({ page }) => {
    await loginAs(page, s.student);
    const calls = await mock(page, `${GROUPS}/enrollments/group`, { json: {}, delay: 800 }, 'POST');
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await page.getByRole('button', { name: 'Prijavi se u ovu grupu' }).first().dblclick();
    await expect(page.getByText('Uspešno si se prijavio/la')).toBeVisible();
    expect(calls).toHaveLength(1);
  });
  test('ulazak u popunjenu grupu (400): poruka na srpskom', async ({ page }) => {
    await loginAs(page, s.student);
    await mock(page, `${GROUPS}/enrollments/group`, { status: 400, json: { detail: 'Group is full', code: 'INVALID_ENROLLMENT' } }, 'POST');
    await page.goto('/enrollment');
    await page.getByRole('button', { name: /^Grupno/ }).click();
    await page.getByRole('button', { name: 'Prijavi se u ovu grupu' }).first().click();
    await expect(alerts(page)).toHaveText(/možda upravo popunila/);
  });
  test('nova grupa', async ({ page }) => {
    await loginAs(page, s.admin);
    const calls = await mock(page, `${GROUPS}/groups`, { status: 201, json: {}, delay: 800 }, 'POST');
    await page.goto('/admin/groups');
    await page.getByRole('button', { name: '+ Nova grupa' }).click();
    for (const i of [1, 2, 3]) await page.getByLabel(`Profesor, termin ${i}`).selectOption(s.professor.id);
    await page.getByRole('button', { name: 'Napravi grupu' }).dblclick();
    await expect(page.getByText('Grupa je napravljena.')).toBeVisible();
    expect(calls).toHaveLength(1);
  });
  test('ponovno slanje mejla', async ({ page }) => {
    const calls = await mock(page, `${AUTH}/auth/resend-confirmation`, { json: {}, delay: 800 }, 'POST');
    await page.goto('/verify-email');
    await page.locator('#email').fill('a@b.rs');
    await page.getByRole('button', { name: /Pošalji ponovo/ }).dblclick();
    await expect(page.getByText('Poslali smo novi link')).toBeVisible();
    expect(calls).toHaveLength(1);
  });
});

// ---------- Strane koje renderuje server ----------
test.describe('server-renderovane strane kad Courses/Directus ne rade', () => {
  test('početna radi bez Directusa (rezervni sadržaj)', async ({ page }) => {
    expect((await page.goto(`${FAULT_SITE}/`))!.status()).toBe(200);
    await expect(page.locator('h1')).toHaveText('Español con Vagabundos');
  });
  for (const route of ['/courses', '/courses/fault-500', '/courses/fault-html', '/courses/fault-empty']) {
    test(`${route}: razumljiva poruka, bez tehničkih detalja`, async ({ page }) => {
      await page.goto(FAULT_SITE + route);
      await expect(page.locator('main').getByRole('button', { name: 'Pokušaj ponovo' })).toBeVisible();
      await expect(page.locator('body')).not.toContainText('SECRET_STACK');
    });
  }
  test(`[BUG-17] /courses/:id kad Courses ne odgovara: odgovor za najviše ${HANG_LIMIT / 1000}s`, async ({ page }) => {
    await page.goto(`${FAULT_SITE}/courses/fault-hang`, { timeout: HANG_LIMIT });
  });
});
