using Messaging.Contracts;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Flows;

// Ucenik premesten u drugu grupu istog kursa: uvek najvise jedan aktivan plan, placeno
// ostaje placeno, a rokovi neplacenog prate novu grupu.
public class MemberMovedTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private static readonly DateTime Later = FirstLesson.AddDays(14);

    private static MemberMoved Moved(GroupMemberInfo member, Guid course, Guid from, Guid to, DateTime? firstLesson) =>
        new(member.EnrollmentId, member.UserId, course, from, to, member.PaymentPlan, firstLesson, []);

    private PaymentPlan PlanOf(GroupMemberInfo member) => Assert.Single(Plans(), p => p.EnrollmentId == member.EnrollmentId);

    private void AssertDue(GroupMemberInfo member, DateTime firstLesson)
    {
        var due = Assert.Single(PaymentsOf(member.UserId), p => p.Status == PaymentStatus.Pending).DueAt!.Value;
        Assert.Equal(firstLesson.AddDays(-3), due, TimeSpan.FromSeconds(1));
    }

    // Clan sa izdatom uplatnicom u potvrdjenoj grupi.
    private async Task<(Guid Course, GroupConfirmed Group, GroupMemberInfo Member)> IssuedMember(string plan = "Full")
    {
        var course = Factory.Pricing.AddCourse();
        var member = Member(plan: plan);
        var group = Confirmed(course, "Group", FirstLesson, member);
        await Publish(group);
        await Eventually(() => PaymentsOf(member.UserId).Count > 0, "the slip is issued");
        return (course, group, member);
    }

    [IntegrationFact]
    public async Task Between_unconfirmed_groups_nothing_is_created()
    {
        var member = Member();
        await Publish(Moved(member, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null));
        await Drain();

        Assert.DoesNotContain(Plans(), p => p.EnrollmentId == member.EnrollmentId);
    }

    [IntegrationFact]
    public async Task Into_a_confirmed_group_the_first_plan_is_created_once()
    {
        var course = Factory.Pricing.AddCourse(group: 8000);
        var member = Member(plan: "Installments");
        var target = Guid.NewGuid();
        var moved = Moved(member, course, Guid.NewGuid(), target, FirstLesson);

        await Publish(moved, moved);
        await Eventually(() => PaymentsOf(member.UserId).Count == 2, "slips are issued");
        await Drain();

        Assert.Equal(target, PlanOf(member).GroupId);
        Assert.Equal(new[] { 4000m, 4000m }, PaymentsOf(member.UserId).Select(p => p.Amount.Amount));
    }

    [IntegrationFact]
    public async Task Between_confirmed_groups_the_same_slip_moves_with_new_deadlines()
    {
        var (course, from, member) = await IssuedMember();
        var before = PaymentsOf(member.UserId)[0];
        var to = Confirmed(course, "Group", Later, Member());

        await Publish(to, Moved(member, course, from.GroupId, to.GroupId, Later));
        await Drain();

        Assert.Equal(to.GroupId, PlanOf(member).GroupId);
        var after = Assert.Single(PaymentsOf(member.UserId));
        Assert.Equal((before.Id, before.Amount.Amount, before.ReferenceNumber), (after.Id, after.Amount.Amount, after.ReferenceNumber));
        AssertDue(member, Later);

        // Posle selidbe plan prati novu grupu, a stara ga vise ne dira.
        await Publish(new FirstLessonRescheduled(from.GroupId, course, FirstLesson, FirstLesson.AddDays(2), []),
            new FirstLessonRescheduled(to.GroupId, course, Later, Later.AddDays(1), [member]));
        await Drain();
        AssertDue(member, Later.AddDays(1));
    }

    [IntegrationFact]
    public async Task Into_an_unconfirmed_group_deadlines_wait_for_its_confirmation()
    {
        var (course, from, member) = await IssuedMember();
        var target = Guid.NewGuid();

        await Publish(Moved(member, course, from.GroupId, target, null));
        await Drain();
        Assert.Equal(target, PlanOf(member).GroupId);
        AssertDue(member, FirstLesson);

        await Publish(new GroupConfirmed(target, course, "Group", Later, [member, Member()]));
        await Drain();
        PlanOf(member);
        AssertDue(member, Later);
    }

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Move_that_confirms_the_target_works_in_either_order_and_when_repeated(bool confirmedFirst)
    {
        var (course, from, member) = await IssuedMember();
        var target = Guid.NewGuid();
        var confirmed = new GroupConfirmed(target, course, "Group", Later, [member, Member(), Member()]);
        var moved = Moved(member, course, from.GroupId, target, Later);

        if (confirmedFirst) await Publish(confirmed, moved, confirmed, moved);
        else await Publish(moved, confirmed, moved, confirmed);
        await Drain();

        Assert.Equal(target, PlanOf(member).GroupId);
        AssertDue(member, Later);
        Assert.Equal(3, Plans().Count(p => p.GroupId == target));
    }

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task First_plan_is_created_once_when_the_move_confirms_the_target(bool confirmedFirst)
    {
        var course = Factory.Pricing.AddCourse();
        var member = Member();
        var target = Guid.NewGuid();
        var confirmed = new GroupConfirmed(target, course, "Group", Later, [member]);
        var moved = Moved(member, course, Guid.NewGuid(), target, Later);

        if (confirmedFirst) await Publish(confirmed, moved);
        else await Publish(moved, confirmed);
        await Eventually(() => PaymentsOf(member.UserId).Count == 1, "the slip is issued");
        await Drain();

        Assert.Equal(target, PlanOf(member).GroupId);
        Assert.Single(PaymentsOf(member.UserId));
    }

    [IntegrationFact]
    public async Task Paid_part_stays_paid_and_only_the_rest_gets_a_new_deadline()
    {
        var (course, from, member) = await IssuedMember("Installments");
        var first = PaymentsOf(member.UserId)[0];
        await Post(TestUser.Professor(), $"/payments/{first.Id}/confirm");
        var target = Guid.NewGuid();

        await Publish(Moved(member, course, from.GroupId, target, Later));
        await Drain();

        var after = PaymentsOf(member.UserId);
        Assert.Equal((PaymentStatus.Completed, first.DueAt), (after[0].Status, after[0].DueAt));
        Assert.Equal(Later.AddDays(30), after[1].DueAt!.Value, TimeSpan.FromSeconds(1));
        Assert.False(PlanOf(member).NeedsReview);
    }

    private static PaymentPlanChosen Chosen(GroupMemberInfo member, Guid group, string plan) =>
        new(group, member.EnrollmentId, member.UserId, plan);

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Choice_made_in_groups_while_waiting_replaces_the_slip_only_if_nothing_is_paid(bool paid)
    {
        var (course, from, member) = await IssuedMember();
        var slip = PaymentsOf(member.UserId)[0];
        if (paid) await Post(TestUser.Professor(), $"/payments/{slip.Id}/confirm");
        var target = Guid.NewGuid();
        var chosen = Chosen(member, target, "Installments");

        await Publish(Moved(member, course, from.GroupId, target, null), chosen, chosen);
        await Drain();

        var pending = PaymentsOf(member.UserId).Where(p => p.Status == PaymentStatus.Pending).ToList();
        Assert.Equal(paid ? PlanKind.Full : PlanKind.Installments, PlanOf(member).Kind);
        Assert.Equal(paid ? 0 : 2, pending.Count);
        if (paid) return;

        // Nova grupa jos nema datum, pa rok ostaje po staroj; potvrda ga zatim pomera.
        Assert.Equal(slip.DueAt!.Value, pending[0].DueAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(FirstLesson.AddDays(30), pending[1].DueAt!.Value, TimeSpan.FromSeconds(1));

        await Publish(new GroupConfirmed(target, course, "Group", Later, [member with { PaymentPlan = "Installments" }]));
        await Drain();
        pending = PaymentsOf(member.UserId).Where(p => p.Status == PaymentStatus.Pending).ToList();
        Assert.Equal([Later.AddDays(-3), Later.AddDays(30)], pending.Select(p => p.DueAt!.Value));
    }

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Choice_made_while_waiting_survives_another_move(bool moveConfirmsTheLastGroup)
    {
        var (course, from, member) = await IssuedMember();
        var (waiting, last) = (Guid.NewGuid(), Guid.NewGuid());
        var changed = member with { PaymentPlan = "Installments" };

        await Publish(Moved(member, course, from.GroupId, waiting, null), Chosen(member, waiting, "Installments"));
        if (moveConfirmsTheLastGroup) await Publish(new GroupConfirmed(last, course, "Group", Later, [changed]));
        await Publish(Moved(changed, course, waiting, last, Later));
        await Drain();

        Assert.Equal((last, PlanKind.Installments), (PlanOf(member).GroupId, PlanOf(member).Kind));
        Assert.Equal(2, PaymentsOf(member.UserId).Count(p => p.Status == PaymentStatus.Pending));
    }

    [IntegrationFact]
    public async Task Choice_made_in_payments_survives_a_move_and_the_confirmation_of_the_new_group()
    {
        var (course, from, member) = await IssuedMember();
        await AssertStatus(System.Net.HttpStatusCode.NoContent, await Put(new TestUser(member.UserId, "student"),
            $"/payments/plans/{PlanOf(member).Id}/kind", new { kind = "Installments" }));
        var slips = PaymentsOf(member.UserId).Where(p => p.Status == PaymentStatus.Pending).Select(p => p.ReferenceNumber).ToList();
        var target = Guid.NewGuid();

        // Groups ne zna za promenu u Payments-u, pa i dalje salje "Full".
        await Publish(Moved(member, course, from.GroupId, target, null),
            new GroupConfirmed(target, course, "Group", Later, [member]));
        await Drain();

        Assert.Equal(PlanKind.Installments, PlanOf(member).Kind);
        Assert.Equal(slips, PaymentsOf(member.UserId).Where(p => p.Status == PaymentStatus.Pending).Select(p => p.ReferenceNumber));
    }

    [IntegrationFact]
    public async Task Choice_for_a_plan_waiting_for_a_price_is_used_when_the_price_arrives()
    {
        var course = Factory.Pricing.AddCourse(group: null);
        var member = Member();
        var from = Confirmed(course, "Group", FirstLesson, member);
        var target = Guid.NewGuid();
        await Publish(from, Moved(member, course, from.GroupId, target, null), Chosen(member, target, "Installments"),
            new GroupConfirmed(target, course, "Group", Later, [member with { PaymentPlan = "Installments" }]));
        await Drain();

        Factory.Pricing.Set(course, 15000, 11000, 9000, 1500);

        await Eventually(() => PaymentsOf(member.UserId).Count == 2, "slips are issued");
    }

    [IntegrationFact]
    public async Task Choice_without_a_plan_changes_nothing()
    {
        var member = Member();
        await Publish(Chosen(member, Guid.NewGuid(), "Installments"));
        await Drain();

        Assert.DoesNotContain(Plans(), p => p.EnrollmentId == member.EnrollmentId);
    }

    [IntegrationFact]
    public async Task Repeated_confirmation_does_not_undo_a_choice_made_in_payments()
    {
        var (_, group, member) = await IssuedMember();
        var student = new TestUser(member.UserId, "student");
        await AssertStatus(System.Net.HttpStatusCode.NoContent,
            await Put(student, $"/payments/plans/{PlanOf(member).Id}/kind", new { kind = "Installments" }));

        await Publish(group);
        await Drain();

        Assert.Equal(PlanKind.Installments, PlanOf(member).Kind);
    }

    [IntegrationFact]
    public async Task Repeated_move_after_cancelling_does_not_bring_the_plan_back()
    {
        var (course, from, member) = await IssuedMember();
        var moved = Moved(member, course, from.GroupId, Guid.NewGuid(), Later);

        await Publish(moved, new EnrollmentCancelled(member.EnrollmentId, member.UserId, course), moved);
        await Drain();

        Assert.Equal(PlanStatus.Cancelled, PlanOf(member).Status);
        Assert.DoesNotContain(PaymentsOf(member.UserId), p => p.Status == PaymentStatus.Pending);
    }

    [IntegrationFact]
    public async Task Plan_waiting_for_a_price_is_issued_with_the_date_of_the_new_group()
    {
        var course = Factory.Pricing.AddCourse(group: null);
        var member = Member();
        var from = Confirmed(course, "Group", FirstLesson, member);
        var target = Guid.NewGuid();
        await Publish(from, Moved(member, course, from.GroupId, target, Later));
        await Drain();

        Factory.Pricing.Set(course, 15000, 11000, 9000, 1500);

        await Eventually(() => PaymentsOf(member.UserId).Count == 1, "the slip is issued");
        AssertDue(member, Later);
    }
}
