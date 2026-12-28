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
- [ ] Individualno / U paru → "Nastavi" → popunjena forma → "Pošalji prijavu"

## 3. Admin

- [ ] Admin panel → Grupe → Nova grupa (termini, profesor)
- [ ] Grupa → postavi datum prvog časa → "Pokreni grupu" → polaznik dobija mejl "Kurs počinje"
- [ ] Zamrzni / Otkaži upis kod polaznika
- [ ] Korisnici: promena uloge (polaznik → profesor)
- [ ] Uplate: lista (uplate pravi Payments, deo u izradi)

## 4. Polaznik u pokrenutoj grupi

- [ ] Lekcija: video, sekcije, "Označi sekciju kao završenu", napredak na kursu
- [ ] Zadaci za vežbu na dnu lekcije
- [ ] Neotključana lekcija ima katanac

## 5. Profesor

- [ ] Profesorski panel → moje grupe → polaznici sa telefonom i mejlom
- [ ] Directus: otvori lekciju → ikonica za pregled → sajt sa strane, prikaz na telefonu
- [ ] Lekcija "Glagoli ser i estar" je namerno neobjavljena: vidi se samo u pregledu
- [ ] Homepage → verzija "draft" → izmena se vidi u pregledu, a ne na sajtu

## Pre demoa u Directusu

- [ ] Cena e-knjige (sada 30 RSD, test vrednost) i cene za individualno / u paru
- [ ] Po želji objavi lekciju 3 posle demoa pregleda
