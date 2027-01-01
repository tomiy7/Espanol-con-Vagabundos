using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.Domain.Plans;

// Placanje kursa jednog upisa u jednoj grupi: odjednom ili u ratama. Nastaje kad je grupa
// potvrdjena (dogadjaj iz Groups-a), a uplate (rate) se izdaju kad je poznata cena.
// Upis ima najvise jedan aktivan plan. Kljuc je (upis, grupa): posle rasformiranog para isti
// upis moze u novi par i dobija novi plan, a premesten ucenik nosi isti plan u novu grupu.
// Uplate su posebni redovi (Payment), pa ih metode primaju kao listu.
public class PaymentPlan : AggregateRoot
{
    public Guid EnrollmentId { get; private set; }
    public Guid GroupId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid CourseId { get; private set; }

    // Tip upisa iz Groups-a (Individual, Pair, Group) - odredjuje koju cenu kursa placa.
    public string EnrollmentType { get; private set; } = string.Empty;

    public PlanKind Kind { get; private set; }
    public PlanStatus Status { get; private set; }

    // Iznos se zakljucava pri izdavanju: redovna cena, popust (akcije stizu kasnije) i ukupno.
    public string? Currency { get; private set; }
    public decimal? ListPrice { get; private set; }
    public decimal Discount { get; private set; }
    public decimal? Total { get; private set; }

    // Placeno je nesto za upis koji je otkazan / grupu koja je rasformirana: povracaj ili
    // prenos odlucuju profesori (dogovor), sistem samo oznacava.
    public bool NeedsReview { get; private set; }
    public string? ReviewReason { get; private set; }
    public Guid? ReviewResolvedByUserId { get; private set; }
    public string? ReviewResolution { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime? IssuedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }

    private PaymentPlan() { }

    public static PaymentPlan Create(
        Guid enrollmentId, Guid groupId, Guid userId, Guid courseId, string enrollmentType, PlanKind kind, DateTime now)
    {
        if (enrollmentId == Guid.Empty || groupId == Guid.Empty || userId == Guid.Empty || courseId == Guid.Empty)
            throw new PaymentsDomainException("Enrollment, group, user and course are required.");

        if (enrollmentType is not ("Individual" or "Pair" or "Group"))
            throw new PaymentsDomainException($"Unknown enrollment type '{enrollmentType}'.");

        if (!Enum.IsDefined(kind))
            throw new PaymentsDomainException("Plan kind is not valid.");

        return new PaymentPlan
        {
            Id = Guid.NewGuid(),
            EnrollmentId = enrollmentId,
            GroupId = groupId,
            UserId = userId,
            CourseId = courseId,
            EnrollmentType = enrollmentType,
            Kind = kind,
            Status = PlanStatus.AwaitingPrice,
            CreatedAt = now
        };
    }

    // Izdaje uplate kad je cena poznata. Vraca nove uplate (handler ih upisuje).
    public IReadOnlyList<Payment> Issue(
        decimal listPrice, string currency, DateTime firstLessonAt, ScheduleRules rules, DateTime now)
    {
        if (Status != PlanStatus.AwaitingPrice)
            throw new PaymentsDomainException($"Plan cannot be issued in status {Status}.");

        if (listPrice <= 0)
            throw new PaymentsDomainException("Course price must be positive.");

        if (currency != Money.Rsd)
            throw new PaymentsDomainException($"Only {Money.Rsd} payments are supported.");

        // Uplatnice su u celim dinarima, pa se i cena zaokruzuje jednom, ovde.
        var price = decimal.Round(listPrice, 0, MidpointRounding.AwayFromZero);
        var installments = PaymentSchedule.Calculate(price, Kind, firstLessonAt, now, rules);

        // Stanje se menja tek kad je raspored izracunat - greska ne ostavlja poluizdat plan.
        ListPrice = price;
        Discount = 0;
        Total = price;
        Currency = currency;
        IssuedAt = now;
        Status = PlanStatus.Issued;

        return installments.Select(i => Payment.ForInstallment(this, i, now)).ToList();
    }

    // Promena izbora posle potvrde grupe: samo dok nista nije placeno. Neplacene uplate se
    // ponistavaju i izdaju nove (isti ukupan iznos). Vraca nove uplate (prazno ako jos ceka cenu).
    public IReadOnlyList<Payment> ChangeKind(
        PlanKind kind, IReadOnlyList<Payment> payments, DateTime firstLessonAt, ScheduleRules rules, DateTime now)
    {
        if (!Enum.IsDefined(kind))
            throw new PaymentsDomainException("Plan kind is not valid.");

        if (Status == PlanStatus.Cancelled)
            throw new PaymentsDomainException("Plan is cancelled.");

        if (payments.Any(p => p.Status == PaymentStatus.Completed))
            throw new PlanHasPaymentsException();

        if (kind == Kind)
            return [];

        // Svaka promena ponistava uplatnice i izdaje nove; posle granice menja samo osoblje.
        if (payments.Count >= rules.MaxPaymentsPerPlan)
            throw new PaymentsDomainException("The payment plan was changed too many times; contact the school.");

        Kind = kind;
        if (Status == PlanStatus.AwaitingPrice)
            return [];

        foreach (var payment in payments.Where(p => p.Status == PaymentStatus.Pending))
            payment.Cancel();

        return CreatePayments(firstLessonAt, rules, now);
    }

    // Ucenik je premesten u drugu grupu istog kursa. Iznos, uplate i poziv na broj ostaju isti;
    // rokove posle toga racuna Reschedule po datumu nove grupe.
    public void MoveToGroup(Guid groupId)
    {
        if (groupId == Guid.Empty)
            throw new PaymentsDomainException("Group is required.");

        if (Status == PlanStatus.Cancelled)
            throw new PaymentsDomainException("Plan is cancelled.");

        GroupId = groupId;
    }

    // Datum prvog casa je pomeren: rokovi neplacenih uplata se racunaju ponovo
    // (minimalan rok se i dalje racuna od izdavanja te uplate).
    public void Reschedule(IReadOnlyList<Payment> payments, DateTime firstLessonAt, ScheduleRules rules)
    {
        if (Status != PlanStatus.Issued)
            return;

        foreach (var payment in payments.Where(p => p.Status == PaymentStatus.Pending && p.InstallmentNumber.HasValue))
            payment.Reschedule(PaymentSchedule.DueAt(payment.InstallmentNumber!.Value, firstLessonAt, payment.CreatedAt, rules));
    }

    // Upis otkazan ili grupa rasformirana. Neplacene uplate se ponistavaju; ako je nesto
    // vec placeno, plan se oznacava za pregled (odluka profesora: povracaj ili prenos).
    public void Cancel(IReadOnlyList<Payment> payments, string reason, DateTime now)
    {
        if (Status == PlanStatus.Cancelled)
            return;

        foreach (var payment in payments.Where(p => p.Status == PaymentStatus.Pending))
            payment.Cancel();

        if (payments.Any(p => p.Status == PaymentStatus.Completed))
        {
            NeedsReview = true;
            ReviewReason = reason;
        }

        Status = PlanStatus.Cancelled;
        CancelledAt = now;
    }

    // Osoblje je potvrdilo uplatu koja je vec bila ponistena (novac stigao posle otkazivanja
    // ili posle promene nacina placanja): odluku o povracaju ili prenosu donose profesori.
    public void FlagForReview(string reason)
    {
        NeedsReview = true;
        ReviewReason = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason;
        ReviewResolvedByUserId = null;
        ReviewResolution = null;
    }

    public const int MaxReasonLength = 200;
    public const int MaxResolutionLength = 1000;

    public void ResolveReview(Guid byUserId, string resolution)
    {
        if (!NeedsReview)
            throw new PaymentsDomainException("Plan does not need review.");

        if (string.IsNullOrWhiteSpace(resolution))
            throw new PaymentsDomainException("Resolution note is required.");

        if (resolution.Trim().Length > MaxResolutionLength)
            throw new PaymentsDomainException($"Resolution note can have at most {MaxResolutionLength} characters.");

        NeedsReview = false;
        ReviewResolvedByUserId = byUserId;
        ReviewResolution = resolution.Trim();
    }

    private IReadOnlyList<Payment> CreatePayments(DateTime firstLessonAt, ScheduleRules rules, DateTime now) =>
        PaymentSchedule.Calculate(Total!.Value, Kind, firstLessonAt, now, rules)
            .Select(i => Payment.ForInstallment(this, i, now))
            .ToList();
}

// Promena izbora nije moguca jer je deo vec placen (API: 409).
public sealed class PlanHasPaymentsException()
    : PaymentsDomainException("Part of this plan is already paid; the plan can no longer be changed.");
