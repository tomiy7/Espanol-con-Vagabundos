using Microsoft.EntityFrameworkCore;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Promotions;
using PaymentsService.Infrastructure.Data;

namespace PaymentsService.Infrastructure.Repository;

public sealed class PromotionRepository(PaymentDbContext db) : IPromotionRepository
{
    public Task<List<Promotion>> GetAllAsync(CancellationToken cancellationToken) =>
        db.Promotions.AsNoTracking().OrderByDescending(p => p.StartsAt).ToListAsync(cancellationToken);

    public Task<Promotion?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Promotions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void Add(Promotion promotion) => db.Promotions.Add(promotion);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
