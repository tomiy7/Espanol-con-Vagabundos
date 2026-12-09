using PaymentsService.Domain.Exceptions;

namespace PaymentsService.Domain.Plans;

// Pravila za rate i rokove. Vrednosti dolaze iz podesavanja (Payments:Schedule), ne iz koda.
public sealed class ScheduleRules
{
    public const string SectionName = "Payments:Schedule";

    // Rok za celu sumu i prvu ratu: toliko dana pre prvog casa.
    public int DaysBeforeFirstLesson { get; set; } = 3;

    // Rok za drugu ratu: toliko dana posle prvog casa.
    public int SecondInstallmentDaysAfterFirstLesson { get; set; } = 30;

    // Najmanje vremena za uplatu od izdavanja (kasni clan, grupa potvrdjena na startu).
    public int MinDaysToPay { get; set; } = 3;

    // Udeo prve rate u procentima (druga je ostatak).
    public int FirstInstallmentPercent { get; set; } = 50;

    // Najvise uplatnica po planu; svaka promena nacina placanja izdaje nove (1-2).
    public int MaxPaymentsPerPlan { get; set; } = 10;

    public void Validate()
    {
        if (MaxPaymentsPerPlan < 2)
            throw new PaymentsDomainException("MaxPaymentsPerPlan must be at least 2.");
        if (DaysBeforeFirstLesson < 0 || SecondInstallmentDaysAfterFirstLesson < 0 || MinDaysToPay < 0)
            throw new PaymentsDomainException("Schedule days cannot be negative.");
        if (FirstInstallmentPercent is <= 0 or >= 100)
            throw new PaymentsDomainException("First installment percent must be between 1 and 99.");
    }
}

// Jedna rata: redni broj (1, 2), iznos i rok.
public sealed record Installment(int Number, decimal Amount, DateTime DueAt);

// Racuna rate i rokove plana. Iznosi su u celim dinarima: prva rata se zaokruzuje
// navise, druga je ostatak, pa zbir uvek tacno odgovara ukupnom iznosu.
public static class PaymentSchedule
{
    public static IReadOnlyList<Installment> Calculate(
        decimal total, PlanKind kind, DateTime firstLessonAt, DateTime issuedAt, ScheduleRules rules)
    {
        var amount = decimal.Round(total, 0, MidpointRounding.AwayFromZero);
        if (amount <= 0)
            throw new PaymentsDomainException("Plan total must be at least 1 dinar.");

        var first = decimal.Ceiling(amount * rules.FirstInstallmentPercent / 100m);

        // Iznos koji ne moze da se podeli na dve rate od bar 1 dinar placa se odjednom.
        if (kind == PlanKind.Full || first >= amount)
            return [new Installment(1, amount, DueAt(1, firstLessonAt, issuedAt, rules))];

        return
        [
            new Installment(1, first, DueAt(1, firstLessonAt, issuedAt, rules)),
            new Installment(2, amount - first, DueAt(2, firstLessonAt, issuedAt, rules))
        ];
    }

    // Rok rate: od datuma prvog casa, ali nikad krace od MinDaysToPay od izdavanja.
    public static DateTime DueAt(int installmentNumber, DateTime firstLessonAt, DateTime issuedAt, ScheduleRules rules)
    {
        var computed = installmentNumber == 1
            ? firstLessonAt.AddDays(-rules.DaysBeforeFirstLesson)
            : firstLessonAt.AddDays(rules.SecondInstallmentDaysAfterFirstLesson);
        var earliest = issuedAt.AddDays(rules.MinDaysToPay);
        return computed > earliest ? computed : earliest;
    }
}
