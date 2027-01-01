namespace GroupsService.Application.Interfaces;

// Phone: null kad korisnik nije uneo telefon.
public record UserContact(Guid UserId, string Email, string FullName, string? Phone = null);

// Groups servis ne cuva email/ime korisnika - to zivi u Auth servisu. Ovaj interfejs
// razdvaja "treba mi kontakt podatak korisnika" od KAKO se do njega dolazi (HTTP poziv
// ka Auth GET /admin/users/{id}, implementacija u Infrastructure/Clients).
public interface IUserDirectory
{
    Task<UserContact?> GetUserContactAsync(Guid userId, CancellationToken ct = default);

    // Da li korisnik postoji i ima ulogu profesora. Za razliku od kontakta (best-effort),
    // ovde kvar nije "ne": baca UserDirectoryUnavailableException, pa pozivalac nista ne upisuje.
    Task<bool> IsProfessorAsync(Guid userId, CancellationToken ct);
}

// Auth nije dao upotrebljiv odgovor (ne radi, los kljuc, nije podesen). API: 503.
public sealed class UserDirectoryUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
