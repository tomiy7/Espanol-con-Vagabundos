# Bagovi za backend (iz `QA_REPORT.md`)

Frontend deo je popravljen; ovo mora na serveru. Testovi za proveru su u `tests/`, pokretanje je u `tests/README.md`.

## 1. BUG-22: tuđe uplate i iznos (pre puštanja)

`Services/Payments/PaymentsService.API/Controllers/PaymentsController.cs`

- **`GET /payments/{id}`:** svaki prijavljen korisnik može da pročita tuđu uplatu. Ako nije vlasnik ni osoblje (admin, profesor), vratiti `404 PAYMENT_NOT_FOUND`.
- **`POST /payments/{id}/cancel`:** svaki prijavljen korisnik može da otkaže tuđu uplatu. Dozvoliti samo vlasniku i adminu, ostalima `404`. U `CancelPaymentCommand` dodati ID korisnika i da li je admin, a proveru uraditi u `CancelPaymentHandler` pre `payment.Cancel()`.
- **`POST /payments`:** iznos i valuta stižu od klijenta, pa može da se napravi uplatnica na 1 RSD. Cenu pročitati iz Courses servisa po `courseId`, a `amount` i `currency` iz zahteva ignorisati. Kad to bude gotovo, javiti frontendu da ih izbaci (`frontend/src/lib/api/payments.ts`).

Provera: `npx playwright test -g "BUG-22" --project=chromium`

Usput: `ReceiverAccount` u `CreatePaymentHandler.cs` je i dalje `TVOJ-RACUN-PAUSALNE-FIRME`. Pre prve prave uplate upisati pravi račun.

## 2. BUG-04: velika i mala slova u mejlu

`Services/Auth/AuthService.API/Repositories/UserRepository.cs`

`EmailExistsAsync` poredi mejl bez obzira na velika i mala slova, a `GetUserByEmailAsync` i `GetByIdentifierAsync` ne:

```csharp
public async Task<User?> GetUserByEmailAsync(string email) =>
    await _dbContext.Users.FirstOrDefaultAsync(x => x.Email.ToLower() == email.ToLower());

public async Task<User?> GetByIdentifierAsync(string identifier) =>
    await _dbContext.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == identifier.ToLower() || u.Username == identifier);
```

Frontend sada nov mejl šalje malim slovima, a pri prijavi proba i varijantu malim slovima. Kad ovo bude na serveru, `emailVariants` u `frontend/src/lib/auth/email.ts` može da se obriše.

## 3. BUG-03: ime i prezime preko 50 karaktera daju 500

`Services/Auth/AuthService.API/DTOs/RegisterRequestDto.cs`: na `FirstName` i `LastName` dodati `[MaxLength(50)]`, da API vrati 400. Forma to već proverava.

## 4. BUG-20: lozinka duža od 72 bajta

bcrypt proverava samo prva 72 bajta. U `RegisterRequestDto` i `ResetPasswordRequestDto` odbiti lozinku za koju je `Encoding.UTF8.GetByteCount(password) > 72`. Nije dovoljan `[MaxLength(72)]`, jer slova sa kvačicom zauzimaju dva bajta. Forma to već proverava.
