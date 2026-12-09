using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.Domain.Tests;

// Pravila sa uplatnice (racun, poziv na broj po modelu 97) i dorade plana iz revizije.
public class SlipRulesTests
{
    private static readonly ScheduleRules Rules = new();
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FirstLesson = Now.AddDays(20);

    private static PaymentPlan NewPlan(PlanKind kind = PlanKind.Full) =>
        PaymentPlan.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Group", kind, Now);

    [Theory]
    // Racun iz IBAN primera za Srbiju (RS35 2600 0560 1001 6113 79).
    [InlineData("260-0056010016113-79", "260005601001611379")]
    [InlineData("260005601001611379", "260005601001611379")]
    [InlineData("260-56010016113-79", "260005601001611379")]
    public void Valid_accounts_are_normalized_to_18_digits(string input, string expected) =>
        Assert.Equal(expected, Mod97.NormalizeAccount(input));

    [Theory]
    [InlineData("")]
    [InlineData("260005601001611378")] // pogresan kontrolni broj
    [InlineData("26000560100161137")]  // 17 cifara
    [InlineData("26000560100161137X")]
    public void Invalid_accounts_are_rejected(string input) => Assert.Null(Mod97.NormalizeAccount(input));

    [Fact]
    public void Account_is_formatted_like_on_the_slip() =>
        Assert.Equal("260-0056010016113-79", Mod97.FormatAccount("260005601001611379"));

    [Fact]
    public void Reference_number_is_model_97_with_valid_control_digits()
    {
        var payment = Payment.Create(Guid.NewGuid(), Guid.NewGuid(), ProductType.Ebook, new Money(1500, "RSD"));

        Assert.Equal(18, payment.ReferenceNumber.Length);
        Assert.All(payment.ReferenceNumber, c => Assert.True(char.IsAsciiDigit(c)));
        Assert.Equal(payment.ReferenceNumber[..2], Mod97.ControlDigits(payment.ReferenceNumber[2..]));
    }

    [Fact]
    public void A_cancelled_payment_can_still_be_confirmed_but_not_twice()
    {
        var payment = NewPlan().Issue(8000, "RSD", FirstLesson, Rules, Now).Single();
        payment.Cancel();

        payment.Confirm(Guid.NewGuid());

        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Throws<PaymentsDomainException>(() => payment.Confirm(Guid.NewGuid()));
    }

    [Fact]
    public void Flagging_a_cancelled_plan_marks_it_for_review_again()
    {
        var plan = NewPlan();
        var payments = plan.Issue(8000, "RSD", FirstLesson, Rules, Now);
        payments[0].Confirm(Guid.NewGuid());
        plan.Cancel(payments, "Enrollment cancelled", Now);
        plan.ResolveReview(Guid.NewGuid(), "Refunded");

        plan.FlagForReview("A cancelled payment slip was paid");

        Assert.True(plan.NeedsReview);
        Assert.Equal("A cancelled payment slip was paid", plan.ReviewReason);
        Assert.Null(plan.ReviewResolution);
    }

    [Fact]
    public void Issue_in_another_currency_fails_and_leaves_the_plan_waiting()
    {
        var plan = NewPlan();

        Assert.Throws<PaymentsDomainException>(() => plan.Issue(100, "EUR", FirstLesson, Rules, Now));

        Assert.Equal(PlanStatus.AwaitingPrice, plan.Status);
        Assert.Null(plan.Total);
    }

    [Fact]
    public void Price_that_cannot_be_split_is_paid_at_once()
    {
        var payments = NewPlan(PlanKind.Installments).Issue(1, "RSD", FirstLesson, Rules, Now);

        Assert.Equal(1m, Assert.Single(payments).Amount.Amount);
    }

    [Fact]
    public void Price_below_one_dinar_is_rejected_without_issuing()
    {
        var plan = NewPlan();

        Assert.Throws<PaymentsDomainException>(() => plan.Issue(0.4m, "RSD", FirstLesson, Rules, Now));
        Assert.Equal(PlanStatus.AwaitingPrice, plan.Status);
    }

    [Fact]
    public void Plan_kind_cannot_be_changed_forever()
    {
        var rules = new ScheduleRules { MaxPaymentsPerPlan = 4 };
        var plan = NewPlan();
        var payments = plan.Issue(8000, "RSD", FirstLesson, rules, Now).ToList();

        payments.AddRange(plan.ChangeKind(PlanKind.Installments, payments, FirstLesson, rules, Now)); // 3 uplatnice
        payments.AddRange(plan.ChangeKind(PlanKind.Full, payments, FirstLesson, rules, Now));         // 4

        Assert.Throws<PaymentsDomainException>(() => plan.ChangeKind(PlanKind.Installments, payments, FirstLesson, rules, Now));
    }

    [Fact]
    public void Review_resolution_has_a_length_limit()
    {
        var plan = NewPlan();
        var payments = plan.Issue(8000, "RSD", FirstLesson, Rules, Now);
        payments[0].Confirm(Guid.NewGuid());
        plan.Cancel(payments, "Enrollment cancelled", Now);

        Assert.Throws<PaymentsDomainException>(() =>
            plan.ResolveReview(Guid.NewGuid(), new string('x', PaymentPlan.MaxResolutionLength + 1)));
        Assert.True(plan.NeedsReview);
    }
}
