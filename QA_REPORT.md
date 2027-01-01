# QA izveštaj: Español con Vagabundos

29. decembar 2026, grana `feature/frontend` (`7225a72` + nekomitovane izmene). Kod aplikacije nije menjan.

## Stanje posle popravki (30. decembar 2026)

Ostatak izveštaja opisuje stanje **pre** popravki.

| Browser | Prošlo | Palo |
|---|---|---|
| Chromium | 499 | 7 |
| Firefox | 499 | 7 |
| WebKit | 499 | 7 |

- **Rešeno na frontendu:** BUG-01, 02, 03, 04 (za naloge sa mejlom malim slovima), 05, 06, 07, 09-19, 21, 24.
- **Čeka backend:** BUG-22, kao i serverski deo za BUG-03, 04 i 20 (`docs/BACKEND-BUGOVI.md`).
- **Naknadno (1. januar 2027, posle pokretanja iz tabele):** na `dev`-u su rešeni BUG-22 i serverski deo za BUG-03 i 04; ostaje BUG-20. Broj rata je **dve** (tako pravi Payments); BUG-08 pada dok se u Directusu na početnoj ne ispravi „četiri”. BUG-23: za demo stoje podaci jasno označeni kao primer, pa testovi namerno padaju.
- Preostalih 7 padova po browseru su BUG-08 (1), BUG-20 na serveru (1), BUG-22 (3) i BUG-23 (2).
- Tri testa su usklađena sa novim pravilima: lozinka je ograničena na 72 bajta (registracija i nova lozinka), a zauzetost korisničkog imena se proverava tek kad su sva polja ispravna.

## Zaključak

**Aplikacija u trenutnom stanju radne kopije nije spremna za demo:** zbog jednog zalutalog reda (BUG-01) svaka strana na `localhost:3000` vraća 500. Kad se taj red izuzme, glavni tokovi rade u Chromiumu, Firefoxu i WebKitu: registracija, potvrda mejla, prijava, nova lozinka, upis u grupu, lekcije, admin i profesorski panel.

Nađena su **24 baga**: 1 blokirajući, 5 visokih, 11 srednjih, 7 niskih.

**Pre demoa (3. januar):** BUG-01, BUG-02, BUG-03, BUG-04, BUG-08.
**Pre puštanja (oko 11. januara):** još BUG-11, BUG-22 i BUG-23.

## Rezultati

| Pokretanje | Ukupno | Prošlo | Palo | Preskočeno |
|---|---|---|---|---|
| Glavno (489 testova × 3 browsera, 17,6 min) | 1467 | 1294 | 173 | 0 |
| Dopunsko (testovi napisani tokom glavnog + jedna pooštrena provera) | 33 | 9 | 24 | 0 |

| Browser (glavno) | Prošlo | Palo |
|---|---|---|
| Chromium | 432 | 57 |
| Firefox | 432 | 57 |
| WebKit | 430 | 59 |

- Svaki pad odgovara nekom od 24 baga; ponavljanje palih testova je isključeno, a nijedan neuspešan test nije uklonjen.
- Tri pada su bila samo u WebKitu i nemaju oznaku baga u nazivu. Ponovljena 10 puta zasebno, padala su 3/10, 3/10 i 1/10. Screenshotovi pokazuju izbrisana polja, što odgovara **BUG-24**. Zato je dodat poseban test koji taj bag ponavlja svaki put.
- Jedna provera BUG-19 u WebKitu je u glavnom pokretanju *lažno prošla*, jer test nije prepoznavao Safarijev tekst greške. Ispravljena je i u dopunskom pokretanju pada u sva tri.
- U glavnom broju je i 6 testova (2 po browseru) iz već postojećeg primera `example.spec.ts`; oni proveravaju sajt playwright.dev, ne vašu aplikaciju.

**Dokazi:** `npx playwright show-report` (dopunsko: `npx playwright show-report playwright-report/dopuna`). Screenshot i trace za svaki pad su u `test-results/`. Oba foldera su u `.gitignore` i **sledeće pokretanje ih briše**.

## Kako je testirano

Sajt je pokrenut kao produkcioni build **kopije** frontenda, sa posebnim bazama, RabbitMQ-om i lokalnim sandučetom za mejlove. Vaše baze nisu menjane i nijedan mejl nije izašao sa računara. Kopija se od radne verzije razlikuje samo po uklonjenom `/mcp` (BUG-01), krajevima redova i `.env.local`. Bez toga se nijedna strana ne bi otvorila. BUG-01 je testiran na pravoj `localhost:3000`.

Prvo je aplikacija istražena preko Playwright MCP-a (34 kombinacije uloge i rute), pa je napisan plan (`tests/TEST_PLAN.md`), pa testovi. Pokretanje: `tests/README.md`.

## Bagovi

### Blokirajući

**BUG-01: svaka strana vraća 500**
- Koraci: `npm run dev`, otvori bilo koju stranu.
- Očekivano: strana se otvara. Dobijeno: 500, greška pri kompajliranju.
- Uzrok: tekst `/mcp` na početku reda 61 u `frontend/app/courses/[id]/CourseLessonsList.tsx` (nije komitovan). Popravka: obrisati ta 4 znaka.

### Visoki

**BUG-02: ispravni mobilni brojevi od 9 cifara se odbijaju**
- Koraci: `/register`, telefon `063123456` ili `+38163123456`.
- Očekivano: prihvaćeno, kao na backendu (`6[0-9]{7,8}`). Dobijeno: „formatu 06…”. Ti ljudi ne mogu da se registruju.
- Mesto: `frontend/app/register/page.tsx:222`.

**BUG-03: ime ili prezime duže od 50 znakova ruši registraciju**
- Koraci: `/register`, ime od 51 znaka, ostalo ispravno.
- Očekivano: poruka uz polje. Dobijeno: API vraća 500, a korisnik vidi opštu grešku i ne zna šta da ispravi.
- Baza prima 50 znakova, a ni frontend ni `RegisterRequestDto` to ne proveravaju. Kroz pravi API je potvrđeno za ime; za prezime je potvrđeno da ga forma šalje.

**BUG-04: prijava i nova lozinka razlikuju velika i mala slova u mejlu**
- Koraci: nalog `ana@…`, prijava sa `ANA@…` ili `ana@… ` (razmak na kraju); isto na „Zaboravljena lozinka”.
- Očekivano: isti nalog. Dobijeno: prijava odbijena. Kod nove lozinke piše „Proveri svoj mejl”, a **mejl nikad ne stiže**.
- Telefoni često sami stave veliko početno slovo i razmak. Mesto: `UserRepository.cs:27`.

**BUG-11: sesija se ne obnavlja, a odjava ne važi na serveru**
- Koraci: ostani prijavljen dok access token ne istekne (30 min), pa otvori „Moj nalog”; posebno: klikni „Odjavi se”.
- Očekivano: sesija se obnovi refresh tokenom; odjava ga poništi. Dobijeno: korisnik je izbačen; `/auth/refresh` i `/auth/logout` se nikad ne pozivaju, pa refresh token posle odjave ostaje važeći.

**BUG-22: svaki prijavljen korisnik može da čita i otkaže tuđu uplatu i sam odredi iznos (API)**
- Koraci: kao student pozvati `GET /payments/{tuđi id}`, `POST /payments/{tuđi id}/cancel`, `POST /payments` sa `amount: 1`.
- Očekivano: 403/404, a iznos određuje server. Dobijeno: 200, uplata je otkazana; nalog na 1 RSD je napravljen.
- Ublažava: ID uplate je dug i nasumičan, pa ga nije lako pogoditi, a uplatu i dalje potvrđuje admin. Potvrda je ispravno dozvoljena samo adminu.
- Mesto: `PaymentsController.cs` (`Create`, `Cancel`, `GetById`), deo za backend.

### Srednji

**BUG-05: engleske poruke na srpskom sajtu.** Pogrešna lozinka → „Wrong username or password”. Predugačak ili neispravan mejl (`/forgot-password`, `/verify-email`) i token duži od 200 znakova → „The field … must be…” ili „invalid format”. Očekivano: srpski.

**BUG-06: izgled na nekim širinama**
- 320 px, `/register`: Ime, Prezime, Lozinka i Potvrda izlaze iz kartice za 13 px.
- 320 px, `/admin/groups/:id`: polje za datum izlazi za 20 px.
- 768 px, ime od 50 znakova: header je širok 997 px, dugme naloga odsečeno.
- 640 px, svaki prijavljen korisnik: header je širok 676 px, dugme naloga odsečeno.

**BUG-07: mejl prijatelja se ne proverava.** `/enrollment` → „U paru” → prazno ili `nije-mejl` → „Nastavi”. Očekivano: poruka. Dobijeno: ide dalje. Predugačak unos napravi poruku od 3136 znakova, preko granice od 2000.

**BUG-08: različit broj rata.** Početna kaže četiri mesečne rate, prijava za grupu „dve rate”. Očekivano: isto. Tačan broj znate vi.

**BUG-12: kontakt modal i tastatura.** Pri otvaranju fokus ne ulazi u modal, a Tab izlazi na stranu iza njega. Mesto: `frontend/app/ContactDialog.tsx`.

**BUG-17: bez kraja ako server ne odgovara.** Svih 5 formi, „Moj nalog” i strana kursa čekaju bez poruke. Aplikacija nema definisan rok; kriterijum testa je bio 20 s.

**BUG-18: neispravan odgovor na prijavu se računa kao uspeh.** Odgovor 200 sa `{}` upiše „undefined” kao token i vodi na početnu, bez poruke. Mesto: `frontend/app/login/page.tsx:52`.

**BUG-19: neispravan odgovor servisa obara stranu.** Odgovor 200 sa `{}` na 8 od 11 proverenih mesta daje opštu stranu „Nešto nije u redu” ili, na `/enrollment`, sirov tekst „(intermediate value) is not iterable”. Očekivano: poruka u tom delu strane i „Pokušaj ponovo”.

**BUG-21: dugo ime širi admin strane**
- `/admin/groups/:id` na 768 px: već sa „Aleksandra Konstantinović-Stojanović” strana je 825 px, a „Dodaj u grupu” je van ekrana.
- `/admin/users` na 320 px: ime od 50 znakova bez razmaka širi stranu na 603 px.

**BUG-23: pravne strane imaju prazna mesta.** Na uslovima i politici privatnosti piše `[PIB]`, `[Adresa sedišta]`, `[kontakt email]`… Mesto: `frontend/src/components/LegalPage.tsx:5`. Obavezno pre puštanja.

**BUG-24: brz unos na sporoj mreži se briše.** Na `/register` ili `/login` kucaj dok se JavaScript još učitava, pa pređi u sledeće polje. Očekivano: tekst ostaje. Dobijeno: prethodno polje se isprazni.

### Niski

- **BUG-09:** rok grupe od 91+ dana odbija tek server, a poruka ne pominje rok ni granicu od 90. Mesto: `CreateGroupForm.tsx:62`.
- **BUG-10:** posle čuvanja prvog časa ne ostaje poruka „Datum prvog časa je sačuvan.” (datum jeste sačuvan). Verovatan uzrok je `key` na `PlannedStartForm`, koji ponovo pravi formu.
- **BUG-13:** polja kontakt forme imaju samo placeholder, bez oznake za čitače ekrana.
- **BUG-14:** prazna registracija prvo prijavi korisničko ime, a ne prvo polje (Ime); vidi se samo jedna greška odjednom.
- **BUG-15:** naslov strane kursa nema „| Español con Vagabundos”.
- **BUG-16:** „Moj nalog” kaže „Zdravo, Ana”, a header „Vagabunda Ana”.
- **BUG-20:** kod lozinke duže od 72 bajta proverava se samo početak; kraj može biti pogrešan (bcrypt). Dovoljno je ograničiti dužinu.

## Šta je pokriveno

| Oblast | Provereno | Testova po browseru |
|---|---|---|
| Rute | 17 traženih ruta + 404, naslovi, konzola, zaštita po ulozi, istekao token, robots, sitemap | 42 |
| Registracija | svih 8 polja: prazno, min-1, min, max, max+1, unicode, predugačko; zauzete vrednosti | 62 |
| Prijava, lozinka, potvrda mejla | granice, unicode, nevažeći token | 41 |
| Kontakt | iste granice u formi i na serveru | 39 |
| Prijava na kurs | načini, mejl prijatelja, popunjena grupa | 17 |
| Admin i profesor | nova grupa, datum časa, korisnici, uplate | 36 |
| Navigacija | header, meni naloga, modal, footer, odjava | 14 |
| Responsive | 23 kombinacije strana × 5 širina, meni i modal na svakoj, dugi podaci | 143 |
| Greške API-ja | 500, offline, bez odgovora, neispravan odgovor, dupli klik | 80 |
| Pravi tokovi | bez lažnih odgovora, kroz sve servise | 13 |
| Uplate i pravni podaci | pristup preko API-ja | 6 |
| Spora mreža | unos pre učitavanja | 2 |

**Dupli klik:** 5 formi i 4 akcije (potvrda uplate, ulazak u grupu, nova grupa, ponovno slanje mejla) šalju samo jedan zahtev. Radi ispravno.

**Lažni odgovori:** testovi granica na registraciji, većina testova novih grupa i svi testovi grešaka zamenjuju odgovor API-ja. Dokazuju ponašanje frontenda, ne servera.

## Šta NIJE testirano

**Spoljni servisi i okruženje**
- Pravo slanje kontakt poruke preko Resenda (ključ je namerno prazan) i isporuka u Gmail/Outlook.
- Prava uplata, skeniranje QR koda i izgled uplatnice.
- Directus: uređivanje sadržaja i pregled neobjavljenog (`live preview`).
- Produkcija: HTTPS, domen, produkcioni CORS, Docker slika frontenda, rezervne kopije.
- Puštanje YouTube snimka u lekciji.

**Delimično**
- Potvrda i otkazivanje uplate i promena uloge kroz admin panel: samo sa lažnim odgovorom, ne do kraja kroz servise.
- Dupli klik na: otkazivanje prijave, promenu plana, pokretanje, završetak i zamrzavanje.
- Greške API-ja na svim admin akcijama osim ulaska u grupu; učitavanje bez odgovora je probano na „Moj nalog” i strani kursa.
- Zauzeće poslednjeg mesta od dva studenta istog trenutka.
- Popunjena grupa: samo prikaz; prelazak u „Ready” i mejl polaznicima nisu provereni.
- Prezime preko 50 znakova na pravom API-ju.

**Uopšte ne**
- Pravi telefoni, prava Safari aplikacija i dodirna tastatura (WebKit na Windowsu je blizak Safariju, ali nije isti).
- Čitači ekrana, kontrast i potpuna WCAG provera; proverene su samo stavke navedene gore.
- Opterećenje i brzina; mnogo istovremenih korisnika.
- Potpuna bezbednosna provera (XSS, ograničenje pokušaja prijave, pristup svim endpointima). BUG-22 je nađen usput, pa provera ostalih endpointa ima smisla.
- Unit testovi backenda nisu pokretani.
