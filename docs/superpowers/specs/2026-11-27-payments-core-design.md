# Payments 3a: uplatnice iz grupe, rate, rokovi, potvrda

Deo 3a od Payments prerade (3b uplatnica/Obrazac 1/IPS QR/model 97 i mejlovi, 3c akcije, 3d kurs valuta).

## Zašto
Tok je „prvo raspoređivanje, pa uplata“: kad je grupa potvrđena (članovi + datum prvog časa), svaki član dobija
uplatnicu(e) sa iznosom sa servera. Sadašnji Payments to ne zna: iznos šalje klijent, nema veze sa upisom, nema
rata ni rokova, a `cancel`/`GET /{id}` nemaju proveru vlasništva.

## Već dogovoreno (korisnik)
- Cena po osobi iz Courses-a po tipu upisa (individualno/par/grupa), e-knjiga posebno; iznos se zaključava pri izdavanju.
- Učenik bira odjednom ili na rate pri upisu (Groups `paymentPlan`); posle potvrde menja u Payments-u dok ništa nije plaćeno.
- Potvrdu uplate rade profesor i admin. Neplaćeni se ne izbacuju; zakasnelo = oznaka za osoblje.
- Rokovi od datuma prvog časa; pomeranje datuma pomera rokove neplaćenih rata.
- Popusti i paketi u Payments-u (3c); kolone za popust postoje od 3a (popust 0).

## Ne-ciljevi (3a)
- PDF/IPS QR/poziv na broj po modelu 97 i mejlovi (3b). Akcije (3c). Kurs valuta (3d). Povraćaj novca kao tok.

## Model
- **`group_schedules`** (`group_id`, `course_id`, `first_lesson_at`, `as_of`; tip upisa je na planu): poslednji poznat datum prvog
  časa po grupi. Svaki događaj sa datumom (`GroupConfirmed`, `MemberJoinedConfirmedGroup`, `FirstLessonRescheduled`)
  ga ažurira **samo ako je noviji** (`OccurredAt` > `as_of`) — redosled poruka ne može da vrati stari datum.
- **`payment_plans`** — jedan po (upis, grupa), unique (`enrollment_id`, `group_id`): korisnik, kurs, tip upisa, izbor
  (`Full`/`Installments`), status (`AwaitingPrice`, `Issued`, `Cancelled`), `needs_review` + razlog, valuta, `list_price`,
  `discount`, `total`, vremena. Ključ nije samo upis: posle rasformiranog para isti upis može u novi par.
- **`payments`** (postojeća tabela, nove kolone, sve nullable zbog postojećih redova): `plan_id`, `enrollment_id`,
  `installment_number`, `due_at`, `list_price`, `discount`. Status `Pending`/`Completed`/`Cancelled` (`Expired` ostaje
  za stare redove). **Zakasnelo se računa pri čitanju** (`Pending` i `due_at` < sada) — bez pozadinskog posla.

## Tok
1. **Potrošač poruka** (red `payments`, ista biblioteka kao Groups/Notifications) samo upisuje činjenice, bez
   mrežnih poziva: ažurira `group_schedules`, pravi plan u statusu `AwaitingPrice` (duplikat poruke → ništa).
2. **Izdavač** (pozadinski servis, odmah po poruci i periodično): za planove `AwaitingPrice` pita Courses
   `GET /courses/{id}/pricing`. Cena postoji → izračuna iznos i rate, upiše uplate, plan `Issued`. Cena nije uneta ili
   Courses ne radi → plan ostaje `AwaitingPrice` i pokušava se ponovo (vidljivo osoblju). Tako ni prazne cene ni pad
   Courses-a ne šalju poruke u `.dead` red.
3. **`FirstLessonRescheduled`** → novi datum u `group_schedules`, ponovo izračunati rokovi **neplaćenih** uplata.
4. **`EnrollmentCancelled`** → plan `Cancelled`, neplaćene uplate `Cancelled`; ako postoji plaćena → `needs_review`
   („povraćaj odlučuje osoblje“).
5. **`GroupDissolved`** → isto za članove te grupe (vidi otvoreno pitanje).
6. **`GroupStarted`** — ništa (grupa je već potvrđena, i kad je pokrenuta bez datuma).

## Iznosi i rokovi (podešavanja `Payments:Schedule`, ne konstante)
- Iznos: cena po tipu upisa iz Courses-a, zaokružen na ceo dinar. Popust 0 (3c).
- Rate: 2 rate, prva 50 % (zaokruženo naviše na ceo dinar), druga ostatak.
- Rok za celu sumu i prvu ratu: `prvi čas − 3 dana`; druga rata: `prvi čas + 30 dana`.
- **Minimalan rok:** `rok = max(izračunat rok, izdato + 3 dana)` — kasni članovi i grupe potvrđene na startu inače
  bi dobili rok koji je već prošao.

## API
- `GET /payments/my` — uplate korisnika sa `dueAt`, `isOverdue`, `installmentNumber`, plan.
- `PUT /payments/plans/{planId}/kind` `{ "kind": "Full" | "Installments" }` — vlasnik ili osoblje, samo ako nijedna
  uplata u planu nije plaćena; neplaćene se poništavaju i izdaju nove. `409 PLAN_HAS_PAYMENTS` inače.
- `GET /payments/plans?status=&courseId=&needsReview=&overdue=` — osoblje (admin panel).
- `POST /payments/{id}/confirm` — **osoblje** (bilo samo admin).
- `POST /payments/{id}/cancel` — osoblje; učenik samo svoju neplaćenu uplatu za e-knjigu.
- `GET /payments/{id}` — vlasnik ili osoblje (tuđa = 404).
- `POST /payments` — **samo e-knjiga**: cena sa servera (Courses `ebook`), bez `amount`/`currency` u zahtevu;
  ako već postoji neplaćena uplata za istu e-knjigu → vraća nju; ako korisnik ima plan za kurs → `409 ALREADY_HAS_COURSE`.
- Greške: ProblemDetails sa `code` (kao Groups/Courses).

## Infrastruktura
- Potrošač iz `BuildingBlocks/Messaging`; outbox tek u 3b (kad Payments počne da objavljuje za mejlove).
- `/health` (baza, RabbitMQ), compose `payments.api` na **5005**, CI `payments.yml`, Dockerfile proveren.
- EF migracija (nove tabele + nove nullable kolone, postojeći redovi netaknuti).

## Testovi
- Domen: rate i zaokruživanje, rokovi i minimalan rok, pomeranje datuma (samo neplaćene), noviji datum pobeđuje,
  otkazivanje sa/bez plaćene uplate, promena izbora.
- Integracija (pravi Postgres + RabbitMQ, lažni Courses): ceo tok od `GroupConfirmed`, duplikat poruke, cena nije
  uneta pa uneta, Courses pao, poruke van redosleda, kasni član, otkazivanje, rasformiranje, sva prava pristupa.

## Poznato ograničenje
- Uzak trenutak: ako pomeranje datuma stigne baš dok izdavač izdaje plan koji je čekao cenu (između čitanja
  datuma i snimanja), taj plan dobije rokove po starom datumu. Retko; ispravlja se sledećim pomeranjem ili ručno.
- Poruke se obrađuju redom (ponavljanje je odmah, u istom procesu). Poruka koja posle 3 pokušaja ode u `.dead`
  red može da poremeti redosled (npr. otkazivanje pre potvrde) — vidljivo u logu i u `.dead` redu.

## Odluka korisnika (2026-11-27)
- Plaćeno za grupu/par koji je rasformiran ili upis koji je otkazan: **odluku (povraćaj ili prenos) donose profesori**.
  Sistem ništa ne prenosi automatski: stara uplata ostaje, plan dobija `needs_review` sa razlogom, novi plan se
  izdaje normalno. Osoblje vidi takve planove (`GET /payments/plans?needsReview=true`) i označava ih rešenim
  (`POST /payments/plans/{id}/resolve-review` sa napomenom).
