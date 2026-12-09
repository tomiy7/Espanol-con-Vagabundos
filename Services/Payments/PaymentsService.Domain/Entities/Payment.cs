using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.Domain.Entities;

// Jedna uplata (jedna uplatnica): cela suma ili jedna rata kursa (PlanId), ili e-knjiga.
public class Payment : AggregateRoot
{
    // Model poziva na broj (kontrolni broj po MOD 97 je na pocetku ReferenceNumber-a).
    public const string ReferenceModel = "97";

    public Guid UserId { get; private set; }
    public Guid? CourseId { get; private set; }
    public ProductType ProductType { get; private set; }
    public Money Amount { get; private set; } = null!;
    public string ReferenceNumber { get; private set; } = string.Empty;
    public PaymentStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }
    public Guid? ConfirmedByUserId { get; private set; }

    // Samo za kurs: plan placanja, upis, redni broj rate i rok. Za e-knjigu su null.
    public Guid? PlanId { get; private set; }
    public Guid? EnrollmentId { get; private set; }
    public int? InstallmentNumber { get; private set; }
    public DateTime? DueAt { get; private set; }

    private Payment() { }

    // E-knjiga (placa se odmah, bez roka). Iznos dolazi sa servera (Courses), nikad od klijenta.
    public static Payment Create(Guid userId, Guid? courseId, ProductType productType, Money amount)
    {
        if (userId == Guid.Empty)
            throw new PaymentsDomainException("User ID cannot be empty.");

        if (productType == ProductType.Course && (courseId == null || courseId == Guid.Empty))
            throw new PaymentsDomainException("Course ID is required when buying a course.");

        if (amount.IsZero())
            throw new PaymentsDomainException("Payment amount cannot be zero.");

        return new Payment
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CourseId = courseId,
            ProductType = productType,
            Amount = amount,
            ReferenceNumber = GenerateReferenceNumber(),
            Status = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
    }

    // Rata (ili cela suma) kursa iz plana.
    public static Payment ForInstallment(PaymentPlan plan, Installment installment, DateTime now)
    {
        if (installment.Amount <= 0)
            throw new PaymentsDomainException("Installment amount must be positive.");

        return new Payment
        {
            Id = Guid.NewGuid(),
            UserId = plan.UserId,
            CourseId = plan.CourseId,
            ProductType = ProductType.Course,
            Amount = new Money(installment.Amount, plan.Currency!),
            ReferenceNumber = GenerateReferenceNumber(),
            Status = PaymentStatus.Pending,
            CreatedAt = now,
            PlanId = plan.Id,
            EnrollmentId = plan.EnrollmentId,
            InstallmentNumber = installment.Number,
            DueAt = installment.DueAt
        };
    }

    // Poziv na broj po modelu 97: 2 kontrolne cifre + datum (yyMMdd) + 10 slucajnih cifara
    // (18 cifara). Kolona je jedinstvena, pa se retko poklapanje odbija pri snimanju.
    private static string GenerateReferenceNumber()
    {
        var number = $"{DateTime.UtcNow:yyMMdd}{Random.Shared.NextInt64(0, 10_000_000_000):D10}";
        return Mod97.ControlDigits(number) + number;
    }

    // Osoblje potvrdjuje uplatu po izvodu. I ponistena uplata moze da se potvrdi: novac je
    // mozda stigao pre otkazivanja upisa / promene nacina placanja (tada plan ide na pregled).
    public void Confirm(Guid confirmedByUserId)
    {
        if (confirmedByUserId == Guid.Empty)
            throw new PaymentsDomainException("Confirmed by user ID cannot be empty.");

        if (Status == PaymentStatus.Completed)
            throw new PaymentsDomainException("Payment is already confirmed.");

        Status = PaymentStatus.Completed;
        ConfirmedAt = DateTime.UtcNow;
        ConfirmedByUserId = confirmedByUserId;
    }

    public void Cancel()
    {
        if (Status != PaymentStatus.Pending)
            throw new PaymentsDomainException("Only payments in status Pending can be cancelled.");

        Status = PaymentStatus.Cancelled;
    }

    public void Reschedule(DateTime dueAt)
    {
        if (Status != PaymentStatus.Pending)
            throw new PaymentsDomainException("Only pending payments can be rescheduled.");

        DueAt = dueAt;
    }

    // Zakasnela = neplacena posle roka. Racuna se pri citanju (nema pozadinskog posla);
    // posledica je samo oznaka za osoblje, ucenik se ne izbacuje.
    public bool IsOverdue(DateTime now) => Status == PaymentStatus.Pending && DueAt.HasValue && DueAt.Value < now;

    public bool IsCompleted => Status == PaymentStatus.Completed;
}
