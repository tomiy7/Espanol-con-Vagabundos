using Microsoft.EntityFrameworkCore;
using PaymentsService.Application.Interfaces;

namespace PaymentsService.Infrastructure.Data;

public sealed class AuditTrail(PaymentDbContext db) : IAuditTrail
{
    private const int MaxDetailsLength = 500;

    public void Add(Guid actorUserId, string action, string entityType, Guid entityId, string? details = null) =>
        db.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details is { Length: > MaxDetailsLength } ? details[..MaxDetailsLength] : details,
            CreatedAt = DateTime.UtcNow
        });

    public Task<List<AuditEntryDto>> GetAsync(Guid? entityId, Guid? actorUserId, int take, CancellationToken cancellationToken)
    {
        var query = db.AuditEntries.AsNoTracking().AsQueryable();
        if (entityId.HasValue) query = query.Where(a => a.EntityId == entityId.Value);
        if (actorUserId.HasValue) query = query.Where(a => a.ActorUserId == actorUserId.Value);

        return query
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(take, 1, 200))
            .Select(a => new AuditEntryDto(a.Id, a.ActorUserId, a.Action, a.EntityType, a.EntityId, a.Details, a.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
