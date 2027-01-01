using Messaging;
using Messaging.Contracts;
using PaymentsService.Application.Plans;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Infrastructure.Messaging;

// Prevode dogadjaje Groups-a u komande Application sloja. Izuzetak (npr. konflikt pri
// snimanju) znaci "nije obradjeno": potrosac ponavlja poruku u novom scope-u.
public sealed class GroupConfirmedConsumer(GroupEventHandlers handlers) : IIntegrationEventHandler<GroupConfirmed>
{
    public Task HandleAsync(GroupConfirmed e, CancellationToken cancellationToken) =>
        handlers.Handle(new RegisterConfirmedMembersCommand(
            e.GroupId, e.CourseId, e.GroupType, e.FirstLessonAt, e.OccurredAt,
            e.Members.Select(GroupsMembers.ToConfirmed).ToList()), cancellationToken);
}

public sealed class MemberJoinedConfirmedGroupConsumer(GroupEventHandlers handlers)
    : IIntegrationEventHandler<MemberJoinedConfirmedGroup>
{
    public Task HandleAsync(MemberJoinedConfirmedGroup e, CancellationToken cancellationToken) =>
        handlers.Handle(new RegisterConfirmedMembersCommand(
            e.GroupId, e.CourseId, e.GroupType, e.FirstLessonAt, e.OccurredAt,
            [GroupsMembers.ToConfirmed(e.Member)]), cancellationToken);
}

public sealed class FirstLessonRescheduledConsumer(GroupEventHandlers handlers)
    : IIntegrationEventHandler<FirstLessonRescheduled>
{
    public Task HandleAsync(FirstLessonRescheduled e, CancellationToken cancellationToken) =>
        handlers.Handle(new RescheduleGroupCommand(e.GroupId, e.CourseId, e.NewFirstLessonAt, e.OccurredAt), cancellationToken);
}

public sealed class MemberMovedConsumer(GroupEventHandlers handlers) : IIntegrationEventHandler<MemberMoved>
{
    public Task HandleAsync(MemberMoved e, CancellationToken cancellationToken) =>
        handlers.Handle(new MoveMemberCommand(
            e.FromGroupId, e.ToGroupId, e.CourseId, e.FirstLessonAt, e.OccurredAt,
            GroupsMembers.ToConfirmed(new GroupMemberInfo(e.EnrollmentId, e.UserId)
            {
                PaymentPlan = e.PaymentPlan, EnrolledAt = e.EnrolledAt
            })), cancellationToken);
}

public sealed class PaymentPlanChosenConsumer(GroupEventHandlers handlers) : IIntegrationEventHandler<PaymentPlanChosen>
{
    public Task HandleAsync(PaymentPlanChosen e, CancellationToken cancellationToken) =>
        handlers.Handle(new ApplyPaymentChoiceCommand(e.EnrollmentId, GroupsMembers.ToConfirmed(
            new GroupMemberInfo(e.EnrollmentId, e.UserId) { PaymentPlan = e.PaymentPlan }).Kind), cancellationToken);
}

public sealed class EnrollmentCancelledConsumer(GroupEventHandlers handlers) : IIntegrationEventHandler<EnrollmentCancelled>
{
    public Task HandleAsync(EnrollmentCancelled e, CancellationToken cancellationToken) =>
        handlers.Handle(new CancelPlansCommand(e.EnrollmentId, null, "Enrollment cancelled"), cancellationToken);
}

public sealed class GroupDissolvedConsumer(GroupEventHandlers handlers) : IIntegrationEventHandler<GroupDissolved>
{
    public Task HandleAsync(GroupDissolved e, CancellationToken cancellationToken) =>
        handlers.Handle(new CancelPlansCommand(null, e.GroupId, "Group dissolved"), cancellationToken);
}

internal static class GroupsMembers
{
    // Nepoznata vrednost (stariji Groups bez izbora) znaci odjednom.
    public static ConfirmedMember ToConfirmed(GroupMemberInfo m) =>
        new(m.EnrollmentId, m.UserId,
            Enum.TryParse<PlanKind>(m.PaymentPlan, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : PlanKind.Full,
            m.EnrolledAt);
}
