using Messaging.Contracts;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Flows;

// Ceo put: dogadjaj iz Groups-a na RabbitMQ -> plan -> uplate sa cenom iz Courses-a.
public class PlanFlowTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    [IntegrationFact]
    public async Task Confirmed_group_issues_slips_priced_by_enrollment_type_and_plan()
    {
        var course = Factory.Pricing.AddCourse(group: 8000);
        var full = Member(plan: "Full");
        var installments = Member(plan: "Installments");

        await Publish(Confirmed(course, "Group", FirstLesson, full, installments));

        await Eventually(() => Payments().Count == 3, "three slips are issued");
        var one = Assert.Single(PaymentsOf(full.UserId));
        Assert.Equal(8000m, one.Amount.Amount);
        Assert.Equal("RSD", one.Amount.Currency);
        Assert.Equal(FirstLesson.AddDays(-3), one.DueAt!.Value, TimeSpan.FromSeconds(1));

        var two = PaymentsOf(installments.UserId);
        Assert.Equal(new[] { 4000m, 4000m }, two.Select(p => p.Amount.Amount));
        Assert.Equal(FirstLesson.AddDays(30), two[1].DueAt!.Value, TimeSpan.FromSeconds(1));
        Assert.All(Plans(), p => Assert.Equal(PlanStatus.Issued, p.Status));
        Assert.All(Payments(), p => Assert.Equal(course, p.CourseId));
    }

    [IntegrationFact]
    public async Task Individual_and_pair_use_their_own_prices()
    {
        var course = Factory.Pricing.AddCourse(individual: 15000, pair: 11000);
        var solo = Member();
        var partner = Member();

        await Publish(Confirmed(course, "Individual", FirstLesson, solo), Confirmed(course, "Pair", FirstLesson, partner));

        await Eventually(() => Payments().Count == 2, "slips are issued");
        Assert.Equal(15000m, Assert.Single(PaymentsOf(solo.UserId)).Amount.Amount);
        Assert.Equal(11000m, Assert.Single(PaymentsOf(partner.UserId)).Amount.Amount);
    }

    [IntegrationFact]
    public async Task Duplicate_messages_do_not_create_a_second_set_of_slips()
    {
        var course = Factory.Pricing.AddCourse();
        var confirmed = Confirmed(course, "Group", FirstLesson, Member(), Member());

        await Publish(confirmed, confirmed);
        await Drain();

        await Eventually(() => Payments().Count == 2, "slips are issued");
        await Task.Delay(1500);
        Assert.Equal(2, Plans().Count(p => p.GroupId == confirmed.GroupId));
        Assert.Equal(2, Payments().Count(p => Plans().Single(x => x.Id == p.PlanId).GroupId == confirmed.GroupId));
    }

    [IntegrationFact]
    public async Task Missing_price_keeps_the_plan_waiting_until_staff_enters_it()
    {
        var course = Factory.Pricing.AddCourse(group: null);
        var student = Member();

        await Publish(Confirmed(course, "Group", FirstLesson, student));
        await Eventually(() => Plans().Any(p => p.UserId == student.UserId), "the plan is registered");
        await Task.Delay(1500);
        Assert.Equal(PlanStatus.AwaitingPrice, Plans().Single(p => p.UserId == student.UserId).Status);
        Assert.Empty(PaymentsOf(student.UserId));

        Factory.Pricing.Set(course, 15000, 11000, 9000, 1500);

        await Eventually(() => PaymentsOf(student.UserId).Count == 1, "the slip is issued after the price is entered");
        Assert.Equal(9000m, PaymentsOf(student.UserId)[0].Amount.Amount);
    }

    [IntegrationFact]
    public async Task Courses_outage_delays_issuing_without_losing_the_plan()
    {
        var course = Factory.Pricing.AddCourse();
        var student = Member();
        Factory.Pricing.Unavailable = true;

        await Publish(Confirmed(course, "Group", FirstLesson, student));
        await Eventually(() => Plans().Any(p => p.UserId == student.UserId), "the plan is registered");
        await Task.Delay(1500);
        Assert.Empty(PaymentsOf(student.UserId));

        Factory.Pricing.Unavailable = false;

        await Eventually(() => PaymentsOf(student.UserId).Count == 1, "the slip is issued when Courses is back");
        await using var bus = await TestBus.ConnectAsync();
        Assert.Equal(0u, await bus.MessageCountAsync(PaymentsFactory.TestQueue + ".dead"));
    }

    [IntegrationFact]
    public async Task Late_member_gets_slips_with_at_least_the_minimum_time_to_pay()
    {
        var course = Factory.Pricing.AddCourse();
        var soon = DateTime.UtcNow.AddHours(5); // prvi cas je za par sati: rok "3 dana pre" je prosao
        var late = Member();

        await Publish(new MemberJoinedConfirmedGroup(Guid.NewGuid(), course, "Group", soon, late));

        await Eventually(() => PaymentsOf(late.UserId).Count == 1, "the late member gets a slip");
        var due = PaymentsOf(late.UserId)[0].DueAt!.Value;
        Assert.True(due > DateTime.UtcNow.AddDays(2.9), $"due {due:O} should be about 3 days from now");
    }

    [IntegrationFact]
    public async Task Moving_the_first_lesson_moves_only_unpaid_deadlines_and_old_news_is_ignored()
    {
        var course = Factory.Pricing.AddCourse();
        var student = Member(plan: "Installments");
        var confirmed = Confirmed(course, "Group", FirstLesson, student);
        await Publish(confirmed);
        await Eventually(() => PaymentsOf(student.UserId).Count == 2, "slips are issued");
        var paid = PaymentsOf(student.UserId)[0];
        await Post(TestUser.Professor(), $"/payments/{paid.Id}/confirm");

        var moved = FirstLesson.AddDays(14);
        await Publish(
            new FirstLessonRescheduled(confirmed.GroupId, course, FirstLesson, moved, [student]),
            // zakasnela starija poruka (nastala pre pomeranja) ne vraca stari datum
            new FirstLessonRescheduled(confirmed.GroupId, course, moved, FirstLesson.AddDays(-7), [student])
                { OccurredAt = confirmed.OccurredAt.AddSeconds(-30) });
        await Drain();

        var after = PaymentsOf(student.UserId);
        Assert.Equal(paid.DueAt, after[0].DueAt);
        Assert.Equal(moved.AddDays(30), after[1].DueAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(moved, Factory.WithDb(db => db.GroupSchedules.Single(s => s.GroupId == confirmed.GroupId).FirstLessonAt),
            TimeSpan.FromSeconds(1));
    }

    [IntegrationFact]
    public async Task Cancelled_enrollment_voids_unpaid_slips_and_flags_paid_ones_for_professors()
    {
        var course = Factory.Pricing.AddCourse();
        var unpaid = Member(plan: "Installments");
        var partlyPaid = Member(plan: "Installments");
        await Publish(Confirmed(course, "Group", FirstLesson, unpaid, partlyPaid));
        await Eventually(() => Payments().Count == 4, "slips are issued");
        await Post(TestUser.Admin(), $"/payments/{PaymentsOf(partlyPaid.UserId)[0].Id}/confirm");

        await Publish(
            new EnrollmentCancelled(unpaid.EnrollmentId, unpaid.UserId, course),
            new EnrollmentCancelled(partlyPaid.EnrollmentId, partlyPaid.UserId, course));
        await Drain();

        Assert.All(PaymentsOf(unpaid.UserId), p => Assert.Equal(PaymentStatus.Cancelled, p.Status));
        var unpaidPlan = Plans().Single(p => p.UserId == unpaid.UserId);
        Assert.Equal(PlanStatus.Cancelled, unpaidPlan.Status);
        Assert.False(unpaidPlan.NeedsReview);

        var paidPlan = Plans().Single(p => p.UserId == partlyPaid.UserId);
        Assert.True(paidPlan.NeedsReview);
        Assert.Equal(new[] { PaymentStatus.Completed, PaymentStatus.Cancelled }, PaymentsOf(partlyPaid.UserId).Select(p => p.Status));
    }

    [IntegrationFact]
    public async Task Dissolved_group_cancels_its_plans_and_a_new_pair_gets_a_new_plan()
    {
        var course = Factory.Pricing.AddCourse();
        var stays = Member();
        var leaves = Member();
        var oldPair = Confirmed(course, "Pair", FirstLesson, stays, leaves);
        await Publish(oldPair);
        await Eventually(() => Payments().Count == 2, "slips are issued");

        await Publish(new GroupDissolved(oldPair.GroupId, course) { GroupType = "Pair", Members = [stays] });
        // isti upis ulazi u novi par
        var newPair = Confirmed(course, "Pair", FirstLesson.AddDays(7), stays, Member());
        await Publish(newPair);

        await Eventually(() => Plans().Count(p => p.GroupId == newPair.GroupId && p.Status == PlanStatus.Issued) == 2,
            "the new pair is issued");
        Assert.All(Plans().Where(p => p.GroupId == oldPair.GroupId), p => Assert.Equal(PlanStatus.Cancelled, p.Status));
        Assert.Equal(2, Plans().Count(p => p.EnrollmentId == stays.EnrollmentId));
    }

    [IntegrationFact]
    public async Task Unknown_plan_value_from_an_older_groups_version_means_full_payment()
    {
        var course = Factory.Pricing.AddCourse();
        var student = Member(plan: "SomethingNew");

        await Publish(Confirmed(course, "Group", FirstLesson, student));

        await Eventually(() => PaymentsOf(student.UserId).Count == 1, "one full slip is issued");
        Assert.Equal(PlanKind.Full, Plans().Single(p => p.UserId == student.UserId).Kind);
    }
}
