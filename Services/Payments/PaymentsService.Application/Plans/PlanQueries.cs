using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Plans;

public sealed record PaymentDto(
    Guid Id,
    Guid UserId,
    Guid? CourseId,
    string ProductType,
    decimal Amount,
    string Currency,
    string ReferenceNumber,
    string Status,
    Guid? PlanId,
    Guid? EnrollmentId,
    int? InstallmentNumber,
    DateTime? DueAt,
    bool IsOverdue,
    DateTime CreatedAt,
    DateTime? ConfirmedAt)
{
    public static PaymentDto From(Payment p, DateTime now) => new(
        p.Id, p.UserId, p.CourseId, p.ProductType.ToString(), p.Amount.Amount, p.Amount.Currency,
        p.ReferenceNumber, p.Status.ToString(), p.PlanId, p.EnrollmentId, p.InstallmentNumber, p.DueAt,
        p.IsOverdue(now), p.CreatedAt, p.ConfirmedAt);
}

public sealed record PlanDto(
    Guid Id,
    Guid EnrollmentId,
    Guid GroupId,
    Guid UserId,
    Guid CourseId,
    string EnrollmentType,
    string Kind,
    string Status,
    string? Currency,
    decimal? ListPrice,
    decimal Discount,
    decimal? Total,
    decimal Paid,
    bool HasOverdue,
    bool NeedsReview,
    string? ReviewReason,
    string? ReviewResolution,
    DateTime CreatedAt,
    DateTime? IssuedAt,
    DateTime? CancelledAt,
    List<PaymentDto> Payments);

public sealed record GetPaymentByIdQuery(Guid PaymentId, Guid RequestingUserId, bool IsStaff);

// Citanje uplata i planova. Ucenik vidi samo svoje; osoblje sve.
public sealed class PlanQueries
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentPlanRepository _plans;
    private readonly IPlanPaymentQueries _planPayments;

    public PlanQueries(IPaymentRepository payments, IPaymentPlanRepository plans, IPlanPaymentQueries planPayments)
    {
        _payments = payments;
        _plans = plans;
        _planPayments = planPayments;
    }

    // Pravo na e-knjigu ne istice sa pristupom lekcijama: vredi dok je uplata vazeca.
    public Task<bool> HasEbookAccess(Guid userId, Guid courseId, CancellationToken cancellationToken) =>
        _plans.UserPaidForEbookAsync(userId, courseId, cancellationToken);

    public async Task<List<PaymentDto>> MyPayments(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = DateTime.UtcNow;
        return (await _payments.GetByUserIdAsync(userId))
            .OrderByDescending(p => p.CreatedAt)
            .ThenBy(p => p.InstallmentNumber)
            .Select(p => PaymentDto.From(p, now))
            .ToList();
    }

    public async Task<PaymentDto?> PaymentById(GetPaymentByIdQuery query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var payment = await _payments.GetByIdAsync(query.PaymentId);
        if (payment is null || (!query.IsStaff && payment.UserId != query.RequestingUserId))
            return null;
        return PaymentDto.From(payment, DateTime.UtcNow);
    }

    // Uplata za uplatnicu (vlasnik ili osoblje) i svrha uplate; tudja = null (404).
    // Uplatnica postoji samo za neplacenu uplatu, da se ista ne bi platila dvaput.
    public async Task<(Payment Payment, string Purpose)?> ForSlip(GetPaymentByIdQuery query, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(query.PaymentId);
        if (payment is null || (!query.IsStaff && payment.UserId != query.RequestingUserId))
            return null;

        if (payment.Status != PaymentStatus.Pending)
            throw new PaymentsDomainException("Only unpaid payments have a payment slip.");

        cancellationToken.ThrowIfCancellationRequested();
        var kind = payment.PlanId is { } planId ? (await _plans.GetByIdAsync(planId))?.Kind : null;
        return (payment, SlipPurpose.For(payment, kind));
    }

    // Planovi ucenika (i oni koji jos cekaju cenu, pa nemaju uplate).
    public async Task<List<PlanDto>> MyPlans(Guid userId, CancellationToken cancellationToken)
    {
        var plans = await _plans.SearchAsync(new PlanFilter(UserId: userId, Take: 500), cancellationToken);
        return await ToDtos(plans, cancellationToken);
    }

    public async Task<List<PlanDto>> Search(PlanFilter filter, CancellationToken cancellationToken) =>
        await ToDtos(await _plans.SearchAsync(filter, cancellationToken), cancellationToken);

    private async Task<List<PlanDto>> ToDtos(List<PaymentPlan> plans, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var payments = (await _planPayments.GetByPlansAsync(plans.Select(p => p.Id).ToList(), cancellationToken))
            .GroupBy(p => p.PlanId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.InstallmentNumber).ThenBy(p => p.CreatedAt).ToList());

        var result = new List<PlanDto>();
        foreach (var plan in plans)
        {
            var own = payments.GetValueOrDefault(plan.Id) ?? [];
            var hasOverdue = own.Any(p => p.IsOverdue(now));
            result.Add(new PlanDto(
                plan.Id, plan.EnrollmentId, plan.GroupId, plan.UserId, plan.CourseId, plan.EnrollmentType,
                plan.Kind.ToString(), plan.Status.ToString(), plan.Currency, plan.ListPrice, plan.Discount, plan.Total,
                own.Where(p => p.IsCompleted).Sum(p => p.Amount.Amount), hasOverdue,
                plan.NeedsReview, plan.ReviewReason, plan.ReviewResolution,
                plan.CreatedAt, plan.IssuedAt, plan.CancelledAt,
                own.Select(p => PaymentDto.From(p, now)).ToList()));
        }
        return result;
    }
}
