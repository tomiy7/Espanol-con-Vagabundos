using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Plans;

public sealed record ChangePlanKindCommand(Guid PlanId, Guid RequestingUserId, bool IsStaff, PlanKind Kind);

public sealed record ResolvePlanReviewCommand(Guid PlanId, Guid StaffUserId, string Resolution);

// Promena izbora posle potvrde grupe (ucenik za svoj plan ili osoblje) i zatvaranje
// pregleda (profesor zabelezi odluku: povracaj ili prenos).
public sealed class PlanCommands
{
    private readonly IPaymentPlanRepository _plans;
    private readonly IGroupScheduleRepository _schedules;
    private readonly IPlanPaymentQueries _planPayments;
    private readonly IPaymentRepository _payments;
    private readonly IAuditTrail _audit;
    private readonly ScheduleRules _rules;

    public PlanCommands(
        IPaymentPlanRepository plans,
        IGroupScheduleRepository schedules,
        IPlanPaymentQueries planPayments,
        IPaymentRepository payments,
        IAuditTrail audit,
        IOptions<ScheduleRules> rules)
    {
        _plans = plans;
        _schedules = schedules;
        _planPayments = planPayments;
        _payments = payments;
        _audit = audit;
        _rules = rules.Value;
    }

    public async Task Handle(ChangePlanKindCommand command, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetByIdAsync(command.PlanId);
        if (plan is null || (!command.IsStaff && plan.UserId != command.RequestingUserId))
            throw NotFoundException.Plan();

        var schedule = await _schedules.GetAsync(plan.GroupId, cancellationToken)
            ?? throw new PaymentsDomainException("First lesson date of the group is not known yet.");

        var payments = await _planPayments.GetByPlanAsync(plan.Id, cancellationToken);
        var previous = plan.Kind;
        foreach (var payment in plan.ChangeKind(command.Kind, payments, schedule.FirstLessonAt, _rules, DateTime.UtcNow))
            await _payments.AddAsync(payment);
        if (plan.Kind != previous)
            _audit.Add(command.RequestingUserId, "ChangePlanKind", "Plan", plan.Id, $"{previous} -> {plan.Kind}");

        cancellationToken.ThrowIfCancellationRequested();
        await _plans.SaveChangesAsync();
    }

    public async Task Handle(ResolvePlanReviewCommand command, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetByIdAsync(command.PlanId) ?? throw NotFoundException.Plan();

        plan.ResolveReview(command.StaffUserId, command.Resolution);
        _audit.Add(command.StaffUserId, "ResolveReview", "Plan", plan.Id, plan.ReviewResolution);

        cancellationToken.ThrowIfCancellationRequested();
        await _plans.SaveChangesAsync();
    }
}
