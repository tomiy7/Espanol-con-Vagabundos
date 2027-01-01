# Akcije i preuzimanje e-knjige

Celina 4 od 5 (upis → uplate → progres → **akcije i e-knjiga** → produkcijski paket).
Sve odluke su potvrđene 2027-01-01.

## Cilj

- Profesor ili admin unese akciju, sajt pokaže staru i novu cenu, a uplatnica stigne sa popustom.
- Ko je platio e-knjigu ili kurs može da preuzme PDF. Niko drugi ne može, ni ako pogodi adresu.

Nije obuhvaćeno: paketi, kodovi za popust, popust za određenog učenika, izmena postojeće akcije.

## Pristupi

- **Obračun u Payments-u** (izabrano, već dogovoreno u dizajnu cena): Courses čuva redovne cene, a isti obračun koriste
  prikaz, uplatnica za kurs i e-knjiga. Obračun na frontu ili u Courses-u bi mogao da se raziđe sa uplatnicom.
- **E-knjiga kroz Courses** (izabrano): Courses jedini zna koji je fajl. Pita Payments da li je plaćeno i šalje PDF iz
  Directus-a. Privremen link ka Directus-u bi mogao da se podeli, a fajl bi morao da bude dostupan spolja.

## Akcije

- Naziv, procenat (ceo broj, 1–90), početak, kraj, kurs (prazno = svi) i tip cene (prazno = svi):
  `Individual`, `Pair`, `Group`, `Ebook`.
- Kraj nije uključen: akcija do 10. januara u 00:00 ne važi 10. januara.
- Ako ih važi više, primenjuje se najveći popust. Ne sabiraju se.
- Cena se prvo zaokruži na ceo dinar, pa se izračuna popust, takođe u celim dinarima.
- Akcija se ne menja, nego se prekine i unese nova. Izdate uplatnice ostaju iste. Unos, prekid i poništavanje idu u evidenciju (`audit`).
- Pogrešno uneta akcija se poništava (`void`): ko još nema uplatnicu plaća bez tog popusta.
- **Važi akcija iz trenutka upisa**, i kad se grupa potvrdi kasnije ili se akcija u međuvremenu prekine. Ko se upisao pre akcije
  nema popust. U paru se za oba partnera računa dan kad je poslat poziv koji je prihvaćen. Premeštanje u drugu grupu ne menja vreme upisa.
- Pamti se samo popust: redovna cena je ona koja važi kad se uplatnica izdaje, pa je ne treba menjati dok neko čeka potvrdu grupe.
- Iznos je zaključan posle izdavanja: promena načina plaćanja, nova uplatnica i premeštanje ga ne menjaju.
- Neplaćena uplatnica za e-knjigu zadržava svoj iznos. Učenik može da je poništi i zatraži novu.

## E-knjiga

- Pravo ima ko je platio e-knjigu, ili ima plan za kurs koji nije otkazan i na kom je bar jedna rata plaćena.
  Zato pravo ostaje i kad istekne pristup lekcijama (30 dana posle kursa). Osoblje uvek može.
- Radi i za kurs koji je sklonjen iz ponude, jer je već plaćen.
- Fajl ide kroz server. ID fajla i adresa u Directus-u se nikad ne vraćaju.

## Greške

| Slučaj | Odgovor |
|---|---|
| Kurs ne postoji | `404 COURSE_NOT_FOUND` |
| Courses ne radi (cena) | `503 PRICING_UNAVAILABLE` |
| Akcija nije ispravna / već je završena | `400 INVALID_PROMOTION` / `400 CANNOT_END_PROMOTION` |
| Nije plaćeno | `403 NO_EBOOK_ACCESS` |
| Kurs nema e-knjigu | `404 EBOOK_NOT_FOUND` |
| Payments ne radi | `503 ACCESS_CHECK_UNAVAILABLE` |
| Directus ne radi, token nije podešen ili nema prava, ili je fajl obrisan (Directus ta dva slučaja ne razlikuje) | `503 EBOOK_UNAVAILABLE` |
