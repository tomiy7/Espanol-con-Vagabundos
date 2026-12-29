# Frontend ↔ backend: kako stvarno radi upis, plaćanje i pristup

> Za front. Zamenjuje delove `docs/API-CONTRACT.md` (grana `feature/frontend`) koji pretpostavljaju
> „kupi kurs → uplata → upis u Courses“. Poslovna odluka: **prvo raspoređivanje u grupu, pa uplata.**
> Kad se nešto promeni na backendu, menja se ovaj fajl.

---

## 1. Šta se menja u odnosu na `API-CONTRACT.md`

| U `API-CONTRACT.md` | Kako jeste |
|---|---|
| „Kupi kurs“ → `POST /payments` sa `courseId` | Kurs se **ne kupuje** dugmetom. Učenik se prijavljuje (Google forma ili upis preko Groups-a), profesor ga raspoređuje, a **uplatnica stiže sama** kad grupa dobije datum prvog časa. `POST /payments` ostaje samo za **e-knjigu**. |
| Jedna cena kursa (`price`) | Tri cene po osobi: individualno, par, grupa (+ e-knjiga). 🔜2 |
| Enrollment tabela u Courses, `GET /courses/my`, `GET /courses/{id}/access` | Upise vodi **Groups**: `GET /enrollments/mine`, `GET /enrollments/access?courseId=`. Courses **ne pravi** svoje upise. |
| Admin potvrdi uplatu → nastaje upis | Upis postoji pre uplate. Potvrda uplate samo menja status uplate. Neplaćeni se **ne izbacuju** automatski. |
| Lekcija: `403 NOT_ENROLLED` ako nije kupio | Lekcija se otvara po rasporedu grupe (3 lekcije nedeljno od starta). 🔜2 |
| Greške `{ "error", "message" }` sa porukom na srpskom | **ProblemDetails sa `code`** (vidi §7). Front mapira `code` na svoju srpsku poruku. |
| Payments na portu 5004 | 5004 je zauzeo Notifications. Payments je na **5005** ✅ |
| Admin potvrđuje uplate, admin unosi akcije | **Profesor i admin** (osoblje) potvrđuju uplate ✅; akcije 🔜3c |
| `POST /payments/{id}/confirm` i `/cancel` vraćaju `200 { message }`, greške `{ error, message }` | Vraćaju **`204`** bez tela; greške su ProblemDetails sa `code` (kao Groups). `POST /payments` više ne prima `amount`/`currency` ✅ |

---

## 2. Tok za kurs (korak po korak)

1. **Prijava za kurs.** Jedno od:
   - osoblje dodaje učenika u grupu: `POST /groups/{groupId}/members` `{ "userId": "..." }` ✅
   - učenik sam ulazi u otvorenu grupu: `GET /groups/available?courseId=` pa `POST /enrollments/group` `{ "groupId": "..." }` ✅
   - individualni časovi: `POST /enrollments/individual` `{ "courseId", "professorId" }` ✅
   - par: `POST /enrollments/invite-partner` `{ "courseId", "inviteeUserId" }`; pozvani dobija mejl sa linkom
     `/invitations/{token}` → `GET /invitations/{token}` (bez prijave), `POST /invitations/{token}/accept|decline` ✅
     **Accept/decline traže prijavu kao pozvani korisnik** (2026-12-26): bez tokena `401` → front šalje na prijavu
     pa vraća na isti link; prijavljen neko drugi → `404 INVITATION_NOT_FOUND`.

   **Način plaćanja** se bira pri upisu ✅: svaki od ovih zahteva (i `accept`) prima opciono
   `"paymentPlan": "Full" | "Installments"` (odjednom / na rate; bez vrednosti = `Full`). Profesor koji dodaje
   učenika po Google formi upisuje odgovor iz forme.
   - **Promena pre potvrde grupe:** `PUT /enrollments/{enrollmentId}/payment-plan` `{ "paymentPlan": "Installments" }`
     (svoj upis ili osoblje) → `204`. Posle potvrde grupe: `400` `CANNOT_CHANGE_PAYMENT_PLAN` — tada se menja
     u Payments-u: `PUT /payments/plans/{planId}/kind` (dok ništa nije plaćeno) ✅.
2. **Profesor postavlja datum prvog časa:** `PUT /groups/{groupId}/planned-start` `{ "plannedStartAt": "2026-12-08T17:00:00Z" }` ✅
   (preporuka: slati sa zonom ili u UTC). `GET /groups/{id}` vraća `plannedStartAt` i `confirmedAt`.
   **Kontakt članova** (2026-12-26): `GET /groups/{id}` (osoblje) u `members[]` vraća `fullName`, `email` i `phone`
   (`null` kad Auth nije dostupan ili telefon nije unet). `GET /auth/admin/users/{id}` je sada **samo za admina** —
   profesorska stranica grupe treba da čita kontakt iz `members[]`, ne iz Auth-a (inače `403`).
3. **Grupa je potvrđena** (ima dovoljno članova i datum) → Payments izdaje uplatnicu svakom članu,
   ✅ (mejl sa uplatnicom 🔜3b). Grupa koja se pokrene bez planiranog datuma potvrđuje se pri startu
   (datum starta = prvi čas), pa i njeni članovi dobijaju uplatnice ✅.
4. **Učenik plaća** (uplatnica / IPS QR). Vidi svoje uplate i planove: `GET /payments/my`, `GET /payments/plans/mine` ✅;
   PDF uplatnice: `GET /payments/{id}/slip` ✅.
5. **Osoblje potvrđuje uplatu:** `POST /payments/{id}/confirm` (profesor ili admin) ✅.
6. **Profesor pokreće grupu:** `POST /groups/{groupId}/start` ✅ → lekcije se otvaraju 3 nedeljno.

Učenik koji kasnije uđe u već potvrđenu grupu dobija svoju uplatnicu. Ako profesor pomeri datum potvrđene
grupe, učenici dobijaju mejl, a rokovi neplaćenih rata se pomeraju ✅.

## 3. Tok za e-knjigu

`POST /payments` `{ "courseId", "productType": "Ebook", "payerName" }` — **bez `amount`/`currency`**, cenu čita server ✅.
- `201` nova uplatnica · `200` već postoji neplaćena za istu e-knjigu (vraća se ona, sa QR-om i PDF-om)
- `409 ALREADY_OWNED` (već ima kurs ili je e-knjiga plaćena) · `400 COURSE_PAYMENT_IS_AUTOMATIC` (`productType: "Course"`)
  · `400 INVALID_PAYMENT` (e-knjiga se ne prodaje) · `404 COURSE_NOT_FOUND`
Kurs uključuje e-knjigu, pa ko ima kurs ne kupuje je posebno.

---

## 4. Pristup kursu i „Moji kursevi“

### ✅ `GET /enrollments/mine` [prijavljen]
Zamenjuje `GET /courses/my`.
```json
[
  {
    "id": "enrollment-guid",
    "courseId": "guid",
    "courseName": "Španski A1",
    "type": "Group",
    "status": "Active",
    "paymentPlan": "Full",
    "groupId": "guid",
    "createdAt": "2026-11-20T10:00:00Z",
    "activatedAt": "2026-12-08T17:00:00Z",
    "cancelledAt": null,
    "completedAt": null
  }
]
```
`type`: `Individual` · `Pair` · `Group`
`status`: `Searching` (čeka grupu) · `Ready` (grupa popunjena, čeka start) · `Active` · `Frozen` · `Completed` · `Cancelled`
`courseName` je `null` ako Courses ne odgovara — prikazati svoj tekst.

### ✅ `GET /enrollments/access?courseId={id}` [prijavljen]
Zamenjuje `GET /courses/{id}/access` („Kupi kurs“ / „Nastavi učenje“).
```json
{ "hasAccess": true, "enrollmentId": "guid", "unlockedLessons": 6, "accessUntil": null }
```
`hasAccess` je `true` samo za aktivan upis (grupa je počela). Za upis koji čeka grupu: `GET /enrollments/mine`.
Posle završetka kursa materijal ostaje dostupan još 30 dana (podešavanje `Enrollment:CompletedAccessDays`):
tada je `accessUntil` datum isteka — za poruku „Sadržaj kursa možete da vidite do ...“. Za aktivan upis je `null`.
Zamrznut upis: nema pristup (za dogovor).

---

## 5. Courses 🔜2

> **Pre puštanja nove verzije Courses-a:** u Directus-u, kolekcija `courses`, dodati tri polja tipa
> **Decimal**, **nisu obavezna**, tačno ovih naziva: `price_individual`, `price_pair`, `price_group`.
> Bez njih katalog i lekcije vraćaju 500. Provera: `curl localhost:5002/courses` → 200.
> Front sada čita kurseve **direktno iz Directus-a** (`/items/courses/{id}`) — tada javna uloga mora da sme
> da čita i nova polja cena.

### `GET /courses`, `GET /courses/{courseId}`, `GET /courses/{slug}` (javno)
Dobijaju cene (sve po osobi, `null` = još nije uneta). `price` ostaje privremeno, front treba da pređe na `prices`:
```json
"prices": { "individual": 15000, "pair": 11000, "group": 8000, "ebook": 1500 }
```
Javni detalj kursa **više ne vraća `ebookPdf`** (ID fajla e-knjige bio je javan).

### `GET /courses/{courseId}/pricing` (javno)
Cene po ID-u kursa (koristi ga Payments; radi i za kurs skinut iz ponude):
```json
{ "courseId": "guid", "currency": "RSD", "individual": 15000, "pair": 11000, "group": 8000, "ebook": 1500 }
```

### `GET /courses/lessons/{lessonId}` [prijavljen]
- osoblje: uvek; učenik: samo otključane lekcije kursa na koji je upisan.
- `403` `NO_COURSE_ACCESS` (nije upisan / grupa nije počela) · `403` `LESSON_LOCKED` (još nije otključana)
  · `404` `LESSON_NOT_FOUND` (ne postoji ili nije objavljena) · `503` `ACCESS_CHECK_UNAVAILABLE` (pokušati ponovo).
- Odgovor dobija `courseId`; sekcije sortirane po `order`; `content` kao JSON objekat. ❓ ako se ispostavi
  da Directus čuva nešto što nije validan JSON, ostaje string.

### Progres ❓
`/progress/...` iz `API-CONTRACT.md` je u planu za Courses (po upisu iz Groups-a), ali **posle** dela 2.
Do tada progres ostaje u pregledaču.

---

## 6. Plaćanja (3a ✅; uplatnica po Obrascu 1 i mejlovi 🔜3b, akcije 🔜3c)

Kad je grupa potvrđena, svaki član dobija **plan** (odjednom ili rate) i uplate. Ako cena kursa još nije uneta
u Directus-u, plan čeka (`status: "AwaitingPrice"`) i uplate nastaju čim se cena unese.

### `GET /payments/my` [prijavljen]
```json
[
  {
    "id": "guid", "userId": "guid", "courseId": "guid", "productType": "Course",
    "amount": 4000, "currency": "RSD", "referenceNumber": "261201100000123456", "status": "Pending",
    "planId": "guid", "enrollmentId": "guid", "installmentNumber": 1,
    "dueAt": "2026-12-17T17:00:00Z", "isOverdue": false,
    "createdAt": "2026-12-01T10:00:00Z", "confirmedAt": null
  }
]
```
`status`: `Pending` · `Completed` · `Cancelled`. `isOverdue` = neplaćeno posle roka (samo oznaka, niko se ne izbacuje).
Za e-knjigu su `planId`, `installmentNumber` i `dueAt` `null`.

### `GET /payments/plans/mine` [prijavljen]
Planovi učenika sa uplatama: `kind` (`Full`/`Installments`), `status` (`AwaitingPrice`/`Issued`/`Cancelled`),
`listPrice`, `discount`, `total`, `paid`, `hasOverdue`, `payments[]`.

### `PUT /payments/plans/{planId}/kind` `{ "kind": "Full" | "Installments" }` [vlasnik ili osoblje]
Promena posle potvrde grupe → `204`, neplaćene uplate se zamenjuju novim. Deo već plaćen → `409 PLAN_HAS_PAYMENTS`.
Previše promena (podešavanje `MaxPaymentsPerPlan`, 10 uplatnica po planu) → `400 CANNOT_CHANGE_PLAN`.
Posle potvrde grupe **izbor plaćanja važi iz Payments-a** (`kind` u planu); `paymentPlan` u Groups-u se tada više ne menja.

### `GET /payments/{id}/slip` [vlasnik ili osoblje] ✅
PDF uplatnice (`application/pdf`): Nalog za uplatu u rasporedu Obrasca 1 + NBS IPS QR kod za m-banking,
model **97** i poziv na broj sa kontrolnim brojem, rok za uplatu. Uplatilac = ime i prezime iz tokena.
- `400 NO_PAYMENT_SLIP` — uplata nije neplaćena (već plaćena ili poništena).
- `404 PAYMENT_NOT_FOUND` — ne postoji ili je tuđa.
- `503 PAYMENT_SLIPS_UNAVAILABLE` — račun primaoca nije podešen (`PAYMENT_RECEIVER_ACCOUNT`).

### Osoblje (profesor ili admin)
- `GET /payments/plans?status=&courseId=&groupId=&needsReview=true&overdue=true` — admin panel.
- `POST /payments/{id}/confirm` — potvrda po izvodu (poziv na broj). Može i za **poništenu** uplatu (novac stigao
  posle otkazivanja upisa ili promene načina plaćanja) — tada plan dobija `needsReview: true`.
  `400 CANNOT_CONFIRM` ako je već potvrđena.
- `POST /payments/{id}/cancel` — poništavanje neplaćene uplate (učenik može samo svoju neplaćenu e-knjigu).
- **Pregled:** kad je nešto plaćeno za otkazan upis ili rasformiranu grupu, plan dobija `needsReview: true`
  i `reviewReason`. Povraćaj ili prenos odlučuju profesori; odluka se beleži:
  `POST /payments/plans/{planId}/resolve-review` `{ "resolution": "Vraćeno 4000 RSD" }` → `204`.

### Rokovi (podešavanja, ne kod)
Cela suma i prva rata: 3 dana pre prvog časa; druga rata (50 %): 30 dana posle prvog časa; najmanje 3 dana
od izdavanja (kasni članovi). Pomeranje prvog časa pomera rokove neplaćenih uplata.

### Kasnije
- Mejl sa uplatnicom 🔜3b.
- `GET /pricing/quote?courseId=&type=` — cena sa akcijom; akcije unose profesor i admin 🔜3c.
- **Valuta:** plaća se u **RSD** (IPS QR i uplatnica rade samo u dinarima). Kasnije prikaz i u drugim
  valutama po srednjem kursu NBS, samo informativno 🔜3d.

---

## 7. Greške (Groups, Courses, Payments)

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "First lesson date must be in the future.",
  "code": "CANNOT_SCHEDULE",
  "traceId": "00-..."
}
```
- **Front gleda `code`** i prikazuje svoju poruku na srpskom. `detail` je na engleskom, za developere, i može da se menja.
- `401` = token istekao/nema ga (odjava) · `403` = nema prava · `404` = ne postoji · `409` = konflikt (npr. dva
  istovremena upisa na poslednje mesto, pokušati ponovo).
- Spisak kodova za Groups: `Services/Groups/GroupsService.API/Errors/ErrorCodes.cs`.

---

## 8. Uloge

| Akcija | Učenik | Profesor | Admin |
|---|---|---|---|
| Svoji upisi, pristup, lekcije | ✅ | ✅ | ✅ |
| Grupe: pravljenje, članovi, termini, datum, start, zamrzavanje | | ✅ | ✅ |
| Zatvaranje grupe, izmena već dodeljenog termina, audit log (`GET /audit`) | | ✅ | ✅ |
| Potvrda uplate, pregled planova ✅; akcije/popusti 🔜3c | | ✅ | ✅ |

Profesori imaju ista prava kao admin. Jedina razlika u Groups-u: profesor otvara grupu samo sa sobom kao
profesorom u terminima, admin može da upiše bilo kog profesora.

---

## 8b. Trajanje tokena i osvežavanje (2026-12-26) ⚠️ front mora da prati

- **Access token** sada važi `Jwt:AccessTokenMinutes` (compose: **30 min**, podrazumevano 15; ranije fiksno 7 dana).
  Vreme isteka je u `exp` claim-u tokena.
- **Refresh token** važi 60 dana i **jednokratan** je: `POST /auth/refresh` `{ "refreshToken" }` → `200`
  `{ accessToken, refreshToken }` (novi par; stari refresh token više ne važi). `401 INVALID_REFRESH_TOKEN` → odjava.
- Front: na `401` iz bilo kog servisa jednom pozvati `/auth/refresh` i ponoviti zahtev. Paralelni zahtevi
  moraju da čekaju **isti** refresh (jedan poziv odjednom), inače drugi poziv dobije `401` za već iskorišćen token.
  Bez ovoga korisnik biva odjavljen na svakih 30 min.
- **Ne čuvati i ne slati stari refresh token:** već iskorišćen refresh token poslat ponovo (posle 10 s) Auth tretira
  kao krađu i **odjavljuje korisnika sa svih uređaja**. Posle svakog `/refresh` odmah zameniti oba tokena.
  Važi i za više tabova: pre osvežavanja pročitati poslednji token iz zajedničkog skladišta, pod bravom (npr. Web Locks).
- Ako `/refresh` vrati `500`, stari token i dalje važi i može se ponoviti. Ako odgovor ne stigne (prekid mreže), ne zna
  se da li je token iskorišćen: ne slati ga ponovo kasnije, nego tražiti novu prijavu.
- `POST /auth/logout` briše samo refresh token prijavljenog korisnika (tuđi se ne dira, odgovor je isti `200`).
- Promena uloge i nova lozinka stižu u token pri sledećem osvežavanju (refresh čita korisnika iz baze).

## 8a. Nalog: potvrda mejla i nova lozinka ✅

Mejl se čuva malim slovima (2026-12-26): `register` vraća `email` u malim slovima, a prijava, `resend-confirmation` i
`forgot-password` rade bez obzira na velika/mala slova. Prijava korisničkim imenom takođe. Dupli mejl ili korisničko
ime i kad dve registracije stignu istovremeno: `409 EMAIL_EXISTS` / `USERNAME_EXISTS`. Neočekivana greška:
`500 { "error": "INTERNAL_ERROR" }`.

Mejlove šalje Notifications na osnovu događaja iz Auth-a (`EmailConfirmationRequested`, `PasswordResetRequested`,
Auth outbox → RabbitMQ). Lokalno se vide na http://localhost:8025. Linkovi u mejlu vode na front:
`{FRONTEND_BASE_URL}/verify-email?token=…` i `{FRONTEND_BASE_URL}/reset-password?token=…`.

| Ruta | Telo | Odgovor |
|---|---|---|
| `POST /auth/register` | kao do sada | **`201 { message, email, emailConfirmationRequired: true }`** — **bez tokena**, korisnik nije prijavljen. Stiže mejl za potvrdu (link važi 24 h). |
| `POST /auth/login` | kao do sada | Nepotvrđen mejl → **`403 { "error": "EMAIL_NOT_CONFIRMED" }`** (lozinka je bila tačna) → ponuditi „Pošalji ponovo”. |
| `POST /auth/confirm-email` | `{ "token" }` | `200` + isti odgovor kao login (`accessToken`, `refreshToken`) → korisnik je odmah prijavljen. `400 INVALID_TOKEN`: link ne važi, istekao ili je već iskorišćen. |
| `POST /auth/resend-confirmation` | `{ "email" }` | Uvek `200` (ne otkriva da li nalog postoji). Novi link poništava stari; najviše jedan mejl u minutu. |
| `POST /auth/forgot-password` | `{ "email" }` | Uvek `200`. Mejl sa linkom (važi 1 h, jednokratan). |
| `POST /auth/reset-password` | `{ "token", "password", "confirmPassword" }` | `200` → poslati na prijavu. Ista pravila za lozinku kao pri registraciji (`400` validacija). Odjavljuje sve uređaje i potvrđuje mejl. `400 INVALID_TOKEN`. |

Nalozi napravljeni pre ove promene vode se kao potvrđeni. `GET /auth/admin/users*` vraća i `emailConfirmed`.

---

## 9. Ostalo iz `API-CONTRACT.md`

- ✅ Groups → Auth putanja za imena (`/auth/admin/users/{id}`) je ispravljena; za imena u lokalnom radu treba
  `AUTH_SERVICE_ADMIN_TOKEN` u `.env` (privremeno, do bezbednosne runde).
- ❓ `GET /auth/me` bez `gender`, `PATCH /auth/admin/users/{id}/role` — Auth još nije pregledan u ovoj rundi.
- ✅ Profesor više ne čita `GET /auth/admin/users/{id}` (samo admin); kontakt učenika je u `GET /groups/{id}` → `members[]`.
- **Directus dozvole:** kad front pređe na `GET /courses/lessons/{id}`, javna uloga u Directus-u gubi čitanje
  `sections`, `tasks` i `lessons.recording_url` (kako i piše u `API-CONTRACT.md`), i **fajlova** (e-knjiga).
