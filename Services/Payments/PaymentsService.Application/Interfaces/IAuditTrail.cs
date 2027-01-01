namespace PaymentsService.Application.Interfaces;

public sealed record AuditEntryDto(
    Guid Id, Guid ActorUserId, string Action, string EntityType, Guid EntityId, string? Details, DateTime CreatedAt);

// Trag ko je sta uradio sa novcem. Za razliku od Groups-a, zapis se snima ZAJEDNO sa
// promenom: Add samo dodaje zapis, a snima ga SaveChanges poslovne promene (sve ili nista).
public interface IAuditTrail
{
    void Add(Guid actorUserId, string action, string entityType, Guid entityId, string? details = null);

    Task<List<AuditEntryDto>> GetAsync(Guid? entityId, Guid? actorUserId, int take, CancellationToken cancellationToken);
}
