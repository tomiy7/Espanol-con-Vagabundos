# Upis: izbor profesora, poziv partnera, premeštanje između grupa

Celina 1 od 5 (upis → uplate → progres → akcije i e-knjiga → produkcijski paket).

## Zašto
Upis individualno i u paru sada ne može da se završi sa sajta: učenik nema odakle da izabere profesora, a partnera poziva
samo po ID-u. Profesor ne može da nađe učenika kog dodaje, ni da premesti učenika bez otkazivanja upisa.

## Cilj
- **Individualno:** učenik bira profesora sa liste.
- **Par:** učenik upiše mejl partnera, a partner sam potvrđuje, i kad još nema nalog.
- **Grupa:** profesor potvrđuje celu grupu datumom prvog časa (već radi) i sme da premešta učenike između grupa,
  npr. 6 + 2 → 4 + 4.

## Ne-ciljevi
- Odobravanje svakog učenika pre ulaska u grupu.
- Automatsko raspoređivanje i unos slobodnih termina učenika. Dogovor ide preko WhatsApp-a.
- Potvrda premeštanja od strane učenika u sistemu.
- Mejlovi profesorima, ekrani na frontu, opšte ograničenje broja zahteva (produkcijski paket).

## Ne sme da se desi
- Premeštanje poništi uplatu ili učenik dobije dve uplatnice za isti kurs.
- Učenik dobije mejl da mu je upis otkazan zato što je premešten.
- Neko drugi prihvati tuđi poziv, ili učenik kroz poziv sazna da li neko ima nalog.

## Pristupi
**Poziv partnera**
- **A (izabrano): poziv vezan za mejl.** Groups čuva mejl, a ID partnera upisuje kad partner odgovori. Radi i bez naloga.
  Mana: „već je upisan na kurs“ se vidi tek pri prihvatanju.
- B: Groups po mejlu nađe nalog. Odbačeno: partner bez naloga ne može da se pozove, a otkriva se ko ima nalog.

**Premeštanje**
- **A (izabrano): isti upis menja grupu**, uz novi događaj. Payments prebacuje isti plan.
- B: otkaži pa dodaj ponovo. Odbačeno: poništava uplate i šalje pogrešne mejlove.

## Dizajn

### 1. Auth
- `GET /auth/professors` [prijavljen] → `[{ id, fullName }]`, samo uloga `professor`, po imenu. Bez mejla i telefona.
- `GET /auth/users/search?q=` [profesor, admin] → najviše 20: `[{ id, fullName, username, email }]`, samo učenici.
  Traži deo imena i prezimena, korisničkog imena ili mejla, bez razlike velikih i malih slova. `q` ima 3–100 znakova, inače `400`.
  Znakovi `%` i `_` se traže doslovno.
- Servisni ključ i dalje sme samo `GET /auth/admin/users/{id}`.

### 2. Groups: individualno
- `POST /enrollments/individual` proverava u Auth-u da `professorId` ima ulogu `professor`:
  nije profesor ili ne postoji → `400 INVALID_ENROLLMENT`; Auth nedostupan → `503 USER_CHECK_UNAVAILABLE` (upis se ne pravi).
- `GET /groups?professorId=` vraća i individualne prijave gde je taj profesor izabran, a termin još nije dodeljen.
  Lista i detalj grupe dobijaju `requestedProfessorId` (`null` za par i grupu).

### 3. Groups: poziv partnera
- `POST /enrollments/invite-partner` prima `{ courseId, inviteeEmail, paymentPlan? }`. `inviteeUserId` se ukida; front ga ne koristi.
- Mejl se skraćuje sa krajeva i prebacuje u mala slova, najviše 254 znaka. Svoj mejl → `400 INVALID_INVITATION`.
- Odgovor je isti bez obzira na to da li nalog postoji.
- `accept` i `decline`: mejl iz tokena mora da bude jednak mejlu poziva, inače `404 INVITATION_NOT_FOUND`. Mejl u tokenu je
  proveren, jer Auth ne prijavljuje korisnika dok ga ne potvrdi. Pri odgovoru se upisuje `InviteeUserId`.
- `GET /invitations/mine` [prijavljen] → otvoreni pozivi za moj mejl: `[{ token, courseId, courseName, inviterName, expiresAt }]`.
  Potreban je jer novi korisnik posle potvrde naloga ne dolazi nazad na link iz poziva.
- Ograničenja: 2 pokušaja po mejlu (kao sada) i najviše 10 poziva po korisniku za 24 h, i posle otkazivanja upisa.
  Razlog: poziv sada šalje mejl na bilo koju adresu.
- Događaj `PartnerInvited` nosi `InviteeEmail` umesto `InviteeUserId`.
- **Baza (`partner_invitations`, odobreno):** nova kolona `invitee_email` (nullable, 254), `invitee_user_id` postaje nullable,
  indeks `(inviter_enrollment_id, invitee_email)` umesto starog. Migracija postavlja zatečene pozive na čekanju na `Expired`,
  jer nemaju mejl.

### 4. Groups: premeštanje
`POST /groups/{id}/members/{enrollmentId}/move` `{ targetGroupId }` [profesor, admin] → `204`, uz audit zapis `MoveMember`.

- Obe grupe su tipa `Group`, za isti kurs, u statusu `Forming` ili `Ready`, i različite. Inače `400 CANNOT_MOVE_MEMBER`.
- Ne može u punu grupu, ni ako bi potvrđena grupa time pala sa 3 člana na 2. Grupa koja je već ispod 3 sme da se isprazni.
- Rok formiranja ciljne grupe ne važi za osoblje, kao ni kod ručnog dodavanja.
- Upis zadržava ID i način plaćanja. Status prati ciljnu grupu (`Ready` ili `Searching`), bez događaja o otkazivanju
  ili povratku u potragu. Ostali članovi obe grupe prate postojeća pravila kao pri ulasku i izlasku.
- Obe grupe i upis se snimaju u istoj transakciji. Istovremena promena → `409`.
- Novi događaj `MemberMoved(EnrollmentId, UserId, CourseId, FromGroupId, ToGroupId, PaymentPlan, FirstLessonAt?, Slots)`.
  `FirstLessonAt` se šalje samo ako je ciljna grupa potvrđena. Za premeštenog člana se **ne** šalje `MemberJoinedConfirmedGroup`.

### 5. Payments
Pravilo: jedan upis ima najviše jedan aktivan plan, bez obzira na grupu.

| Stara grupa | Ciljna grupa | Šta se dešava |
|---|---|---|
| nije potvrđena | nije potvrđena | Ništa; plan nastaje pri potvrdi |
| nije potvrđena | potvrđena | Nastaje plan iz `MemberMoved` |
| potvrđena | potvrđena | Isti plan prelazi; rokovi neplaćenog prate datum nove grupe |
| potvrđena | nije potvrđena | Isti plan prelazi; rokovi ostaju do potvrde nove grupe, pa se tada računaju |

- Plaćeno ostaje plaćeno, iznos i poziv na broj se ne menjaju, uplatnica i dalje važi.
- Kad stigne `GroupConfirmed`, za člana sa aktivnim planom se ne pravi drugi. Ako je u međuvremenu promenio način plaćanja u
  Groups-u, plan se menja samo ako ništa nije plaćeno. Za to Groups šalje `PaymentPlanChosen` pri svakom izričitom izboru
  (dopuna posle revizije); sama razlika u `GroupConfirmed` ne menja plan, jer je izbor mogao biti promenjen u Payments-u.
- Ako baš premeštanje potvrdi ciljnu grupu, stižu i `GroupConfirmed` i `MemberMoved`. Ishod je isti bez obzira na redosled.
  Ponovljena poruka ne menja ništa. Bez izmene baze.

### 6. Notifications
- Poziv ide na mejl iz događaja, bez pitanja Auth-u. Tekst dodaje: „Ako nemaš nalog, registruj se ovim mejlom.“
- Zaštita od duplog slanja za poziv koristi ID poziva kao primaoca, pa nema izmene baze.
- Novi mejl „Premešten/a si u drugu grupu“: kurs, novi termini i datum prvog časa ako je poznat.

## Greške
Novi kodovi: `CANNOT_MOVE_MEMBER` (400) i `USER_CHECK_UNAVAILABLE` (503).

## Testovi
- **Groups:** mejl drugačijih slova, tuđ nalog, svoj mejl, 11. poziv u danu, `mine`, partner koji je već upisan; premeštanje
  6 + 2 → 4 + 4, puna grupa, 3 → 2 u potvrđenoj, drugi kurs, započeta grupa, učenik dobija `403`, dva istovremena premeštanja.
- **Payments:** sva četiri reda tabele, plaćena prva rata, ponovljena poruka, uvek najviše jedan aktivan plan po upisu.
- **Notifications:** poziv osobi bez naloga, mejl o premeštanju, bez duplikata.
- **Auth:** nov test projekat i `auth.yml`. Prvo dve nove rute (prava, da lista profesora nema mejl, granice pretrage), pa
  osvežavanje tokena, reset lozinke i opseg servisnog ključa.
- Na kraju ceo tok na izdvojenom compose okruženju.

## Redosled i isporuka
Auth → poziv i individualno → premeštanje (Groups, Payments, Notifications zajedno) → vodič za front.
`PartnerInvited` menja oblik, pa se Groups i Notifications puštaju zajedno.
Radi se na novoj grani od `dev`, posle spajanja PR-a #16.

## Prepušteno izvođaču
Tačan izgled mejlova (u stilu postojećih), nazivi klasa i raspored testova.
