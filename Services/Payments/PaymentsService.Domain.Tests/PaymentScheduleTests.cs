using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Domain.Tests;

public class PaymentScheduleTests
{
    private static readonly ScheduleRules Rules = new();
    private static readonly DateTime FirstLesson = new(2026, 12, 20, 17, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Issued = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Full_payment_is_one_installment_due_before_the_first_lesson()
    {
        var installment = Assert.Single(PaymentSchedule.Calculate(8000m, PlanKind.Full, FirstLesson, Issued, Rules));

        Assert.Equal(1, installment.Number);
        Assert.Equal(8000m, installment.Amount);
        Assert.Equal(FirstLesson.AddDays(-3), installment.DueAt);
    }

    [Fact]
    public void Installments_split_in_two_with_the_second_after_the_first_lesson()
    {
        var installments = PaymentSchedule.Calculate(8000m, PlanKind.Installments, FirstLesson, Issued, Rules);

        Assert.Equal(new[] { 4000m, 4000m }, installments.Select(i => i.Amount));
        Assert.Equal(FirstLesson.AddDays(-3), installments[0].DueAt);
        Assert.Equal(FirstLesson.AddDays(30), installments[1].DueAt);
    }

    [Theory]
    [InlineData(8001, 4001, 4000)]
    [InlineData(9999.6, 5000, 5000)]
    [InlineData(3, 2, 1)]
    public void Odd_totals_round_to_whole_dinars_and_always_add_up(decimal total, decimal first, decimal second)
    {
        var installments = PaymentSchedule.Calculate(total, PlanKind.Installments, FirstLesson, Issued, Rules);

        Assert.Equal(first, installments[0].Amount);
        Assert.Equal(second, installments[1].Amount);
        Assert.Equal(decimal.Round(total, 0, MidpointRounding.AwayFromZero), installments.Sum(i => i.Amount));
    }

    [Fact]
    public void Deadline_is_never_shorter_than_the_minimum_from_issuing()
    {
        // grupa potvrdjena na sam dan starta (ili kasni clan): rok "3 dana pre casa" je vec prosao
        var lateIssue = FirstLesson.AddHours(-1);

        var installment = Assert.Single(PaymentSchedule.Calculate(8000m, PlanKind.Full, FirstLesson, lateIssue, Rules));

        Assert.Equal(lateIssue.AddDays(3), installment.DueAt);
    }

    [Fact]
    public void Rules_come_from_settings()
    {
        var rules = new ScheduleRules
        {
            DaysBeforeFirstLesson = 7, SecondInstallmentDaysAfterFirstLesson = 14, FirstInstallmentPercent = 30, MinDaysToPay = 0
        };

        var installments = PaymentSchedule.Calculate(10000m, PlanKind.Installments, FirstLesson, Issued, rules);

        Assert.Equal(new[] { 3000m, 7000m }, installments.Select(i => i.Amount));
        Assert.Equal(FirstLesson.AddDays(-7), installments[0].DueAt);
        Assert.Equal(FirstLesson.AddDays(14), installments[1].DueAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Invalid_percent_is_rejected(int percent)
    {
        Assert.Throws<PaymentsDomainException>(() => new ScheduleRules { FirstInstallmentPercent = percent }.Validate());
    }

    [Fact]
    public void Non_positive_total_is_rejected()
    {
        Assert.Throws<PaymentsDomainException>(() => PaymentSchedule.Calculate(0m, PlanKind.Full, FirstLesson, Issued, Rules));
    }
}
