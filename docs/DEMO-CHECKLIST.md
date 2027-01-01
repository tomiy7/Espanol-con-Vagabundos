# Provera pred demo (3. januar)

Lokalno: `docker compose --profile frontend up -d` (bez `-f`), pa `npm run dev` u `frontend/`.
Mejlovi stižu u Mailpit: http://localhost:8025. Directus: http://localhost:8055.

Demo nalozi: `demo_polaznik`, `demo_profesor`, `demo_admin` (lozinka je kod tebe).
Da probaš od nule, napravi novog polaznika (mejl tipa `test1@vagabundos.test`, stiže u Mailpit).

## 1. Gost (računar i telefon)

- [ ] Početna: naslov, "Za koga je kurs", predavači sa slikama
- [ ] Telefon: dugme "Meni" otvara sve linkove
- [ ] Kursevi → kurs: opis, cena u grupi, lekcije zaključane
- [ ] Footer: "Kontaktiraj nas" šalje poruku (stiže na CONTACT_TO_EMAIL)
- [ ] Uslovi korišćenja i Politika privatnosti se otvaraju

## 2. Polaznik

- [ ] Registracija → mejl "Potvrdi svoju mejl adresu" u Mailpitu → link prijavljuje
- [ ] Zaboravljena lozinka → mejl → nova lozinka radi
- [ ] Prijava na kurs → Grupno → izbor grupe i načina plaćanja → "Prijavi se u ovu grupu"
- [ ] Mejl "Prijava je primljena"
- [ ] Moj nalog → Moji kursevi: status, promena plaćanja, otkazivanje
- [ ] Individualno → izbor profesora → "Pošalji prijavu"
- [ ] U paru → mejl partnera → "Pošalji poziv" → link iz mejla → partner prihvata
- [ ] Kad grupa dobije datum: Moj nalog → Moje uplate → uplatnica (PDF), promena na dve rate
- [ ] Strana kursa → "Kupi samo e-book" → QR kod i uplatnica

## 3. Admin

- [ ] Admin panel → Grupe → Nova grupa (termini, profesor)
- [ ] Grupa → postavi datum prvog časa → "Pokreni grupu" → polaznik dobija mejl "Kurs počinje"
- [ ] Zamrzni / Otkaži upis kod polaznika
- [ ] Korisnici: promena uloge (polaznik → profesor)
- [ ] Uplate: potvrda uplate, zakasnele, "Za odluku" (plaćeno pa otkazano)
- [ ] Grupa: pretraga i dodavanje polaznika, premeštanje u drugu grupu, istorija izmena

## 4. Polaznik u pokrenutoj grupi

- [ ] Lekcija: video, sekcije, "Označi sekciju kao završenu", napredak na kursu
- [ ] Zadaci za vežbu na dnu lekcije
- [ ] Neotključana lekcija ima katanac

## 5. Profesor

- [ ] Profesorski panel → Grupe → polaznici sa telefonom i mejlom
- [ ] Individualna prijava → "Dodeli" termin
- [ ] Uplate: profesor može da potvrdi uplatu
- [ ] Directus: otvori lekciju → ikonica za pregled → sajt sa strane, prikaz na telefonu
- [ ] Lekcija "Glagoli ser i estar" je namerno neobjavljena: vidi se samo u pregledu
- [ ] Homepage → verzija "draft" → izmena se vidi u pregledu, a ne na sajtu

## Pre demoa u `.env`

- [ ] `PAYMENT_RECEIVER_ACCOUNT` (18 cifara): bez njega nema uplatnica ni kupovine e-knjige

## Pre demoa u Directusu

- [ ] Početna: "dve rate po 19.700 din" umesto četiri po 9.850
- [ ] Cena e-knjige (sada 30 RSD, test vrednost) i cene za individualno / u paru
- [ ] Po želji objavi lekciju 3 posle demoa pregleda
