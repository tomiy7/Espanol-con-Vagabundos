using PaymentsService.Domain.Entities;

namespace PaymentsService.Application.Interfaces;

// Uplate za koje treba poslati mejl, i upis poruke u outbox (snima se uz oznaku na uplati).
public interface IPaymentMailQueue
{
    // Neposlate uplatnice: prva rata odmah, druga kad joj je rok do dueBefore, a zamena vec
    // poslate uplatnice odmah.
    Task<List<Guid>> GetReadySlipsAsync(DateTime dueBefore, CancellationToken cancellationToken);

    // Neplacene uplate sa rokom pre dueBefore, kojima je uplatnica poslata pre sentBefore.
    Task<List<Guid>> GetOverdueAsync(DateTime dueBefore, DateTime sentBefore, CancellationToken cancellationToken);

    void EnqueueSlipReady(Payment payment, bool replaces);
    void EnqueueOverdue(Payment payment);

    // false = neko drugi je u medjuvremenu promenio uplatu (potvrda, drugi proces); nista nije snimljeno.
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}

// Da li uplatnica uopste moze da se napravi i preuzme (racun primaoca i servisni kljuc).
public interface ISlipAvailability
{
    bool Available { get; }
}

public sealed record UserContact(string FullName, string Email, string? Phone);

// Kontakti ucenika iz Auth-a. Najbolji pokusaj: ko nije nadjen ili Auth ne odgovara, nije u recniku.
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<Guid, UserContact>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
