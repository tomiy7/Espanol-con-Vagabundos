using Microsoft.EntityFrameworkCore;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Infrastructure.Data;

namespace PaymentsService.Infrastructure.Repository;

public class PaymentRepository : RepositoryBase<Payment>, IPaymentRepository, IPlanPaymentQueries
{
    private readonly PaymentDbContext _db;

    public PaymentRepository(PaymentDbContext dbContext) : base(dbContext)
    {
        _db = dbContext;
    }

    public Task<List<Payment>> GetPendingAsync(CancellationToken cancellationToken) =>
        _db.Payments.AsNoTracking().Where(p => p.Status == PaymentStatus.Pending).ToListAsync(cancellationToken);

    public async Task<List<Payment>> GetByUserIdAsync(Guid userId) =>
        await _db.Payments.Where(p => p.UserId == userId).ToListAsync();

    public Task<List<Payment>> GetByCourseIdAsync(Guid courseId, CancellationToken cancellationToken) =>
        _db.Payments.AsNoTracking().Where(p => p.CourseId == courseId).ToListAsync(cancellationToken);

    public async Task<Payment?> GetActivePendingAsync(Guid userId, Guid? courseId, ProductType productType) =>
        await _db.Payments.FirstOrDefaultAsync(p =>
            p.UserId == userId &&
            p.CourseId == courseId &&
            p.ProductType == productType &&
            p.Status == PaymentStatus.Pending);

    public Task<List<Payment>> GetByPlanAsync(Guid planId, CancellationToken cancellationToken) =>
        _db.Payments.Where(p => p.PlanId == planId).ToListAsync(cancellationToken);

    public Task<List<Payment>> GetByPlansAsync(IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken) =>
        _db.Payments.Where(p => p.PlanId != null && planIds.Contains(p.PlanId.Value)).ToListAsync(cancellationToken);
}
