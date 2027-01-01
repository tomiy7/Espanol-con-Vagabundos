# Uplate: mejlovi, ponovno izdavanje, zapis, kašnjenja — plan

**Goal:** učenik dobija uplatnicu i podsetnik mejlom, a osoblje izdaje ratu ponovo, vidi ko kasni i ko je šta uradio.

**Spec:** `docs/superpowers/specs/2026-12-30-payment-mails-and-audit-design.md`

## Global Constraints
- Komentari u kodu na srpskom bez dijakritika, poruke grešaka na engleskom, `CancellationToken` u svakom novom handleru.
- Promena baze samo u Payments-u, migracija kroz EF. Ništa se ne komituje bez odobrenja.
- Događaj i oznaka „poslato“ su u istoj transakciji.

## Review Focus
- Dve instance ili dve provere u isto vreme ne šalju isti mejl dvaput.
- Uplata potvrđena ili poništena između događaja i slanja: mejl ne ide.
- Ponovno izdavanje posle promene načina plaćanja ne sme da napravi dug veći od cene plana.
- Bez ključa ili računa primaoca ništa ne sme da zaglavi red mejlova.
- Pri puštanju stare uplate ne dobijaju mejl, ali buduća druga rata dobija.

### Task 1: Groups, zatvaranje prazne grupe
`Group.CloseEmpty()`, `DissolveGroupCommand/Handler`, `POST /groups/{id}/dissolve`, `CANNOT_DISSOLVE`, audit `DissolveGroup`.

### Task 2: Payments, zapis i ponovno izdavanje
`IAuditTrail.Add(actor, action, entityType, entityId, details)` (snima se sa promenom) i `GetAsync`, `GET /payments/audit`;
`PaymentPlan.Reissue(...)`, `POST /payments/{id}/reissue`, `CANNOT_REISSUE`. Migracija `AddMailsAndAudit` (za taskove 2 i 4).

### Task 3: Payments, kašnjenja
`GET /payments/overdue`, `PlanFilter.OverdueAt` u bazi, `IUserDirectory` (Auth, najbolji pokušaj).

### Task 4: Payments, izbor uplata za mejl i outbox
`PaymentMailsHandler.Handle(ct)`, `IPaymentMailQueue`, `PaymentMailService`, `OutboxDispatcher`; događaji `PaymentSlipReady`,
`PaymentOverdue`; interna ruta sa servisnim ključem.

### Task 5: Notifications
`IPaymentSlipClient`, prilog u `EmailMessage`, šabloni `PaymentSlip` i `PaymentReminder`, dva handlera.

### Task 6: compose, vodič, ceo tok, revizija
