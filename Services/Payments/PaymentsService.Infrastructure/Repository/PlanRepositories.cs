using Microsoft.EntityFrameworkCore;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Infrastructure.Data;

namespace PaymentsService.Infrastructure.Repository;

public class PaymentPlanRepository : RepositoryBase<PaymentPlan>, IPaymentPlanRepository
{
    private readonly PaymentDbContext _db;

    public PaymentPlanRepository(PaymentDbContext dbContext) : base(dbContext)
    {
        _db = dbContext;
    }

    public Task<List<PaymentPlan>> GetByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
        _db.PaymentPlans.Where(p => p.GroupId == groupId).ToListAsync(cancellationToken);

    public Task<List<PaymentPlan>> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken) =>
        _db.PaymentPlans.Where(p => p.EnrollmentId == enrollmentId).ToListAsync(cancellationToken);

    public Task<List<Guid>> GetAwaitingPriceIdsAsync(CancellationToken cancellationToken) =>
        _db.PaymentPlans.Where(p => p.Status == PlanStatus.AwaitingPrice)
            .OrderBy(p => p.CreatedAt).Select(p => p.Id).ToListAsync(cancellationToken);

    public void DiscardChanges() => _db.ChangeTracker.Clear();

    public Task<bool> UserHasActiveCoursePlanAsync(Guid userId, Guid courseId, CancellationToken cancellationToken) =>
        _db.PaymentPlans.AnyAsync(p => p.UserId == userId && p.CourseId == courseId && p.Status != PlanStatus.Cancelled,
            cancellationToken);

    public Task<bool> UserPaidForEbookAsync(Guid userId, Guid courseId, CancellationToken cancellationToken) =>
        _db.Payments.AnyAsync(p => p.UserId == userId && p.CourseId == courseId && p.Status == PaymentStatus.Completed
            && (p.ProductType == ProductType.Ebook
                || _db.PaymentPlans.Any(plan => plan.Id == p.PlanId && plan.Status != PlanStatus.Cancelled)), cancellationToken);

    public Task<List<PaymentPlan>> SearchAsync(PlanFilter filter, CancellationToken cancellationToken)
    {
        var query = _db.PaymentPlans.AsNoTracking().AsQueryable();
        if (filter.Status is { } status) query = query.Where(p => p.Status == status);
        if (filter.CourseId is { } courseId) query = query.Where(p => p.CourseId == courseId);
        if (filter.GroupId is { } groupId) query = query.Where(p => p.GroupId == groupId);
        if (filter.NeedsReview is { } needsReview) query = query.Where(p => p.NeedsReview == needsReview);
        if (filter.UserId is { } userId) query = query.Where(p => p.UserId == userId);
        if (filter.OverdueAt is { } now)
            query = query.Where(p => _db.Payments.Any(x =>
                x.PlanId == p.Id && x.Status == PaymentStatus.Pending && x.DueAt < now));
        return query.OrderByDescending(p => p.CreatedAt).Take(Math.Clamp(filter.Take, 1, 500)).ToListAsync(cancellationToken);
    }
}

public class GroupScheduleRepository : IGroupScheduleRepository
{
    private readonly PaymentDbContext _db;

    public GroupScheduleRepository(PaymentDbContext db)
    {
        _db = db;
    }

    public Task<GroupSchedule?> GetAsync(Guid groupId, CancellationToken cancellationToken) =>
        _db.GroupSchedules.FirstOrDefaultAsync(s => s.GroupId == groupId, cancellationToken);

    public async Task AddAsync(GroupSchedule schedule, CancellationToken cancellationToken) =>
        await _db.GroupSchedules.AddAsync(schedule, cancellationToken);
}
