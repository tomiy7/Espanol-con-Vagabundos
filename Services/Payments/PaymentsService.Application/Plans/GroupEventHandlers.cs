using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Plans;

// Clan potvrdjene grupe (iz dogadjaja Groups-a): upis, korisnik i izbor placanja.
public sealed record ConfirmedMember(Guid EnrollmentId, Guid UserId, PlanKind Kind);

public sealed record RegisterConfirmedMembersCommand(
    Guid GroupId, Guid CourseId, string GroupType, DateTime FirstLessonAt, DateTime OccurredAt,
    IReadOnlyList<ConfirmedMember> Members);

public sealed record RescheduleGroupCommand(Guid GroupId, Guid CourseId, DateTime FirstLessonAt, DateTime OccurredAt);

public sealed record CancelPlansCommand(Guid? EnrollmentId, Guid? GroupId, string Reason);

// Obrada dogadjaja Groups-a. Ovde nema mreznih poziva: upisuju se samo cinjenice (datum
// prvog casa, planovi koji cekaju cenu), a uplate izdaje PlanIssuer kad dobije cenu.
// Tako ni neunete cene ni pad Courses-a ne salju poruke u .dead red.
public sealed class GroupEventHandlers
{
    private readonly IPaymentPlanRepository _plans;
    private readonly IGroupScheduleRepository _schedules;
    private readonly IPlanPaymentQueries _payments;
    private readonly IPlanIssuerSignal _issuer;
    private readonly ScheduleRules _rules;
    private readonly ILogger<GroupEventHandlers> _logger;

    public GroupEventHandlers(
        IPaymentPlanRepository plans,
        IGroupScheduleRepository schedules,
        IPlanPaymentQueries payments,
        IPlanIssuerSignal issuer,
        IOptions<ScheduleRules> rules,
        ILogger<GroupEventHandlers> logger)
    {
        _plans = plans;
        _schedules = schedules;
        _payments = payments;
        _issuer = issuer;
        _rules = rules.Value;
        _logger = logger;
    }

    // GroupConfirmed i MemberJoinedConfirmedGroup. Ponovljena poruka ne pravi drugi plan.
    public async Task Handle(RegisterConfirmedMembersCommand command, CancellationToken cancellationToken)
    {
        await ApplySchedule(command.GroupId, command.CourseId, command.FirstLessonAt, command.OccurredAt, cancellationToken);

        var created = 0;
        foreach (var member in command.Members)
        {
            if (await _plans.GetAsync(member.EnrollmentId, command.GroupId, cancellationToken) is not null)
                continue;

            await _plans.AddAsync(PaymentPlan.Create(
                member.EnrollmentId, command.GroupId, member.UserId, command.CourseId,
                command.GroupType, member.Kind, DateTime.UtcNow));
            created++;
        }

        await _plans.SaveChangesAsync();
        if (created > 0)
        {
            _logger.LogInformation("Registered {Count} payment plan(s) for group {GroupId}", created, command.GroupId);
            _issuer.Notify();
        }
    }

    // FirstLessonRescheduled: noviji datum pomera rokove neplacenih uplata.
    public async Task Handle(RescheduleGroupCommand command, CancellationToken cancellationToken)
    {
        await ApplySchedule(command.GroupId, command.CourseId, command.FirstLessonAt, command.OccurredAt, cancellationToken);
        await _plans.SaveChangesAsync();
    }

    // EnrollmentCancelled (po upisu) i GroupDissolved (po grupi).
    public async Task Handle(CancelPlansCommand command, CancellationToken cancellationToken)
    {
        var plans = command.GroupId is { } groupId
            ? await _plans.GetByGroupAsync(groupId, cancellationToken)
            : await _plans.GetByEnrollmentAsync(command.EnrollmentId!.Value, cancellationToken);

        foreach (var plan in plans.Where(p => p.Status != PlanStatus.Cancelled))
        {
            var payments = await _payments.GetByPlanAsync(plan.Id, cancellationToken);
            plan.Cancel(payments, command.Reason, DateTime.UtcNow);
            if (plan.NeedsReview)
                _logger.LogWarning("Plan {PlanId} was cancelled after a payment; professors decide refund or transfer", plan.Id);
        }

        await _plans.SaveChangesAsync();
    }

    // Datum prvog casa se cuva po grupi; stariji dogadjaj ne moze da vrati stari datum.
    private async Task ApplySchedule(
        Guid groupId, Guid courseId, DateTime firstLessonAt, DateTime occurredAt, CancellationToken cancellationToken)
    {
        var firstLesson = AsUtc(firstLessonAt);
        var asOf = AsUtc(occurredAt);

        var schedule = await _schedules.GetAsync(groupId, cancellationToken);
        if (schedule is null)
        {
            await _schedules.AddAsync(GroupSchedule.Create(groupId, courseId, firstLesson, asOf), cancellationToken);
            return;
        }

        if (!schedule.Apply(firstLesson, asOf))
            return;

        foreach (var plan in await _plans.GetByGroupAsync(groupId, cancellationToken))
            plan.Reschedule(await _payments.GetByPlanAsync(plan.Id, cancellationToken), schedule.FirstLessonAt, _rules);
    }

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
}
