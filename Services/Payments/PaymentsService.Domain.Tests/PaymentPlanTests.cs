using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Domain.Tests;

public class PaymentPlanTests
{
    private static readonly ScheduleRules Rules = new();
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FirstLesson = Now.AddDays(20);

    private static PaymentPlan NewPlan(PlanKind kind = PlanKind.Full, string type = "Group") =>
        PaymentPlan.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), type, kind, Now);

    [Fact]
    public void New_plan_waits_for_the_price()
    {
        var plan = NewPlan();

        Assert.Equal(PlanStatus.AwaitingPrice, plan.Status);
        Assert.Null(plan.Total);
    }

    [Fact]
    public void Issuing_locks_the_amount_and_creates_payments_for_the_student()
    {
        var plan = NewPlan(PlanKind.Installments);

        var payments = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);

        Assert.Equal(PlanStatus.Issued, plan.Status);
        Assert.Equal(9000m, plan.ListPrice);
        Assert.Equal(0m, plan.Discount);
        Assert.Equal(9000m, plan.Total);
        Assert.Equal(2, payments.Count);
        Assert.All(payments, p =>
        {
            Assert.Equal(plan.UserId, p.UserId);
            Assert.Equal(plan.Id, p.PlanId);
            Assert.Equal(plan.EnrollmentId, p.EnrollmentId);
            Assert.Equal(ProductType.Course, p.ProductType);
            Assert.Equal("RSD", p.Amount.Currency);
            Assert.Equal(PaymentStatus.Pending, p.Status);
        });
        Assert.NotEqual(payments[0].ReferenceNumber, payments[1].ReferenceNumber);
    }

    [Fact]
    public void Price_with_paras_is_rounded_once_so_plan_and_slips_agree()
    {
        var plan = NewPlan(PlanKind.Installments);

        var payments = plan.Issue(8000.50m, "RSD", FirstLesson, Rules, Now);

        Assert.Equal(8001m, plan.ListPrice);
        Assert.Equal(8001m, plan.Total);
        Assert.Equal(plan.Total, payments.Sum(p => p.Amount.Amount));
    }

    [Fact]
    public void Plan_cannot_be_issued_twice()
    {
        var plan = NewPlan();
        plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);

        Assert.Throws<PaymentsDomainException>(() => plan.Issue(9000m, "RSD", FirstLesson, Rules, Now));
    }

    [Fact]
    public void Unknown_enrollment_type_is_rejected()
    {
        Assert.Throws<PaymentsDomainException>(() => NewPlan(type: "Vip"));
    }

    [Fact]
    public void Rescheduling_moves_only_unpaid_installments()
    {
        var plan = NewPlan(PlanKind.Installments);
        var payments = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);
        payments[0].Confirm(Guid.NewGuid());
        var paidDue = payments[0].DueAt;
        var moved = FirstLesson.AddDays(10);

        plan.Reschedule(payments, moved, Rules);

        Assert.Equal(paidDue, payments[0].DueAt);
        Assert.Equal(moved.AddDays(30), payments[1].DueAt);
    }

    [Fact]
    public void Changing_kind_before_any_payment_replaces_unpaid_slips()
    {
        var plan = NewPlan(PlanKind.Full);
        var original = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);

        var replacements = plan.ChangeKind(PlanKind.Installments, original, FirstLesson, Rules, Now);

        Assert.Equal(PaymentStatus.Cancelled, Assert.Single(original).Status);
        Assert.Equal(2, replacements.Count);
        Assert.Equal(9000m, replacements.Sum(p => p.Amount.Amount));
        Assert.Equal(PlanKind.Installments, plan.Kind);
    }

    [Fact]
    public void Changing_kind_after_a_payment_is_refused()
    {
        var plan = NewPlan(PlanKind.Installments);
        var payments = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);
        payments[0].Confirm(Guid.NewGuid());

        Assert.Throws<PlanHasPaymentsException>(() => plan.ChangeKind(PlanKind.Full, payments, FirstLesson, Rules, Now));
        Assert.Equal(PaymentStatus.Pending, payments[1].Status);
    }

    [Fact]
    public void Changing_kind_while_waiting_for_price_only_records_the_choice()
    {
        var plan = NewPlan(PlanKind.Full);

        var created = plan.ChangeKind(PlanKind.Installments, [], FirstLesson, Rules, Now);

        Assert.Empty(created);
        Assert.Equal(PlanKind.Installments, plan.Kind);
        Assert.Equal(PlanStatus.AwaitingPrice, plan.Status);
    }

    [Fact]
    public void Cancelling_without_payments_just_voids_the_slips()
    {
        var plan = NewPlan(PlanKind.Installments);
        var payments = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);

        plan.Cancel(payments, "Enrollment cancelled", Now);

        Assert.Equal(PlanStatus.Cancelled, plan.Status);
        Assert.All(payments, p => Assert.Equal(PaymentStatus.Cancelled, p.Status));
        Assert.False(plan.NeedsReview);
    }

    [Fact]
    public void Cancelling_after_a_payment_flags_the_plan_for_the_professors()
    {
        var plan = NewPlan(PlanKind.Installments);
        var payments = plan.Issue(9000m, "RSD", FirstLesson, Rules, Now);
        payments[0].Confirm(Guid.NewGuid());

        plan.Cancel(payments, "Group dissolved", Now);

        Assert.True(plan.NeedsReview);
        Assert.Equal("Group dissolved", plan.ReviewReason);
        Assert.Equal(PaymentStatus.Completed, payments[0].Status);
        Assert.Equal(PaymentStatus.Cancelled, payments[1].Status);

        plan.ResolveReview(Guid.NewGuid(), "Refunded 4500 RSD");
        Assert.False(plan.NeedsReview);
        Assert.Equal("Refunded 4500 RSD", plan.ReviewResolution);
    }

    [Fact]
    public void Overdue_means_unpaid_after_the_deadline()
    {
        var plan = NewPlan();
        var payment = Assert.Single(plan.Issue(9000m, "RSD", FirstLesson, Rules, Now));

        Assert.False(payment.IsOverdue(payment.DueAt!.Value.AddMinutes(-1)));
        Assert.True(payment.IsOverdue(payment.DueAt!.Value.AddMinutes(1)));

        payment.Confirm(Guid.NewGuid());
        Assert.False(payment.IsOverdue(payment.DueAt!.Value.AddDays(5)));
    }

    [Fact]
    public void Group_schedule_only_accepts_newer_dates()
    {
        var schedule = GroupSchedule.Create(Guid.NewGuid(), Guid.NewGuid(), FirstLesson, asOf: Now);

        Assert.False(schedule.Apply(FirstLesson.AddDays(-5), asOf: Now.AddMinutes(-1)));
        Assert.Equal(FirstLesson, schedule.FirstLessonAt);

        Assert.True(schedule.Apply(FirstLesson.AddDays(7), asOf: Now.AddMinutes(1)));
        Assert.Equal(FirstLesson.AddDays(7), schedule.FirstLessonAt);

        Assert.False(schedule.Apply(FirstLesson.AddDays(7), asOf: Now.AddMinutes(2)));
    }
}
