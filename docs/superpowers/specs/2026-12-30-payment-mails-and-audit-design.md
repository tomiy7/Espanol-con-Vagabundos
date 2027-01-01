# Uplate: mejl sa uplatnicom, podsetnik, ponovno izdavanje, zapis i kašnjenja

Celina 2 od 5 (upis → **uplate** → progres → akcije i e-knjiga → produkcijski paket). Uz nju ide i zatvaranje prazne grupe.

**Status: odobreno 2026-12-30.** Dogovoreno 2026-12-30: druga rata se šalje 7 dana pre roka, šalje se jedan podsetnik, ratu ponovo
izdaju i profesor i admin uz zapis. Ostalo je predlog.

## Zašto
- Uplatnica se izda sama, ali učenik to ne sazna. Mora sam da uđe na sajt i nađe je.
- Osoblje može da poništi ratu, ali niko ne može da izda novu, pa učenik nema čime da plati.
- Potvrda uplate pamti ko ju je uradio; poništavanje, promena načina plaćanja i ostalo ne pamte.
- Filter `overdue=true` gleda samo 200 najnovijih planova, pa stariji dužnici mogu da ispadnu iz spiska.
- Prazna grupa ostaje otvorena i drži termine profesora.

## Šta ne sme da se desi
- Učenik dobije uplatnicu ili podsetnik za nešto što je već potvrđeno ili poništeno.
- Isti mejl stigne dvaput, ili uopšte ne stigne jer je neki servis kratko bio ugašen.
- Pri puštanju svi stari dužnici odjednom dobiju mejl.
- Neko bez prava dođe do tuđe uplatnice.

## Van obima
Povraćaj novca, vraćanje pogrešno potvrđene uplate, čitanje izvoda iz banke, isključivanje učenika koji kasni.

## Pristupi za mejl
- **A (izabrano): PDF u prilogu.** Payments javi da je uplatnica spremna, a Notifications pri slanju od njega uzme svež PDF.
  Radi i dok front nema stranicu „Moje uplate“, a poništena uplata se ne šalje. Cena: jedna interna ruta i jedan servisni ključ.
- B: samo link i podaci u tekstu. Jednostavnije, ali učenik mora da se prijavi, a stranica još ne postoji.
- C: PDF u samoj poruci. Bez nove rute, ali su lični podaci u redu poruka i može da stigne zastarela uplatnica.

## Rešenje

### 1. Kada ide koji mejl

| Mejl | Kada |
|---|---|
| Uplatnica za ceo iznos ili prvu ratu | Čim se izda |
| Uplatnica za drugu ratu | 7 dana pre roka; odmah ako je rok bliži |
| Nova uplatnica | Posle ponovnog izdavanja ili promene načina plaćanja. Tekst kaže da staru ne koristi |
| Podsetnik | Jednom po uplati, 2 dana posle roka, sa uplatnicom u prilogu i rečenicom „Ako si već platio/la, zanemari ovaj mejl“ |

- Dva dana čekanja su zato što osoblje uplate potvrđuje ručno, po izvodu. Broj dana je u podešavanjima.
- Mejl sadrži iznos, rok, račun, poziv na broj, svrhu, PDF i link ka sajtu.
- Dok je plan na pregledu (`needsReview`) mejl ne ide: učenik je verovatno platio po staroj uplatnici.
- E-knjiga nije obuhvaćena: učenik uplatnicu dobija odmah na ekranu.
- Ako račun primaoca nije podešen, ništa se ne šalje dok se ne podesi, uz upozorenje u logu.
- Pomeranje datuma posle slanja ne šalje novu uplatnicu. Stara i dalje važi (isti iznos i poziv na broj), a mejl o
  pomeranju već postoji.

### 2. Payments
- Pozadinska provera, po uzoru na postojeći izdavač, nalazi uplate za slanje. Oznaka „poslato“ i događaj snimaju se zajedno,
  a događaj se šalje preko outbox-a kao u Groups-u.
- Događaji: `PaymentSlipReady` i `PaymentOverdue` (ID uplate, plana, korisnika i kursa).
- `POST /internal/payments/{id}/slip` `{ payerName }` vraća podatke i PDF, samo uz servisni ključ `PAYMENTS_SERVICE_TOKEN` (`X-Service-Key`).
  Izmenjeno pri izradi: ime uplatioca ne ide u adresu, a reverse proxy zatvara ceo `/internal`. Ako uplata više nije
  na čekanju vraća `409`, pa se mejl ne šalje.
- `POST /payments/{id}/reissue` `{ dueAt? }` [profesor, admin] → `201`. Stara neplaćena rata se poništi, a nova ima isti iznos i
  redni broj i nov poziv na broj. Bez `dueAt` zadržava stari rok, ali najmanje 3 dana od danas. Ne može ako je rata plaćena,
  ako za nju već postoji druga važeća uplata ili ako je plan otkazan → `400 CANNOT_REISSUE`.
- Ako se potvrdi stara, zamenjena uplatnica, u istom snimanju se poništavaju nove koje bi naplatile isto, a za neplaćeni deo
  se izdaje ostatak. Učenik nikad ne duguje više od cene kursa.
- Zapis (audit) za: potvrdu, poništavanje, ponovno izdavanje, promenu načina plaćanja i zatvaranje pregleda. Snima se zajedno sa
  promenom. Čita se kroz `GET /payments/audit?entityId=&actorUserId=&take=` [profesor, admin], kao u Groups-u.
- `GET /payments/overdue?courseId=&groupId=` [profesor, admin]: sve zakasnele uplate, najstarije prve. Sadrži ime, mejl i telefon
  učenika, iznos, rok, broj dana kašnjenja i da li je podsetnik poslat. Kontakt je `null` ako Auth ne odgovara.
- Isti filter u `GET /payments/plans?overdue=true` prelazi u bazu, pa više ne gubi starije planove.

### 3. Notifications
Dva nova mejla i podrška za prilog. Ako Payments ne odgovara, poruka se ponavlja kao i do sada. Bez promene baze.

### 4. Groups: zatvaranje prazne grupe
`POST /groups/{id}/dissolve` [profesor, admin] → `204`, uz zapis. Samo grupa tipa `Group` bez članova koja nije počela, inače
`400 CANNOT_DISSOLVE`. Grupa postaje `Dissolved` i oslobađa termine. Bez promene baze.

### 5. Promena baze: samo Payments, traži odobrenje
- `payments`: kolone `slip_sent_at`, `overdue_reminder_sent_at` i `due_at_fixed` (dodato posle revizije: rok koji je osoblje
  izabralo ne menja se kad se pomeri prvi čas).
- Nove tabele `outbox_messages` i `audit_entries`, iste kao u Groups-u.
- Migracija postojeće neplaćene uplate označava kao već poslate, da pri puštanju ne krenu stari mejlovi. Izuzetak: druga rata sa
  rokom daljim od 7 dana ostaje neoznačena i dobija mejl na vreme. Podsetnik se označava samo za rokove koji su već prošli.

## Testovi
- **Payments:** svaki red tabele mejlova, plaćeno i poništeno pre slanja, ponovljena provera i dva procesa ne šalju dvaput,
  ponovno izdavanje sa svim zabranama, zapis za svaku radnju, dužnik stariji od 200 planova, interna ruta bez ključa i sa pogrešnim.
- **Notifications:** prilog je ispravan PDF, uplata u međuvremenu potvrđena, Payments privremeno ugašen.
- **Groups:** prazna, sa članovima, započeta, oslobođen termin, učenik dobija `403`, neko ulazi dok se grupa zatvara.
- Na kraju ceo tok na izdvojenom okruženju, pa vodič za front.

## Isporuka
Nova grana posle spajanja PR-a #17. Payments i Notifications se puštaju zajedno, uz nov ključ u `.env`. Pri prvom
puštanju **Notifications kreće pre Payments-a**: dok ne napravi svoj red, poruke o uplatama nema ko da primi.
Redosled rada: zatvaranje grupe → zapis i ponovno izdavanje → spisak kašnjenja → mejlovi.

## Prepušteno izvođaču
Tačan tekst mejlova u stilu postojećih, nazivi klasa, učestalost pozadinske provere (predlog: 5 minuta).
