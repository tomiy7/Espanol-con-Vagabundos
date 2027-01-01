using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Interfaces;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Interfaces;

public interface IPaymentPlanRepository : IAsyncRepository<PaymentPlan>
{
    Task<List<PaymentPlan>> GetByGroupAsync(Guid groupId, CancellationToken cancellationToken);
    Task<List<PaymentPlan>> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken);
    Task<List<Guid>> GetAwaitingPriceIdsAsync(CancellationToken cancellationToken);
    // Odbacuje neusnimljene izmene (posle greske), da ne odu sa sledecim snimanjem.
    void DiscardChanges();
    Task<bool> UserHasActiveCoursePlanAsync(Guid userId, Guid courseId, CancellationToken cancellationToken);
    Task<List<PaymentPlan>> SearchAsync(PlanFilter filter, CancellationToken cancellationToken);
}

// Filter za listu planova u admin panelu (sve opciono). OverdueAt: samo planovi koji u tom
// trenutku imaju zakasnelu uplatu.
public sealed record PlanFilter(
    PlanStatus? Status = null, Guid? CourseId = null, Guid? GroupId = null, bool? NeedsReview = null,
    Guid? UserId = null, int Take = 200, DateTime? OverdueAt = null);

public interface IGroupScheduleRepository
{
    Task<GroupSchedule?> GetAsync(Guid groupId, CancellationToken cancellationToken);
    Task AddAsync(GroupSchedule schedule, CancellationToken cancellationToken);
}

// Zakasnela uplata i grupa njenog plana.
public sealed record OverduePayment(Payment Payment, Guid GroupId);

public interface IPlanPaymentQueries
{
    // Sve neplacene uplate kursa sa rokom pre now, najstariji rok prvi.
    Task<List<OverduePayment>> GetOverdueAsync(DateTime now, Guid? courseId, Guid? groupId, CancellationToken cancellationToken);
    Task<List<Payment>> GetByPlanAsync(Guid planId, CancellationToken cancellationToken);
    Task<List<Payment>> GetByPlansAsync(IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken);
}

// Cene kursa iz Courses-a (GET /courses/{id}/pricing). null = kurs ne postoji.
// Kvar mreze ili servisa baca CoursePricingUnavailableException.
public interface ICoursePricing
{
    Task<CoursePrices?> GetAsync(Guid courseId, CancellationToken cancellationToken);
}

public sealed record CoursePrices(string Currency, decimal? Individual, decimal? Pair, decimal? Group, decimal? Ebook)
{
    // Cena po tipu upisa (null = osoblje jos nije unelo cenu).
    public decimal? ForEnrollmentType(string enrollmentType) => enrollmentType switch
    {
        "Individual" => Individual,
        "Pair" => Pair,
        "Group" => Group,
        _ => null
    };
}

public sealed class CoursePricingUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

// Budi izdavaca uplatnica (pozadinski servis) cim se pojavi plan koji ceka cenu.
public interface IPlanIssuerSignal
{
    void Notify();
}
