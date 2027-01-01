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

    public Task<List<OverduePayment>> GetOverdueAsync(
        DateTime now, Guid? courseId, Guid? groupId, CancellationToken cancellationToken)
    {
        var query = from payment in _db.Payments.AsNoTracking()
            join plan in _db.PaymentPlans on payment.PlanId equals plan.Id
            where payment.Status == PaymentStatus.Pending && payment.DueAt < now
            select new { payment, plan.GroupId };
        if (courseId is { } course) query = query.Where(x => x.payment.CourseId == course);
        if (groupId is { } group) query = query.Where(x => x.GroupId == group);
        return query.OrderBy(x => x.payment.DueAt)
            .Select(x => new OverduePayment(x.payment, x.GroupId)).ToListAsync(cancellationToken);
    }

    public Task<Guid?> GetPlanIdAsync(Guid paymentId, CancellationToken cancellationToken) =>
        _db.Payments.AsNoTracking().Where(p => p.Id == paymentId).Select(p => p.PlanId).FirstOrDefaultAsync(cancellationToken);

    public Task<List<Payment>> GetByPlanAsync(Guid planId, CancellationToken cancellationToken) =>
        _db.Payments.Where(p => p.PlanId == planId).ToListAsync(cancellationToken);

    public Task<List<Payment>> GetByPlansAsync(IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken) =>
        _db.Payments.Where(p => p.PlanId != null && planIds.Contains(p.PlanId.Value)).ToListAsync(cancellationToken);
}
