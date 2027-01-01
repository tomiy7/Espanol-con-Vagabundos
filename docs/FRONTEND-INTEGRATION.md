# Vodič za frontend: API, lokalni rad, testiranje i šta se sprema

> **Stanje na dan 2027-01-01.** Backend: `feature/promotions-ebook` (sadrži sve otvorene PR-ove). Front: `feature/frontend` (`93d935e`).
> Ovaj fajl zamenjuje `docs/API-CONTRACT.md` sa grane fronta. Kad se backend promeni, menja se ovaj fajl.
>
> Oznake: ✅ radi · 🔜 planirano, **još ne postoji** · ❓ čeka odluku

**Glavno pravilo:** kurs se ne kupuje dugmetom. Učenik se upiše → grupa se popuni i dobije datum → uplatnica stiže sama →
osoblje potvrdi uplatu. Lekcije otvara **start grupe**, ne uplata.

1. [Uradi prvo](#1-uradi-prvo) · 2. [Lokalno okruženje](#2-lokalno-okruženje) · 3. [Prijava i tokeni](#3-prijava-i-tokeni) ·
4. [Tokovi](#4-tokovi) · 5. [API po servisu](#5-api-po-servisu) · 6. [Greške](#6-greške) · 7. [Testiranje](#7-testiranje-sa-fronta) ·
8. [Šta se sprema](#8-šta-se-sprema-na-backendu)

### Šta je novo (30. 12. – 1. 1.)

| Novo | Šta front treba da uradi | Gde |
|---|---|---|
| Napredak se čuva na serveru | Umesto `localStorage` koristiti rute za napredak; procenat po lekciji je `completedSections / totalSections` | [§5](#napredak-) |
| Akcije | Precrtana i nova cena iz `/pricing/quote`, uz tekst „važi za upis do …“ | [§4](#akcije) |
| Unos akcija (osoblje) | Ekran sa unosom, spiskom i dva dugmeta. „Prekini“ (`end`): ko se već upisao zadržava popust. „Poništi“ (`void`): ko još nema uplatnicu gubi popust | [§4](#akcije) |
| E-knjiga | Kupovina i preuzimanje; dostupna i polazniku posle prve plaćene rate | [§4](#e-knjiga) |
| Mejlovi o uplatama, ponovno izdavanje, spisak ko kasni | Ekrani za osoblje | [§4](#mejlovi-o-uplatama), [§5](#payments-) |
| Zamrznut učenik | Vidi već otvorene lekcije, nove mu se ne otvaraju | [§5](#groups-upisi-) |
| Bagovi iz `QA_REPORT.md` | Ništa: BUG-22 i serverski deo za BUG-03, 04 i 20 su rešeni. Lozinka ima najviše 72 bajta (`č`, `š` i slično su po 2) | [§3](#nalog-) |

Pravila su potvrđena: akcija se računa po danu upisa, lekcije su otvorene i bez uplate, a kurs se završava sam kad je sve označeno i prođe
poslednja nedelja.

### Kako ovo dati svom Claude Code-u

Na grani `feature/frontend` je starija verzija ovog fajla. Dok se grane ne spoje, važi ona sa `feature/promotions-ebook`. Nalepiti u Claude Code,
otvoren u ovom repozitorijumu:

```text
Radiš na frontendu (folder frontend/, grana feature/frontend). Backend je gotov na grani feature/promotions-ebook.
1. Pokreni `git fetch` i pročitaj ceo vodič:
   git show origin/feature/promotions-ebook:docs/FRONTEND-INTEGRATION.md
   To je jedini važeći opis API-ja. docs/API-CONTRACT.md i verzija vodiča na ovoj grani su zastareli.
2. Ako nešto nije jasno, proveri u kodu backenda na istoj grani (npr. git show origin/feature/promotions-ebook:<putanja>).
   Ne menjaj Services/ ni BuildingBlocks/ i ne izmišljaj rute ni polja. Ako nešto nedostaje, napiši šta treba backendu.
3. Uporedi vodič sa kodom fronta: „Šta je novo“, „Ispraviti na frontu“ i „Backend je spreman, ekrani nedostaju“.
   Za svaku stavku proveri u kodu da li je već urađena.
4. Ne menjaj ništa još. Predloži plan po prioritetu: prvo ono što je pokvareno, pa napredak, akcije i uplate. Sačekaj moju potvrdu.
Greške prikazuj po polju `code`, a cene i popuste nikad ne računaj na frontu.
```

Posle spajanja u `dev` isti fajl je na `dev` grani, pa u tekstu zameniti ime grane.

---

## 1. Uradi prvo

### Spajanje grana ⚠️

Grana fronta ima izmene u Courses servisu kojih na backend grani **još nema**. Probno spajanje (2026-12-29, u privremenoj kopiji)
prošlo je sve API scenarije iz [§7](#7-testiranje-sa-fronta), pa izmene treba preuzeti pravim spajanjem, ne pisati ponovo.

Šta donosi grana fronta:

- **`sectionIds`** u `lessons[]`. Bez njega stranica kursa puca (`[...sectionIds]` u `useLessonProgress.ts`).
- **`price`, `ebook_price` i `points` kao `float`.** Radi i kad je kolona `real` i kad je `numeric`. Sadašnja backend grana na `real`
  vraća `500` za `/courses`, `/pricing` i lekcije.
- **Pregled iz Directus-a:** uz zaglavlje `X-Preview-Secret` vidi se i neobjavljen kurs. Prazan `PREVIEW_SECRET` = isključeno.
  Osoblje vidi i neobjavljene lekcije.

Konflikti i kako ih rešiti:

- [ ] `.gitignore`: zadržati obe strane.
- [ ] `docker-compose.yml`: zadržati blok `frontend` i **samo jedan** `payments.api` (grana fronta ga je pomerila naviše), a
  `PUBLIC_PAYMENTS_URL` prebaciti na port 5005.
- [ ] `docs/FRONTEND-INTEGRATION.md`: zadržati ovu verziju. Dve rečenice o `sectionIds` sa grane fronta već su u [§5](#5-api-po-servisu).

### Ispraviti na frontu

- [x] Osvežavanje tokena i odjava na serveru: urađeno na frontu u `93d935e` (`src/lib/auth/session.ts`).
- [ ] **Port za Payments:** `http://localhost:5005` u `frontend/.env.example`, `.env.local` i `PUBLIC_PAYMENTS_URL` u compose-u
  (5004 je Notifications).
- [ ] **Kontakt polaznika** (`app/professor/groups/[groupId]`): `getUserById` profesoru sada vraća `403`, pa se telefon i mejl
  ne vide. Čitati `email` i `phone` iz `members[]` u `GET /groups/{id}` i dodati ih u tip `GroupMember`.
- [ ] **`payments.ts`:** `confirm` i `cancel` vraćaju `204` bez tela (ne `{ message }`); potvrđuje i profesor. Iz `createPayment`
  izbaciti `amount` i `currency`.
- [ ] **`BuyCourseButton`** se nigde ne koristi i šalje `productType: "Course"` → uvek `400`. Obrisati ili prepraviti za e-knjigu ([§4](#e-knjiga)).
- [ ] **Tekst na `/admin/payments`** „polaznik dobija pristup kursu“ posle potvrde uplate nije tačan: pristup daje start grupe.
- [ ] **Stranica `/invitations/{token}`** ne postoji, a mejl za par vodi na nju ([§4](#par)).
- [ ] **Par i individualno** više ne moraju preko kontakt forme: poziv ide na mejl partnera ([§4](#par)), a profesor se bira iz
  liste ([§4](#individualno)).
- [ ] **Greške:** prikazivati svoj tekst po `code`. `message` i `detail` su na engleskom i mogu da se promene ([§6](#6-greške)).

### Backend je spreman, ekrani nedostaju

- [ ] „Moje uplate“: `GET /payments/plans/mine`, PDF uplatnice, promena odjednom/rate.
- [ ] Osoblje: planovi sa filterima, `needsReview` i beleženje odluke, ponovno izdavanje rate.
- [ ] Osoblje: ko kasni sa uplatom (`GET /payments/overdue`, ima i kontakt). Zatvaranje prazne grupe.
- [ ] Osoblje: pretraga učenika pri dodavanju u grupu, premeštanje u drugu grupu ([§4](#premeštanje-u-drugu-grupu)).
- [ ] „Pozivi za mene“: `GET /invitations/mine`, npr. posle prve prijave.
- [ ] Napredak sa servera umesto `local-progress.ts` ([§5](#napredak-)).
- [ ] Osoblje: unos, prekid i poništavanje akcija ([§4](#akcije)).
- [ ] Kupovina i preuzimanje e-knjige. Dodela termina za par i individualno. Pregled audit loga.

---

## 2. Lokalno okruženje

```bash
cp .env.example .env          # popuniti, vidi ispod
docker compose up -d --build
cd frontend && npm install && npm run dev      # .env.local po uzoru na .env.example
```

U `.env` obavezno: `DB_PASSWORD`, `JWT_SECRET` (bar 32 znaka), `RABBITMQ_PASSWORD`, `AUTH_SERVICE_ADMIN_TOKEN` (bar 32 znaka,
inače Auth ne startuje; prazno = nema imena i kontakata), `DIRECTUS_ADMIN_EMAIL`, `DIRECTUS_ADMIN_PASSWORD` i **`DIRECTUS_SECRET`**
(nema ga u `.env.example`). Za uplatnice treba i `PAYMENT_RECEIVER_ACCOUNT` (ispravan račun, 18 cifara), inače `503`.
Mejlovi o uplatama traže i `PAYMENTS_SERVICE_TOKEN` (nasumičan, bar 32 znaka); bez njega uplatnice rade, ali mejlovi čekaju.
`.env` se nikad ne komituje.

| Šta | Adresa | Provera |
|---|---|---|
| Auth | http://localhost:5001 | `/swagger` (nema `/health`) |
| Courses | http://localhost:5002 | `/swagger`, `/health` |
| Groups | http://localhost:5003 | `/swagger`, `/health` |
| Notifications | http://localhost:5004 | `/health` (front ga ne zove) |
| Payments | http://localhost:5005 | `/swagger`, `/health` |
| Mailpit (svi mejlovi) | http://localhost:8025 | |
| Directus | http://localhost:8055 | |
| RabbitMQ | http://localhost:15672 | |

- **CORS** dozvoljava samo `http://localhost:3000`. Na drugom portu (npr. 3001) pregledač blokira pozive.
- `/health` = `Degraded` (i dalje `200`): neka poruka nije obrađena, javiti backendu.
- Courses nema svoje migracije, tabele pravi Directus. Na praznoj bazi `GET /courses` vraća `500`.
- U kolekciji `courses` moraju postojati polja tipa **Decimal**, neobavezna: `price_individual`, `price_pair`, `price_group`.
- Slike idu iz Directus-a: `{DIRECTUS_URL}/assets/{thumbnail}`.

---

## 3. Prijava i tokeni

**Access token** važi 30 min, **refresh token** 60 dana i **jednokratan** je: svako osvežavanje vraća novi par.

Iz access tokena se čitaju `username`, `firstName`, `lastName`, `gender`, `exp` i, pod dugim nazivima (`http://schemas...`),
ID, mejl i uloga. `useAuth.ts` to već radi. Uloge su `student`, `professor`, `admin` (mala slova).

### Pravila za osvežavanje ✅

1. Osvežiti kad je access token istekao ili servis vrati `401`, pa zahtev ponoviti **jednom**.
2. Uvek samo jedno osvežavanje odjednom, i **između tabova**. Od dva istovremena, drugo dobija `401`.
3. Odmah sačuvati **oba** nova tokena.
4. Iskorišćen refresh token poslat ponovo **posle 10 s** Auth tretira kao krađu: korisnik se odjavljuje **sa svih uređaja**.
5. `401 INVALID_REFRESH_TOKEN` → na prijavu. `500` → stari token i dalje važi, pokušati kasnije.
6. Odgovor nije stigao (prekid mreže) → ponoviti jednom i odmah, a ako ni tada ne uspe, tražiti prijavu.

Primer `src/lib/auth/refresh.ts`, proveren nad pravim Auth-om (dva taba, `500`, bez mreže, izgubljen odgovor):

```ts
import { getApiBaseUrl } from "../api/config";
import { REFRESH_TOKEN_KEY, clearTokens, getAccessToken, setTokens } from "./tokens";

let inFlight: Promise<string | null> | null = null;

/** Vraća važeći access token; null = korisnik mora ponovo da se prijavi. */
export function refreshAccessToken(staleToken: string | null): Promise<string | null> {
    // U jednom tabu svi čekaju isti poziv, a Web Locks čuva redosled između tabova.
    inFlight ??= navigator.locks
        .request("auth-refresh", () => doRefresh(staleToken))
        .finally(() => { inFlight = null; });
    return inFlight;
}

async function doRefresh(staleToken: string | null): Promise<string | null> {
    // Drugi tab je možda već osvežio dok smo čekali bravu.
    const current = getAccessToken();
    if (current && current !== staleToken) return current;

    const refreshToken = window.localStorage.getItem(REFRESH_TOKEN_KEY);
    if (!refreshToken) { clearTokens(); return null; }
    if (!navigator.onLine) throw new Error("offline"); // ništa nije poslato, tokeni ostaju

    // Ako odgovor ne stigne, ponoviti samo jednom i odmah: posle 10 s to bi bila „krađa”.
    for (let attempt = 0; attempt < 2; attempt++) {
        let response: Response;
        try {
            response = await fetch(`${getApiBaseUrl("auth")}/auth/refresh`, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ refreshToken }),
                signal: AbortSignal.timeout(4000),
            });
        } catch { continue; }

        if (response.ok) {
            const tokens = await response.json();
            setTokens(tokens.accessToken, tokens.refreshToken);
            return tokens.accessToken;
        }
        if (response.status >= 500) throw new Error("auth unavailable"); // stari token i dalje važi
        break;
    }
    clearTokens();
    return null;
}
```

Gde ga uključiti:

- **`http.ts`, pre slanja:** `getAccessToken()` vraća `null` i za istekao token. Tada zvati `refreshAccessToken(readStoredAccessToken())`,
  a „nisi prijavljen“ javiti tek ako i to vrati `null`.
- **`http.ts`, na `401`:** umesto `clearTokens()` osvežiti i ponoviti zahtev jednom. Izuzetak iz `refreshAccessToken` prikazati kao
  „server nije dostupan“, bez odjave.
- **`useAuth.ts`:** tajmer umesto `clearTokens` neka zove osvežavanje oko minut pre isteka. Ako je pri otvaranju stranice token
  istekao, a refresh token postoji, držati `loading` dok se osvežavanje ne završi.
- Web Locks radi samo na HTTPS-u i na `localhost`-u.

### Nalog ✅

| Ruta | Telo | Odgovor |
|---|---|---|
| `POST /auth/register` | `username, email, phone, password, confirmPassword, firstName, lastName, gender` | `201 { message, email, emailConfirmationRequired }`, **bez tokena**. `409 USERNAME_EXISTS` / `EMAIL_EXISTS` |
| `POST /auth/confirm-email` | `{ token }` | `200 { accessToken, refreshToken }`, korisnik je prijavljen. `400 INVALID_TOKEN` |
| `POST /auth/login` | `{ identifier, password }` (mejl ili korisničko ime) | `200` tokeni · `401 INVALID_CREDENTIALS` · `403 EMAIL_NOT_CONFIRMED` → „Pošalji ponovo“ |
| `POST /auth/resend-confirmation` | `{ email }` | Uvek `200`; najviše jedan mejl u minutu |
| `POST /auth/forgot-password` | `{ email }` | Uvek `200` |
| `POST /auth/reset-password` | `{ token, password, confirmPassword }` | `200` → na prijavu; odjavljuje sve uređaje. `400 INVALID_TOKEN` |
| `POST /auth/refresh` | `{ refreshToken }` | `200` novi par · `401 INVALID_REFRESH_TOKEN` |
| `POST /auth/logout` [prijavljen] | `{ refreshToken }` | `200` |
| `GET /auth/check-username?username=` · `check-email?email=` | | `{ available }` |
| `GET /auth/me` [prijavljen] | | `id, username, email, phone, firstName, lastName, role, emailConfirmed, createdAt`. `gender` je uvek `""`, čitati ga iz tokena |

- Link za potvrdu važi 24 h, za novu lozinku 1 h. Oba su jednokratna i vode na `/verify-email?token=` i `/reset-password?token=`.
- **Validacija:** `username` 3–30 znakova (slova, cifre, `_`); telefon `06XXXXXXXX` ili `+3816XXXXXXXX`; ime i prezime do 50;
  `gender` je `Male` ili `Female`; lozinka bar 8 znakova sa malim i velikim slovom, cifrom i specijalnim znakom, najviše 72 bajta (č, ć, š, ž, đ su po dva).
- Mejl se čuva malim slovima. Prijava ne razlikuje velika i mala slova.
- Promena uloge stiže u token tek pri sledećem osvežavanju ili prijavi.

---

## 4. Tokovi

### Grupa

1. Učenik: `GET /groups/available?courseId=` → `POST /enrollments/group`. Ili osoblje: `POST /groups/{id}/members`.
2. Grupa sa 3 člana postaje `Ready` (najviše 6).
3. Osoblje: `PUT /groups/{id}/planned-start`. Dovoljno članova + datum = grupa je **potvrđena** (`confirmedAt`).
4. Payments pravi plan i uplate, obično za par sekundi. Ako cena nije uneta, plan je `AwaitingPrice` dok se ne unese.
   Uplatnica stiže i **mejlom** u roku od par minuta, vidi [Mejlovi o uplatama](#mejlovi-o-uplatama).
5. Učenik: `GET /payments/plans/mine` → `GET /payments/{id}/slip`. Osoblje: `POST /payments/{id}/confirm`.
6. Osoblje: `POST /groups/{id}/start` → upis je `Active`, prve 3 lekcije su otvorene, zatim još 3 svake nedelje.

Grupa pokrenuta bez planiranog datuma potvrđuje se pri startu. Pomeranje datuma pomera rokove neplaćenih uplata i šalje mejl.

**Način plaćanja** (`paymentPlan`: `Full` ili `Installments`, podrazumevano `Full`) šalje se pri upisu. Pre potvrde grupe menja se
kroz `PUT /enrollments/{id}/payment-plan`, a posle **samo** kroz `PUT /payments/plans/{planId}/kind`, dok ništa nije plaćeno.

### Premeštanje u drugu grupu

Osoblje: `POST /groups/{id}/members/{enrollmentId}/move` `{ targetGroupId }` → `204`. Primer: 6 + 2 postaje 4 + 4, po dogovoru sa
učenicima.

- Samo između otvorenih grupa (`type: Group`) istog kursa koje nisu počele. Ciljna ne sme biti puna.
- Potvrđena grupa ne sme pasti sa 3 na 2 člana. Rok formiranja ciljne grupe ovde ne važi.
- Upis, način plaćanja i uplate ostaju isti. Rokovi neplaćenih uplata prate datum nove grupe, uz malo kašnjenje. Učenik dobija mejl.
- `400 CANNOT_MOVE_MEMBER` · `404 GROUP_NOT_FOUND` / `ENROLLMENT_NOT_FOUND` · `409` osvežiti obe grupe i ponuditi ponovo.

### Mejlovi o uplatama

Šalju se sami, front ne zove ništa. U prilogu je PDF, a dugme vodi na početnu stranu sajta.

| Mejl | Kada |
|---|---|
| Uplatnica za ceo iznos ili prvu ratu | Čim se izda |
| Uplatnica za drugu ratu | 7 dana pre roka |
| Nova uplatnica | Posle promene načina plaćanja ili ponovnog izdavanja; kaže da staru ne koristi |
| Podsetnik | Jednom, 2 dana posle roka |

Za uplatu koja je plaćena ili poništena, ili dok je plan na pregledu (`needsReview`), mejl ne ide.

### Par

1. `POST /enrollments/invite-partner` `{ courseId, inviteeEmail, paymentPlan? }`. Partner **ne mora da ima nalog**. Dobija mejl sa
   linkom `/invitations/{token}`.
2. Stranica zove `GET /invitations/{token}` (bez prijave): `status`, `isExpired`, `courseName`, `inviterName`.
3. `POST /invitations/{token}/accept` `{ paymentPlan? }` ili `/decline`, **prijavljen nalogom sa mejlom na koji je poziv
   stigao**. Bez prijave `401` → prijava ili registracija, pa nazad na isti link. Drugi mejl → `404 INVITATION_NOT_FOUND`.
   Posle registracije otvoreni pozivi su i u `GET /invitations/mine`.
4. Osoblje dodeljuje termine (`assign-professor-slot`), pa datum i start kao za grupu.

Poziv važi 5 dana, najviše 2 pokušaja po mejlu i 10 poziva za 24 sata. Odgovor na slanje **ne govori** da li partner ima nalog ili
već ima upis na taj kurs; to drugo saznaje partner kad prihvati (`400`).

### Individualno

`POST /enrollments/individual` `{ courseId, professorId, paymentPlan? }` → grupa sa jednim članom, odmah `Ready`. Osoblje dodeljuje
termin (`slotIndex: 0`), pa datum i start. Profesor se bira iz `GET /auth/professors`. Ako izabrani više nije profesor →
`400 INVALID_ENROLLMENT`; ako provera nije uspela → `503 USER_CHECK_UNAVAILABLE` (pokušati ponovo).

Zato ovaj upis radi samo ako je u `.env` popunjen `AUTH_SERVICE_ADMIN_TOKEN` (bar 32 znaka); bez njega uvek stiže `503`.

### E-knjiga

`POST /payments` `{ courseId, productType: "Ebook", payerName }`, bez cene:

- `201` nova uplata · `200` već postoji neplaćena, vraća se ista.
- Odgovor: `paymentId, referenceNumber, amount, currency, qrCodeImageBase64` (PNG), `uplatnicaPdfBase64`.
- `409 ALREADY_OWNED` · `400 INVALID_PAYMENT` (nije u prodaji) · `404 COURSE_NOT_FOUND`.

Kurs uključuje e-knjigu.

**Preuzimanje:** `GET /courses/{courseId}/ebook` (adresa za Courses, prijavljen) → PDF. Kao i za uplatnicu, treba `fetch` → `blob()`.

- Smeju: ko ima potvrđenu uplatu za e-knjigu, polaznik sa bar jednom plaćenom ratom, i osoblje. Ne ističe sa pristupom lekcijama.
- Učeniku dugme prikazati po `GET /payments/ebook-access?courseId=` → `{ hasAccess }`. Osoblju ga prikazati uvek: ova ruta gleda samo uplate.
- `403 NO_EBOOK_ACCESS` · `404 EBOOK_NOT_FOUND` · `503 ACCESS_CHECK_UNAVAILABLE` / `EBOOK_UNAVAILABLE` (pokušati ponovo).

### Akcije

- **Cena na sajtu:** `GET /pricing/quote?courseId=&type=` (javno, adresa za Payments), `type`: `Individual` · `Pair` · `Group` · `Ebook`.
  Vraća `courseId, type, currency, listPrice, discount, total, promotion: { name, percent, endsAt } | null`. Kad cena nije uneta,
  `listPrice` i `total` su `null`. Precrtana cena je `listPrice`, a prikazuje se samo kad je `discount > 0`.
- Popust se računa samo na serveru. Uplatnica za kurs koristi akciju koja je važila **kad se učenik upisao**, i kad se grupa potvrdi kasnije:
  uz cenu napisati da važi za upis do kraja akcije. U paru se za oba partnera računa dan kad je poslat poziv koji je prihvaćen.
- Neplaćena uplatnica za e-knjigu zadržava stari iznos; za novu cenu je poništiti pa zatražiti ponovo.

| Ruta (osoblje) | Napomena |
|---|---|
| `GET /payments/promotions` | `id, name, percent, courseId, type, startsAt, endsAt, endedAt, status, createdByUserId, createdAt`. Status: `Scheduled` · `Active` · `Ended` |
| `POST /payments/promotions` | `{ name, percent, courseId?, type?, startsAt?, endsAt }` → `201`. `percent` 1–90. Bez kursa ili tipa = za sve, bez početka = odmah |
| `POST /payments/promotions/{id}/end` | Prekida akciju, `204`. Ko se upisao dok je važila, zadržava popust. Izmene nema: prekinuti i uneti novu |
| `POST /payments/promotions/{id}/void` | Poništava pogrešno unetu akciju, `204`. Ko još nema uplatnicu plaća bez nje, izdate uplatnice ostaju iste. Može i posle prekida; ponovljeno → `400 CANNOT_END_PROMOTION` |

`endsAt` nije uključen, a datum bez vremena je ponoć po UTC. Za „do 10. januara uključivo“ poslati ponoć 11. januara po lokalnom vremenu, sa zonom.

---

## 5. API po servisu

„Osoblje“ = profesor ili admin. Datumi su UTC (ISO 8601), a `time` termina je `"HH:mm:ss"`. Enum vrednosti su tekst.

### Auth: pretraga ljudi ✅

| Ruta | Ko | Napomena |
|---|---|---|
| `GET /auth/professors` | prijavljen | `[{ id, fullName }]` |
| `GET /auth/users/search?q=` | osoblje | Samo učenici, po imenu, korisničkom imenu ili mejlu: `[{ id, fullName, username, email }]`, najviše 20. `q` ima 3 do 100 znakova, inače `400 INVALID_SEARCH` |

### Auth, samo admin ✅

| Ruta | Napomena |
|---|---|
| `GET /auth/admin/users`, `GET /auth/admin/users/{id}` | Isti oblik kao `/auth/me`. Profesor dobija `403` |
| `PATCH /auth/admin/users/{id}/role` | `{ role }`. `400 CANNOT_CHANGE_OWN_ROLE` / `INVALID_ROLE` |

### Courses ✅

| Ruta | Ko | Napomena |
|---|---|---|
| `GET /courses` | javno | `id, name, slug, description, prices, thumbnail, level, durationWeeks` |
| `GET /courses/{id ili slug}` | javno | Isto + `lessons[]`: `id, title, order, recordingUrlDate` i, posle spajanja grana (§1), `sectionIds` |
| `GET /courses/{id}/pricing` | javno | `courseId, currency, individual, pair, group, ebook` |
| `GET /courses/lessons/{id}` | prijavljen | `courseId, title, order, recordingUrl, sections[], tasks[]` |

- `prices` = `{ individual, pair, group, ebook }`, po osobi u RSD; `null` = nije uneta. Staro polje `price` ne koristiti.
- `sections[].content` je JSON (Editor.js), a string ako u bazi nije ispravan JSON. `tasks[].question` je uvek **string**
  (često JSON u stringu). Tačan odgovor se ne šalje, a predaja zadataka ne postoji.
- `sectionIds` su samo ID-jevi sekcija, bez sadržaja.
- Lekcija: `403 NO_COURSE_ACCESS` · `403 LESSON_LOCKED` · `404 LESSON_NOT_FOUND` · `503 ACCESS_CHECK_UNAVAILABLE` (pokušati ponovo).

### Napredak ✅

| Ruta | Odgovor |
|---|---|
| `GET /progress/courses/{courseId}` | `courseId, completedSectionIds[], lessons[{ lessonId, totalSections, completedSections }], totalSections, completedSections, percentage, completedAt` |
| `POST /progress/sections/{sectionId}/complete` | `204`, i kad je već označena |
| `DELETE /progress/sections/{sectionId}/complete` | `204`, i kad nije označena |

- Adresa je ista kao za Courses. Zamenjuje `local-progress.ts`: `useLessonProgress` ostaje, menja se samo odakle čita i gde piše.
- Procenat računa server. 100 je samo kad je sve označeno. Napredak se vodi po upisu, pa ponovni upis kreće od nule.
- Greške kao kod lekcije, i `404 SECTION_NOT_FOUND`. Osoblje dobija prazan napredak, a označavanje vraća `403 NO_COURSE_ACCESS`.
- **Završetak kursa je automatski:** sve je označeno i prošla je poslednja nedelja kursa (`durationWeeks`). Tada je `completedAt`
  popunjen, a upis posle nekoliko sekundi prelazi u `Completed`. Skidanje oznake to ne vraća. Ako je sve označeno ranije, prikazati
  100% bez poruke o završetku.

### Groups: upisi ✅

| Ruta | Ko | Odgovor |
|---|---|---|
| `GET /enrollments/mine` | prijavljen | Svi moji upisi, i otkazani |
| `GET /enrollments/access?courseId=` | prijavljen | `hasAccess, enrollmentId, unlockedLessons, accessUntil, status, courseWeek` |
| `GET /enrollments/{id}` | vlasnik, osoblje | Detalj upisa, sa `professorId` |
| `POST /enrollments/group` | prijavljen | `{ groupId, paymentPlan? }` → `201 { enrollmentId, groupId }` |
| `POST /enrollments/individual` | prijavljen | `201 { enrollmentId, groupId }` |
| `POST /enrollments/invite-partner` | prijavljen | `201 { enrollmentId, invitationId }` |
| `PUT /enrollments/{id}/payment-plan` | vlasnik, osoblje | `{ paymentPlan }` → `204` |
| `POST /enrollments/{id}/cancel` | vlasnik, osoblje | `204` |
| `POST /enrollments/{id}/freeze`, `/unfreeze` | osoblje | `204` |
| `GET /enrollments/frozen` | osoblje | `enrollmentId, userId, fullName, courseId, groupId, groupStatus, frozenAt, daysFrozen, expired`, najduži prvi |
| `GET /invitations/mine` | prijavljen | Otvoreni pozivi za moj mejl: `token, courseId, courseName, inviterName, expiresAt` |
| `GET /invitations/{token}` | javno | Vidi [Par](#par) |
| `POST /invitations/{token}/accept`, `/decline` | pozvani | `accept` → `200 { enrollmentId, groupId }` |

- `mine`: `id, courseId, courseName, type, status, paymentPlan, groupId, createdAt, activatedAt, cancelledAt, completedAt`.
  `courseName` je `null` kad Courses ne odgovara.
- `type`: `Individual` · `Pair` · `Group`. Status upisa: `Searching` · `Ready` · `Active` · `Frozen` · `Completed` · `Cancelled`.
- Pristup uvek pitati kroz `/access`, ne izvoditi iz statusa. Posle završetka važi još 30 dana i tada je `accessUntil` popunjen:
  „Sadržaj kursa možete da vidite do ...“.
- Zamrznut učenik (`status: "Frozen"`) vidi lekcije koje su mu već otvorene, a nove se ne otvaraju. Ako se grupa u međuvremenu završi,
  posle odmrzavanja nastavlja sam, istim tempom. `expired` znači da je prošlo 30 dana: odlučuje osoblje, sistem ništa ne radi sam.
- Jedan učenik može imati samo jedan neotkazan upis po kursu, inače `400`.

### Groups: grupe ✅

| Ruta | Ko | Napomena |
|---|---|---|
| `GET /groups/available?courseId=` | prijavljen | Otvorene grupe |
| `GET /groups?courseId=&status=&type=&professorId=` | osoblje | Svi filteri opcioni |
| `GET /groups/{id}` | osoblje | + `startedAt, plannedStartAt, confirmedAt, members[]` |
| `POST /groups` | osoblje | `{ courseId, slots, formationWindowDays? }` → `201 { groupId }` |
| `POST /groups/{id}/members` | osoblje | `{ userId, paymentPlan? }` → `201` |
| `POST /groups/{id}/members/{enrollmentId}/move` | osoblje | `{ targetGroupId }` → `204`, vidi [Premeštanje](#premeštanje-u-drugu-grupu) |
| `POST /groups/{id}/assign-professor-slot` | osoblje | `{ slotIndex, dayOfWeek, time, professorId }` → `204` |
| `PUT /groups/{id}/planned-start` | osoblje | `{ plannedStartAt }` → `204`; budućnost, najviše godinu dana |
| `POST /groups/{id}/start` | osoblje | `{ force?, unlockStartsAt? }` → `204`; `force` = i ispod 3 člana |
| `POST /groups/{id}/dissolve` | osoblje | `204`. Samo prazna otvorena grupa koja nije počela, inače `400 CANNOT_DISSOLVE`. Oslobađa termine |
| `POST /groups/{id}/complete` | osoblje | `204`; teško se vraća, tražiti potvrdu |
| `GET /audit?entityId=&actorUserId=&take=` | osoblje | Ko je šta uradio; najviše 200 |

- Grupa: `id, courseId, type, status, minSize, maxSize, formationWindowEndsAt, slots[]` (u listi i `memberCount`).
  Status: `Forming` · `Ready` · `Active` · `Completed` · `Dissolved`.
- `members[]`: `enrollmentId, userId, fullName, status, email, phone`. Kontakt je `null` kad Auth ne odgovara.
- Nova grupa ima **tačno 3 termina**, različitih po danu i vremenu. `dayOfWeek` je `Monday` … `Sunday`, `slotIndex` 0–2.
  Profesor otvara grupu samo sa sobom u terminima, admin sa bilo kim.
- Datume slati sa zonom (`...Z`). Bez zone se `plannedStartAt` čita kao UTC.
- `requestedProfessorId` (lista i detalj): profesor kog je učenik izabrao za individualne časove, inače `null`. Filter `professorId`
  nalazi i te prijave dok nemaju termin: `?type=Individual&status=Ready&professorId=` su „moji zahtevi“.

### Payments ✅

| Ruta | Ko | Napomena |
|---|---|---|
| `GET /payments/my` | prijavljen | Sve moje uplate |
| `GET /payments/plans/mine` | prijavljen | Planovi sa `payments[]` |
| `GET /payments/{id}` | vlasnik, osoblje | Jedna uplata |
| `GET /payments/{id}/slip` | vlasnik, osoblje | PDF. `400 NO_PAYMENT_SLIP`, `503 PAYMENT_SLIPS_UNAVAILABLE` |
| `POST /payments` | prijavljen | Samo e-knjiga |
| `PUT /payments/plans/{id}/kind` | vlasnik, osoblje | `{ kind }` → `204`. `409 PLAN_HAS_PAYMENTS` |
| `POST /payments/{id}/cancel` | osoblje; učenik svoju e-knjigu | `204` |
| `POST /payments/{id}/confirm` | osoblje | `204`. `400 CANNOT_CONFIRM` ako je već potvrđena |
| `POST /payments/{id}/reissue` | osoblje | `{ dueAt? }` → `201` nova uplata. `400 CANNOT_REISSUE` |
| `GET /payments/pending` · `/course/{courseId}` | osoblje | Lista na čekanju · uplate kursa |
| `GET /payments/plans?status=&courseId=&groupId=&needsReview=&overdue=` | osoblje | Planovi za panel |
| `POST /payments/plans/{id}/resolve-review` | osoblje | `{ resolution }` → `204` |
| `GET /payments/overdue?courseId=&groupId=` | osoblje | Ko kasni, najduže kašnjenje prvo |
| `GET /payments/audit?entityId=&actorUserId=&take=` | osoblje | Ko je šta uradio; `entityId` = uplata ili plan; najviše 200 |

- Uplata: `id, userId, courseId, productType, amount, currency, referenceNumber, status, planId, enrollmentId, installmentNumber,
  dueAt, isOverdue, createdAt, confirmedAt`. Status: `Pending` · `Completed` · `Cancelled`.
- Plan: `kind`, `status` (`AwaitingPrice` · `Issued` · `Cancelled`), `listPrice, discount, total, paid, hasOverdue, needsReview,
  reviewReason, reviewResolution, payments[]`.
- PDF traži token u zaglavlju, pa običan link ne radi: `fetch` → `blob()` → `URL.createObjectURL`. `apiRequest` čita telo kao tekst,
  pa za PDF treba poseban poziv.
- Rokovi: cela suma ili prva rata 3 dana pre prvog časa, druga rata 30 dana posle. `isOverdue` je samo oznaka, niko se ne izbacuje.
- **Ponovno izdavanje:** ista rata i iznos, nov poziv na broj, stara uplatnica više ne važi. Bez `dueAt` ostaje stari rok, ali najmanje
  3 dana od danas. Može samo za poslednju uplatnicu te rate; ne može za plaćenu ratu, otkazan plan ni e-knjigu.
- Kašnjenje: `paymentId, planId, userId, courseId, groupId, fullName, email, phone, installmentNumber, amount, currency,
  referenceNumber, dueAt, daysOverdue, reminderSentAt`. Kontakt je `null` kad Auth ne odgovara.
- Audit `action`: `ConfirmPayment` · `CancelPayment` · `ReissuePayment` · `ChangePlanKind` · `ResolveReview` · `CreatePromotion` · `EndPromotion`.
- `needsReview`: nešto je plaćeno, a upis je otkazan ili grupa rasformirana, ili je plaćena uplatnica koja više ne važi.
  Osoblje odlučuje i upisuje odluku.
- **Plaćena stara uplatnica:** osoblje je normalno potvrđuje (`confirm`). Nove uplatnice koje bi naplatile isto tada se same
  poništavaju, a ako je plaćen samo deo, pojavljuje se uplatnica za ostatak. Posle potvrde ponovo učitati plan.
- **Rok i promena datuma časa:** rok koji je osoblje izabralo (`dueAt`) se ne menja, a rok već poslate uplatnice može samo da se produži.

---

## 6. Greške

**`429 TOO_MANY_REQUESTS`** ✅ (Auth, oblik `{ error, message }`): više od 20 pokušaja u minuti sa iste adrese na prijavi, registraciji,
potvrdi mejla, ponovnom slanju i zaboravljenoj ili novoj lozinki. Zaglavlje `Retry-After` kaže koliko sekundi treba sačekati. Ne ponavljati automatski.

Dva oblika. `getErrorCode` u `http.ts` već čita oba:

```jsonc
{ "error": "INVALID_CREDENTIALS", "message": "Wrong username or password" }            // Auth
{ "status": 400, "title": "Bad Request", "detail": "...", "code": "CANNOT_SCHEDULE" }  // Courses, Groups, Payments
```

- **Prvo gledati HTTP status.** `401` i `403` iz Auth-a i Groups-a mogu stići **bez tela**, pa nema ni koda.
- Validacija je `400` sa `errors: { "Phone": ["..."] }`. Courses, Groups i Payments dodaju `code: VALIDATION_FAILED`, a Auth nema kod.
- `409` = neko je u međuvremenu promenio podatke: osvežiti i ponuditi ponovo. U Groups-u tada `code` može biti kod akcije
  (npr. `INVALID_ENROLLMENT`), zato gledati status.

| Kod | Predlog teksta |
|---|---|
| `INVALID_CREDENTIALS` | Pogrešno korisničko ime ili lozinka. |
| `EMAIL_NOT_CONFIRMED` | Potvrdi mejl adresu da bi se prijavio/la. |
| `USERNAME_EXISTS` / `EMAIL_EXISTS` | Korisničko ime je zauzeto. / Nalog sa ovim mejlom već postoji. |
| `INVALID_TOKEN` | Link je istekao ili je već iskorišćen. |
| `INVALID_REFRESH_TOKEN` | Prijava je istekla, prijavi se ponovo. |
| `USER_NOT_FOUND` · `INVALID_ROLE` · `CANNOT_CHANGE_OWN_ROLE` | Korisnik ne postoji. · Uloga nije ispravna. · Ne možeš da promeniš svoju ulogu. |
| `COURSE_NOT_FOUND` · `LESSON_NOT_FOUND` | Kurs ne postoji. · Lekcija ne postoji ili nije objavljena. |
| `NO_COURSE_ACCESS` · `LESSON_LOCKED` | Nemaš aktivan upis na ovaj kurs. · Lekcija još nije otključana. |
| `ACCESS_CHECK_UNAVAILABLE` · `PRICING_UNAVAILABLE` | Servis trenutno nije dostupan, pokušaj ponovo. |
| `USER_CHECK_UNAVAILABLE` · `INVALID_SEARCH` | Servis trenutno nije dostupan, pokušaj ponovo. · Unesi bar 3 znaka. |
| `INVALID_ENROLLMENT` | Upis nije moguć: grupa je puna ili zatvorena, ili već imaš upis na ovaj kurs. |
| `INVALID_INVITATION` · `INVITATION_NOT_FOUND` | Poziv nije moguće poslati. · Poziv ne postoji ili nije za tvoj nalog. |
| `CANNOT_ACCEPT_INVITATION` / `CANNOT_DECLINE_INVITATION` | Na ovaj poziv više ne može da se odgovori. |
| `CANNOT_CHANGE_PAYMENT_PLAN` | Grupa je potvrđena; način plaćanja menjaš u „Moje uplate“. |
| `CANNOT_CREATE_GROUP` · `CANNOT_ADD_MEMBER` · `CANNOT_MOVE_MEMBER` · `CANNOT_ASSIGN` | Grupa nije napravljena, proveri termine. · Polaznik ne može da se doda. · Polaznik ne može da se premesti u ovu grupu. · Termin ne može da se dodeli. |
| `CANNOT_SCHEDULE` · `CANNOT_START` · `CANNOT_COMPLETE` · `CANNOT_DISSOLVE` | Datum nije ispravan ili je grupa već počela. · Grupa ne može da se pokrene. · Grupa ne može da se zatvori. · Zatvara se samo prazna grupa koja nije počela. |
| `CANNOT_CANCEL` · `CANNOT_FREEZE` · `CANNOT_UNFREEZE` | Ovo ne može da se otkaže. · Upis ne može da se zamrzne. · Upis ne može da se nastavi. |
| `ENROLLMENT_NOT_FOUND` · `GROUP_NOT_FOUND` · `PAYMENT_NOT_FOUND` · `PLAN_NOT_FOUND` | Traženi podatak ne postoji. |
| `ALREADY_OWNED` | Već imaš ovu e-knjigu ili kurs. |
| `INVALID_PAYMENT` · `COURSE_PAYMENT_IS_AUTOMATIC` | E-knjiga nije u prodaji. · Uplatnica za kurs stiže sama. |
| `NO_EBOOK_ACCESS` · `EBOOK_NOT_FOUND` · `EBOOK_UNAVAILABLE` | E-knjiga nije plaćena. · E-knjiga još nije postavljena. · E-knjiga trenutno nije dostupna, pokušaj ponovo. |
| `INVALID_PROMOTION` · `CANNOT_END_PROMOTION` · `PROMOTION_NOT_FOUND` | Proveri naziv, procenat i datume. · Akcija je već završena. · Akcija ne postoji. |
| `NO_PAYMENT_SLIP` · `PAYMENT_SLIPS_UNAVAILABLE` | Uplata je već plaćena ili poništena. · Uplatnice trenutno nisu dostupne. |
| `PLAN_HAS_PAYMENTS` · `CANNOT_CHANGE_PLAN` | Deo je već plaćen, javi se školi. · Način plaćanja više ne može da se menja. |
| `CANNOT_CONFIRM` · `CANNOT_RESOLVE_REVIEW` · `CANNOT_REISSUE` | Uplata je već potvrđena. · Odluka ne može da se sačuva. · Ova rata ne može ponovo da se izda. |

Opšti: `UNAUTHORIZED`, `FORBIDDEN`, `NOT_FOUND`, `CONFLICT`, `VALIDATION_FAILED`, `BUSINESS_RULE_VIOLATION`, `INVALID_COURSE_ID`,
`INTERNAL_ERROR`.

---

## 7. Testiranje sa fronta

### Nalozi

Gotovih naloga nema. Registrovati bar 5 korisnika (3 polaznika, profesor, admin), potvrditi mejl u Mailpit-u, pa prvom adminu
dodeliti ulogu u lokalnoj bazi:

```bash
docker exec authdb psql -U postgres authdb -c "update users set role='admin' where username='moj_admin'"
```

Zatim se **ponovo prijaviti**. Ostale uloge admin menja na `/admin/users`.

### Scenariji

API deo svih scenarija prošao je 2026-12-29 na čistom okruženju. Ekrane na frontu treba proveriti.

- [ ] **Registracija:** forma → mejl u Mailpit-u → link prijavljuje. Isti link drugi put → `INVALID_TOKEN`. Prijava pre potvrde → `EMAIL_NOT_CONFIRMED`.
- [ ] **Osvežavanje:** staviti `Jwt__AccessTokenMinutes=1` za `auth.api` u compose-u (ne komitovati), otvoriti dva taba i čekati 2 min.
  Oba ostaju prijavljena, a u Network-u je jedan `/auth/refresh`.
- [ ] **Nova lozinka:** prijava u dva pregledača → reset → oba traže prijavu najkasnije kad im istekne access token.
- [ ] **Grupa do uplatnice:** profesor pravi grupu → 3 polaznika uđu (jedan na rate) → datum → svako ima plan, a polaznik na rate dve
  uplate → PDF se otvara → osoblje potvrdi → uplata je `Completed`.
- [ ] **Lekcije:** pre starta `NO_COURSE_ACCESS`; posle starta otvorene su 1–3, a 4. je `LESSON_LOCKED`; osoblje vidi sve.
- [ ] **Zamrzavanje:** `freeze` → otvorene lekcije ostaju, nove se ne otvaraju; `unfreeze` → nastavlja se.
- [ ] **Napredak:** označiti sekciju → odjava → prijava na drugom uređaju → oznaka je tu.
- [ ] **Par:** poziv na mejl **bez naloga** → link iz mejla → registracija tim mejlom → poziv je i u `/invitations/mine` → drugi nalog
  dobija `404` → pozvani prihvata.
- [ ] **Individualno:** profesor iz liste → prijava se vidi kod njega kroz filter `professorId` → dodela termina.
- [ ] **Premeštanje:** 4 + 3 → premestiti jednog → učenik ima isti upis i istu uplatnicu, sa rokom po novoj grupi, i mejl o novim terminima.
- [ ] **Mejl o uplati:** datum grupe → uplatnica sa PDF-om u Mailpit-u → promena načina plaćanja → stiže „Nova uplatnica“.
- [ ] **Ponovno izdavanje:** osoblje poništi ratu → `reissue` → učenik vidi novu uplatu i dobija mejl.
- [ ] **E-knjiga:** dva klika vraćaju istu uplatu; polaznik koji ima kurs dobija `ALREADY_OWNED`. Pre potvrde uplate preuzimanje vraća `403`, posle potvrde PDF.
- [ ] **Akcija:** uneti 20% → `quote` i nova uplatnica pokazuju popust; prekinuti → nova cena je puna, stara uplatnica ista.
- [ ] **Prava:** polaznik na `/admin` i `/professor`, tuđa uplatnica → `404`, potvrda uplate kao polaznik → `403`.
- [ ] **Pad servisa:** `docker compose stop payments.api` → jasna poruka i „pokušaj ponovo“, bez odjave.

Za demo postoji i `docs/DEMO-CHECKLIST.md` na grani fronta.

---

## 8. Šta se sprema na backendu

### Produkcija: jedan domen ✅

- API je na `https://domen/api/...`, pa su sve četiri `NEXT_PUBLIC_*_URL` adrese servisa `https://domen/api`. Nema CORS-a.
- Directus je na `https://cms.domen` (`NEXT_PUBLIC_DIRECTUS_URL`).
- Rute fronta pod `/api` (npr. `/api/contact`) rade i dalje. Ne praviti ih pod `/api/auth`, `/api/courses`, `/api/groups`,
  `/api/enrollments`, `/api/invitations`, `/api/audit`, `/api/progress`, `/api/pricing` i `/api/payments`: te idu servisima.
- Ne koristiti `/internal`, `/swagger` ni `/health`: spolja ne postoje. Više u [DEPLOYMENT.md](DEPLOYMENT.md).

Ništa iz tabele ispod još ne postoji i **nema rokova**. Oblik ruta može da se promeni, pa ne graditi na njima bez dogovora.

### Planirano 🔜

| Šta | Uticaj na front | Šta može unapred |
|---|---|---|
| Cene u drugim valutama (3d) | Samo informativno, plaća se u RSD | Cene formatirati na jednom mestu |
| Paginacija lista za osoblje | Promeniće se oblik odgovora (grupe, uplate, korisnici) | Pozive držati samo u `src/lib/api` |
| Zatvaranje Directus-a za javnost | Sekcije, zadaci i snimci samo kroz Courses | Iz Directus-a čitati samo slike i početnu |

### Čeka odluku ❓

- Šta raditi kad učenik dugo ne plaća. Za sada uplata ne utiče na pristup lekcijama (odlučeno 2027-01-01).
- Povraćaj novca: tekst u uslovima korišćenja čeka vlasnika.
