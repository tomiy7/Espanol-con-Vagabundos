namespace Messaging.Contracts;

// Dogadjaji koje objavljuje Auth (preko outbox-a). Nose mejl i ime primaoca, pa
// Notifications ne mora da zove Auth da bi poslao mejl.
// Token je jednokratan i kratko traje; Auth cuva samo njegov hash, a ovde putuje
// u cistom obliku jer ide u link u mejlu. Ugovori se menjaju samo dodavanjem polja.

// Posle registracije ili zahteva "posalji ponovo": mejl sa linkom za potvrdu adrese.
public sealed record EmailConfirmationRequested(
    Guid UserId, string Email, string FirstName, string Token, DateTime ExpiresAt) : IntegrationEvent;

// "Zaboravljena lozinka": mejl sa linkom za postavljanje nove lozinke.
public sealed record PasswordResetRequested(
    Guid UserId, string Email, string FirstName, string Token, DateTime ExpiresAt) : IntegrationEvent;
