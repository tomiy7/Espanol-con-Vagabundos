# Bagovi za backend (iz `QA_REPORT.md`)

Na `dev` su rešeni **BUG-22** (tuđe uplate i iznos), **BUG-04** (velika i mala slova u mejlu) i **BUG-03** (dugačko ime). Provereno testovima nad dev servisima.

Testovi su u `tests/`, pokretanje je u `tests/README.md`.

## BUG-20: lozinka duža od 72 bajta (ostalo)

bcrypt proverava samo prva 72 bajta, pa prijava prolazi i kad je kraj duže lozinke pogrešan. U `RegisterRequestDto` i `ResetPasswordRequestDto` odbiti lozinku za koju je `Encoding.UTF8.GetByteCount(password) > 72`. Nije dovoljan `[MaxLength(72)]`, jer slova sa kvačicom zauzimaju dva bajta. Forma to već proverava.

Provera: `npx playwright test -g "BUG-20" --project=chromium`

## Predlog: ime uplatioca za e-knjigu

`GET /payments/pending` i `GET /payments/plans` vraćaju samo `userId`. Admin ime nalazi u spisku korisnika, a profesor nema to pravo: imena čita iz grupa, pa za e-knjigu vidi samo poziv na broj. Pomoglo bi polje `payerName` u oba odgovora.
