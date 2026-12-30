# Plan testiranja

Izveden iz koda i istraživanja aplikacije preko Playwright MCP-a (sve rute, uloge: gost, student, upisan student, profesor, admin).

1. **Zdravlje i rute** (`health.spec.ts`): radna kopija se kompajlira, status i naslov svake rute, zaštita po ulogama, greške u konzoli, 404, robots, sitemap.
2. **Validacija polja** (`register`, `auth-forms`, `contact`, `enrollment`, `staff-forms`): za svako polje min-1, min, max, max+1, prazno, predugačko, unicode. Pravila dolaze iz frontend regexa/atributa, DTO-a i šeme baze.
3. **Navigacija i interakcija** (`navigation.spec.ts`): header, dropdown, mobilni meni, modal, footer, odjava, tastatura.
4. **Responsive** (`responsive.spec.ts`): 320, 768, 1024, 1440, 2560; horizontalni skrol, sadržaj van ekrana ili kartice, preklapanje u headeru, dostupnost funkcija.
5. **Greške API-ja** (`api-errors.spec.ts`, `slow-load.spec.ts`): 500, bez odgovora, offline, neispravan odgovor, dupli klik.
6. **Pravi tokovi bez mokova** (`flows.spec.ts`): registracija + mejl + potvrda, nova lozinka, upis u grupu i otkazivanje, lekcije i progres, profesor, admin.
7. **Pristup i sadržaj** (`security-content.spec.ts`): ko sme da čita, otkaže i potvrdi uplatu; popunjeni pravni podaci.

Očekivanje uvek dolazi iz pravila (kod, DTO, baza) ili iz osnovnog UX zahteva, ne iz trenutnog ponašanja; test koji nađe bag ostaje crven i nosi oznaku `[BUG-xx]`.
„Timeout”: aplikacija nema definisan rok, pa je kriterijum testa da korisnik dobije poruku za najviše 20 s.
