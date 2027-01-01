using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Plans;

// Clan potvrdjene grupe (iz dogadjaja Groups-a): upis, korisnik i izbor placanja.
public sealed record ConfirmedMember(Guid EnrollmentId, Guid UserId, PlanKind Kind, DateTime? EnrolledAt);

public sealed record RegisterConfirmedMembersCommand(
    Guid GroupId, Guid CourseId, string GroupType, DateTime FirstLessonAt, DateTime OccurredAt,
    IReadOnlyList<ConfirmedMember> Members);

public sealed record RescheduleGroupCommand(Guid GroupId, Guid CourseId, DateTime FirstLessonAt, DateTime OccurredAt);

// FirstLessonAt je null dok nova grupa nije potvrdjena.
public sealed record MoveMemberCommand(
    Guid FromGroupId, Guid ToGroupId, Guid CourseId, DateTime? FirstLessonAt, DateTime OccurredAt, ConfirmedMember Member);

public sealed record ApplyPaymentChoiceCommand(Guid EnrollmentId, PlanKind Kind);

public sealed record CancelPlansCommand(Guid? EnrollmentId, Guid? GroupId, string Reason);

// Obrada dogadjaja Groups-a. Ovde nema mreznih poziva: upisuju se samo cinjenice (datum
// prvog casa, planovi koji cekaju cenu), a uplate izdaje PlanIssuer kad dobije cenu.
// Tako ni neunete cene ni pad Courses-a ne salju poruke u .dead red.
public sealed class GroupEventHandlers
{
    private readonly IPaymentPlanRepository _plans;
    private readonly IGroupScheduleRepository _schedules;
    private readonly IPlanPaymentQueries _payments;
    private readonly IPaymentRepository _newPayments;
    private readonly IPlanIssuerSignal _issuer;
    private readonly ScheduleRules _rules;
    private readonly ILogger<GroupEventHandlers> _logger;

    public GroupEventHandlers(
        IPaymentPlanRepository plans,
        IGroupScheduleRepository schedules,
        IPlanPaymentQueries payments,
        IPaymentRepository newPayments,
        IPlanIssuerSignal issuer,
        IOptions<ScheduleRules> rules,
        ILogger<GroupEventHandlers> logger)
    {
        _plans = plans;
        _schedules = schedules;
        _payments = payments;
        _newPayments = newPayments;
        _issuer = issuer;
        _rules = rules.Value;
        _logger = logger;
    }

    // GroupConfirmed i MemberJoinedConfirmedGroup. Ponovljena poruka ne pravi drugi plan, a ni
    // clan koji vec ima aktivan plan (premesten iz druge potvrdjene grupe) ne dobija jos jedan.
    // Plan nastaje u trenutku potvrde, i kad poruka zakasni.
    // Izbor placanja postojeceg plana se ovde ne dira: Groups ne zna ako je menjan u Payments-u.
    public async Task Handle(RegisterConfirmedMembersCommand command, CancellationToken cancellationToken)
    {
        await ApplySchedule(command.GroupId, command.CourseId, command.FirstLessonAt, command.OccurredAt, cancellationToken);

        var created = 0;
        foreach (var member in command.Members)
        {
            var plans = await _plans.GetByEnrollmentAsync(member.EnrollmentId, cancellationToken);
            if (plans.Any(p => p.Status != PlanStatus.Cancelled || p.GroupId == command.GroupId))
                continue;

            await _plans.AddAsync(PaymentPlan.Create(
                member.EnrollmentId, command.GroupId, member.UserId, command.CourseId,
                command.GroupType, member.Kind, UtcDates.AsUtc(command.OccurredAt), EnrolledAt(member)));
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

    // MemberMoved: plan ide sa ucenikom. Redosled u odnosu na GroupConfirmed nove grupe nije
    // bitan, a ponovljena poruka ne menja nista.
    public async Task Handle(MoveMemberCommand command, CancellationToken cancellationToken)
    {
        var schedule = command.FirstLessonAt is { } firstLessonAt
            ? await ApplySchedule(command.ToGroupId, command.CourseId, firstLessonAt, command.OccurredAt, cancellationToken)
            : await _schedules.GetAsync(command.ToGroupId, cancellationToken);

        var plans = await _plans.GetByEnrollmentAsync(command.Member.EnrollmentId, cancellationToken);
        var plan = plans.FirstOrDefault(p => p.Status != PlanStatus.Cancelled);

        if (plan is null)
        {
            // Dosao iz nepotvrdjene grupe, pa plan jos nije postojao. Otkazan upis se ne vraca.
            if (plans.Count == 0 && command.FirstLessonAt is not null)
                await _plans.AddAsync(PaymentPlan.Create(
                    command.Member.EnrollmentId, command.ToGroupId, command.Member.UserId, command.CourseId,
                    OpenGroupType, command.Member.Kind, UtcDates.AsUtc(command.OccurredAt), EnrolledAt(command.Member)));
        }
        else if (plan.GroupId == command.FromGroupId || plan.GroupId == command.ToGroupId)
        {
            plan.MoveToGroup(command.ToGroupId);

            // Nova grupa jos nema datum: rokovi ostaju dok se ne potvrdi (vidi ApplySchedule).
            if (schedule is not null)
                plan.Reschedule(await _payments.GetByPlanAsync(plan.Id, cancellationToken), schedule.FirstLessonAt, _rules);
        }
        else
        {
            _logger.LogWarning("Plan {PlanId} is in group {GroupId}, move from {FromGroupId} to {ToGroupId} was ignored",
                plan.Id, plan.GroupId, command.FromGroupId, command.ToGroupId);
        }

        await _plans.SaveChangesAsync();
        _issuer.Notify();
    }

    private static DateTime? EnrolledAt(ConfirmedMember member) =>
        member.EnrolledAt is { } at ? UtcDates.AsUtc(at) : null;

    // Clan se premesta samo izmedju otvorenih grupa (Groups: tip Group).
    private const string OpenGroupType = "Group";

    // PaymentPlanChosen: izbor iz Groups-a dok grupa nije potvrdjena. Plan tada postoji samo
    // ako je ucenik premesten iz potvrdjene grupe; inace izbor stize uz GroupConfirmed.
    public async Task Handle(ApplyPaymentChoiceCommand command, CancellationToken cancellationToken)
    {
        var plan = (await _plans.GetByEnrollmentAsync(command.EnrollmentId, cancellationToken))
            .FirstOrDefault(p => p.Status != PlanStatus.Cancelled);
        if (plan is null || plan.Kind == command.Kind)
            return;

        var payments = await _payments.GetByPlanAsync(plan.Id, cancellationToken);
        if (payments.Any(p => p.Status == PaymentStatus.Completed) || payments.Count >= _rules.MaxPaymentsPerPlan)
        {
            _logger.LogInformation("Plan {PlanId} keeps {Kind}: it is partly paid or was changed too many times", plan.Id, plan.Kind);
            return;
        }

        // Nova grupa jos nema datum: do njene potvrde vazi rok dosadasnje uplatnice.
        var firstLessonAt = (await _schedules.GetAsync(plan.GroupId, cancellationToken))?.FirstLessonAt
            ?? payments.FirstOrDefault(p => p.Status == PaymentStatus.Pending && p.InstallmentNumber == 1)
                ?.DueAt?.AddDays(_rules.DaysBeforeFirstLesson)
            ?? DateTime.UtcNow;

        foreach (var payment in plan.ChangeKind(command.Kind, payments, firstLessonAt, _rules, DateTime.UtcNow))
            await _newPayments.AddAsync(payment);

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
    // Rokovi se racunaju ponovo i kad grupa prvi put dobije datum, jer u njoj moze da bude
    // premestenih planova koji jos imaju rokove po staroj grupi.
    private async Task<GroupSchedule> ApplySchedule(
        Guid groupId, Guid courseId, DateTime firstLessonAt, DateTime occurredAt, CancellationToken cancellationToken)
    {
        var firstLesson = AsUtc(firstLessonAt);
        var asOf = AsUtc(occurredAt);

        var schedule = await _schedules.GetAsync(groupId, cancellationToken);
        if (schedule is null)
        {
            schedule = GroupSchedule.Create(groupId, courseId, firstLesson, asOf);
            await _schedules.AddAsync(schedule, cancellationToken);
        }
        else if (!schedule.Apply(firstLesson, asOf))
        {
            return schedule;
        }

        foreach (var plan in await _plans.GetByGroupAsync(groupId, cancellationToken))
            plan.Reschedule(await _payments.GetByPlanAsync(plan.Id, cancellationToken), schedule.FirstLessonAt, _rules);

        return schedule;
    }

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
}
