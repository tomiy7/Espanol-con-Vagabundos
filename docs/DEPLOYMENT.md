# Produkcija

Jedan server, jedan domen. Caddy prima sav saobraćaj i sam uzima HTTPS sertifikate, ostalo nije vidljivo spolja.

```text
https://domen.rs/            -> frontend
https://domen.rs/api/...     -> Auth, Courses, Groups, Payments
https://cms.domen.rs         -> Directus (sadržaj i slike)
```

Kroz `/api` prolaze samo javne rute. `/internal`, `/swagger` i `/health` nisu dostupni spolja.

## Šta je potrebno

- Linux server sa Docker-om i Compose-om 2.24 ili novijim, otvoreni portovi 80 i 443. Za početak 4 GB memorije (procena, nije mereno).
- DNS: `A` zapis za domen i za `cms` poddomen ka serveru, **pre prvog pokretanja**.
- Nalog kod mejl provajdera, sa podešenim SPF, DKIM i DMARC zapisima za domen.

## Podešavanja: `deploy/.env.prod`

Fajl postoji samo na serveru (`chmod 600`), git ga ignoriše. Bez obaveznih vrednosti Compose odbija da krene i kaže koja nedostaje.
Lozinke i ključeve praviti sa `openssl rand -hex 32`: samo slova i cifre, jer ulaze u adrese za povezivanje.

| Promenljiva | Primer / napomena |
|---|---|
| `SITE_ADDRESS`, `SITE_URL` | `domen.rs`, `https://domen.rs` (bez `/` na kraju) |
| `CMS_ADDRESS`, `CMS_URL` | `cms.domen.rs`, `https://cms.domen.rs` |
| `ACME_EMAIL` | adresa za obaveštenja o sertifikatima |
| `DB_PASSWORD`, `RABBITMQ_PASSWORD` | posebna vrednost za svaku |
| `JWT_SECRET` | posebna vrednost, ista za sve servise |
| `AUTH_SERVICE_ADMIN_TOKEN` | ključ kojim servisi čitaju korisnike, najmanje 32 znaka |
| `PAYMENTS_SERVICE_TOKEN` | ključ za uplatnice u mejlu, najmanje 32 znaka |
| `DIRECTUS_SECRET`, `DIRECTUS_ADMIN_EMAIL`, `DIRECTUS_ADMIN_PASSWORD` | prvi administrator sadržaja |
| `PAYMENT_RECEIVER_ACCOUNT` | račun škole; uz njega `PAYMENT_RECEIVER_ADDRESS`, `_PIB`, `_MB` |
| `SMTP_HOST`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | od provajdera; `SMTP_PORT` je 587, `SMTP_USE_SSL` je `true` |
| `COURSES_DIRECTUS_TOKEN` | token kojim Courses čita e-knjige iz Directus-a (korak 3 ispod). Bez njega preuzimanje vraća `503` |
| `RESEND_API_KEY`, `CONTACT_TO_EMAIL`, `PREVIEW_SECRET`, `DIRECTUS_SERVER_TOKEN` | opciono, za sajt |

## Prvo puštanje

```bash
alias dc='docker compose --env-file deploy/.env.prod -f docker-compose.yml -f docker-compose.prod.yml --profile frontend'

dc up -d --build
dc ps -a                 # *.migrate: Exited (0), servisi: healthy
dc run --rm --no-deps notifications.api send-test-email tvoja@adresa.rs
```

Profil `frontend` radi tek kad folder `frontend/` stigne u granu. Do tada izostaviti `--profile frontend`: API i Directus rade, a sajt vraća `502`.

1. **Prvi administrator sajta.** Registrovati se na sajtu i potvrditi mejl, pa jednom:
   `dc exec authdb psql -U postgres authdb -c "UPDATE users SET role='admin' WHERE email='tvoja@adresa.rs'"`.
   Posle se prijaviti ponovo. Ostale uloge dodeljuje administrator sa sajta.
2. **Sadržaj.** Tabele `courses`, `lessons`, `sections` i `tasks` pravi Directus. Lokalni sadržaj se prenosi kopijom baze `coursesdb` i fajlova.
3. **Prava u Directus-u.** Uloga Public ne sme da čita `sections`, `tasks`, `courses.ebook_pdf` ni `lessons.recording_url`: tako bi se sadržaj video bez upisa.
   Public ne sme da čita ni **PDF e-knjiga**: e-knjige držati u posebnom folderu, a ulozi Public dozvoliti `directus_files` samo za
   folder sa slikama. Provera: `https://cms.domen.rs/assets/{id PDF-a}` bez prijave mora da vrati `403`.
   Za Courses napraviti posebnog korisnika koji sme samo da čita `directus_files` i njegov statički token upisati u `COURSES_DIRECTUS_TOKEN`.

## Nova verzija

```bash
./deploy/backup.sh /srv/backups
git pull
dc up -d --build
```

Migracije se izvrše pre servisa. Ako migracija ne uspe, servis se ne pokreće: `dc logs payments.migrate`.
Vraćanje na staru verziju posle migracije traži i vraćanje baze iz kopije.

## Rezervne kopije

`deploy/backup.sh <folder> [broj dana]` kopira svih pet baza i Directus fajlove, a starije od 14 dana briše. Pustiti ga iz `cron`-a svake
noći i **jednu kopiju držati van servera**: ova sama ne pomaže ako server nestane. Kopije sadrže lične podatke.

Vraćanje jedne baze (ovo briše njen trenutni sadržaj):

```bash
dc stop payments.api
dc exec -T paymentsdb pg_restore -U postgres --clean --if-exists -d paymentsdb < /srv/backups/<datum>/paymentsdb.dump
dc start payments.api
```

## Provera i problemi

| Pojava | Gde gledati |
|---|---|
| Sajt nema sertifikat | `dc logs caddy`; DNS mora da pokazuje na server, a port 80 da bude otvoren |
| Mejlovi ne stižu | `dc logs notifications.api`; poruke koje nisu uspele čekaju u `.dead` redu |
| Mejlovi o uplatama ne idu | `PAYMENTS_SERVICE_TOKEN` (32+ znaka) i `PAYMENT_RECEIVER_ACCOUNT` |
| Prijava vraća `429` | Više od 20 pokušaja u minuti sa iste adrese; prolazi posle minuta |

## Ograničenja

- Sve je na jednom serveru: dok se servis ponovo pokreće, kratko nije dostupan.
- Nema praćenja rada ni obaveštenja o padu. Za početak je dovoljna spoljna provera adrese `https://domen.rs/api/courses`.
- Ograničenje pokušaja postoji samo na javnim rutama naloga.
