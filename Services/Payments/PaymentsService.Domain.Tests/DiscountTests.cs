using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.Domain.Tests;

// Obracun popusta: celi dinari, granice perioda i najmanji iznos.
public class DiscountTests
{
    private static readonly Guid Course = Guid.NewGuid();
    private static readonly DateTime Start = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = Start.AddDays(5);

    private static Promotion Promo(int percent) =>
        Promotion.Create("Akcija", percent, null, null, Start, End, Guid.NewGuid(), Start.AddDays(-1));

    private static DiscountedPrice Price(decimal price, int percent, DateTime? at = null) =>
        DiscountedPrice.Calculate(price, Course, PriceType.Group, [Promo(percent)], at ?? Start);

    [Theory]
    [InlineData(8000, 20, 8000, 1600)]
    [InlineData(8000.5, 10, 8001, 800)] // prvo cena, pa popust
    [InlineData(1005, 10, 1005, 101)]
    [InlineData(1, 90, 1, 0)] // uvek ostaje bar 1 dinar
    [InlineData(2, 90, 2, 1)]
    [InlineData(0.4, 90, 0, 0)]
    public void Discount_is_in_whole_dinars(decimal price, int percent, decimal list, decimal discount)
    {
        var result = Price(price, percent);

        Assert.Equal((list, discount), (result.ListPrice, result.Discount));
    }

    [Fact]
    public void Start_is_included_and_the_end_is_not()
    {
        Assert.Equal(0, Price(1000, 10, Start.AddTicks(-1)).Discount);
        Assert.Equal(100, Price(1000, 10, Start).Discount);
        Assert.Equal(100, Price(1000, 10, End.AddTicks(-1)).Discount);
        Assert.Equal(0, Price(1000, 10, End).Discount);
    }

    [Fact]
    public void Installments_are_split_from_the_discounted_total()
    {
        var plan = PaymentPlan.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Course, "Group", PlanKind.Installments, Start);

        var payments = plan.Issue(8000, "RSD", Start.AddDays(30), new ScheduleRules(), Start, discount: 1599);

        Assert.Equal([3201m, 3200m], payments.Select(p => p.Amount.Amount));
        Assert.Equal((8000m, 1599m, 6401m), (plan.ListPrice, plan.Discount, plan.Total));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8000)]
    public void Discount_outside_the_price_is_rejected(decimal discount)
    {
        var plan = PaymentPlan.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Course, "Group", PlanKind.Full, Start);

        Assert.Throws<PaymentsDomainException>(() => plan.Issue(8000, "RSD", Start.AddDays(30), new ScheduleRules(), Start, discount));
        Assert.Equal(PlanStatus.AwaitingPrice, plan.Status);
    }
}
