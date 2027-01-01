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

    // Iznos se zakljucava pri izdavanju: redovna cena, popust (akcija) i ukupno.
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

    // Kad se ucenik upisao na kurs; nepoznato za planove nastale pre ovog polja.
    public DateTime? EnrolledAt { get; private set; }

    // Trenutak po kom se bira akcija.
    public DateTime PromotionAt => EnrolledAt ?? CreatedAt;

    public DateTime? IssuedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }

    private PaymentPlan() { }

    public static PaymentPlan Create(
        Guid enrollmentId, Guid groupId, Guid userId, Guid courseId, string enrollmentType, PlanKind kind, DateTime now,
        DateTime? enrolledAt = null)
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
            CreatedAt = now,
            EnrolledAt = enrolledAt
        };
    }

    // Izdaje uplate kad je cena poznata. Vraca nove uplate (handler ih upisuje).
    public IReadOnlyList<Payment> Issue(
        decimal listPrice, string currency, DateTime firstLessonAt, ScheduleRules rules, DateTime now, decimal discount = 0)
    {
        if (Status != PlanStatus.AwaitingPrice)
            throw new PaymentsDomainException($"Plan cannot be issued in status {Status}.");

        if (listPrice <= 0)
            throw new PaymentsDomainException("Course price must be positive.");

        if (currency != Money.Rsd)
            throw new PaymentsDomainException($"Only {Money.Rsd} payments are supported.");

        // Uplatnice su u celim dinarima, pa se i cena zaokruzuje jednom, ovde.
        var price = decimal.Round(listPrice, 0, MidpointRounding.AwayFromZero);
        if (discount < 0 || (discount > 0 && discount >= price))
            throw new PaymentsDomainException("Discount must be lower than the course price.");

        var total = price - discount;
        var installments = PaymentSchedule.Calculate(total, Kind, firstLessonAt, now, rules);

        // Stanje se menja tek kad je raspored izracunat - greska ne ostavlja poluizdat plan.
        ListPrice = price;
        Discount = discount;
        Total = total;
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

    public const int MaxReissueDueDays = 365;

    // Osoblje izdaje ratu ponovo (istekla, ponistena, izgubljena): isti iznos i redni broj, nov
    // poziv na broj, a stara neplacena uplatnica se ponistava. Moze samo za poslednju uplatnicu te
    // rate, pa se posle promene nacina placanja ne vracaju iznosi koji vise ne vaze.
    public Payment Reissue(
        Payment payment, IReadOnlyList<Payment> payments, DateTime? dueAt, ScheduleRules rules, DateTime now)
    {
        if (payment.PlanId != Id || payment.InstallmentNumber is not { } number)
            throw new PaymentsDomainException("Payment does not belong to this plan.");

        if (Status != PlanStatus.Issued)
            throw new PaymentsDomainException("Payments can be reissued only for an active plan.");

        if (payment.Status == PaymentStatus.Completed)
            throw new PaymentsDomainException("Payment is already confirmed.");

        var others = payments.Where(p => p.Id != payment.Id).ToList();
        var valid = others.Where(p => p.Status is PaymentStatus.Pending or PaymentStatus.Completed).ToList();
        if (valid.Any(p => p.InstallmentNumber == number))
            throw new PaymentsDomainException("This installment already has a valid payment.");

        if ((Kind == PlanKind.Full && number != 1)
            || others.Any(p => p.InstallmentNumber == number && p.CreatedAt > payment.CreatedAt))
            throw new PaymentsDomainException("Only the latest payment slip of an installment can be reissued.");

        if (valid.Sum(p => p.Amount.Amount) + payment.Amount.Amount > Total)
            throw new PaymentsDomainException("Reissuing this payment would exceed the plan total.");

        if (dueAt is { } chosen && (chosen <= now || chosen > now.AddDays(MaxReissueDueDays)))
            throw new PaymentsDomainException($"The deadline must be in the future, at most {MaxReissueDueDays} days from now.");

        var earliest = now.AddDays(rules.MinDaysToPay);
        var due = dueAt ?? (payment.DueAt > earliest ? payment.DueAt.Value : earliest);

        if (payment.Status == PaymentStatus.Pending)
            payment.Cancel();

        return Payment.ForInstallment(this, new Installment(number, payment.Amount.Amount, due), now,
            dueAtFixed: dueAt is not null || payment.DueAtFixed);
    }

    // Novac je stigao po uplatnici koja je vec bila ponistena, a ucenik mozda ima novu. Uplate
    // koje bi se sada placale dvaput se ponistavaju: nova uplatnica iste rate i sve preko ukupnog
    // iznosa. Ako je placen samo deo onoga sto je ponisteno (stara rata, a nova je za ceo iznos),
    // vraca uplatu za ostatak. Plan ide na pregled, pa se do odluke nista ne salje uceniku.
    public Payment? AcceptLatePayment(Payment paid, IReadOnlyList<Payment> payments, DateTime now)
    {
        if (paid.PlanId != Id || !paid.IsCompleted)
            throw new PaymentsDomainException("Only a confirmed payment of this plan can be accepted.");

        FlagForReview("A cancelled payment slip was paid");
        if (Status != PlanStatus.Issued)
            return null;

        var others = payments.Where(p => p.Id != paid.Id).ToList();
        var completed = paid.Amount.Amount + others.Where(p => p.IsCompleted).Sum(p => p.Amount.Amount);
        var pending = others.Where(p => p.Status == PaymentStatus.Pending)
            .OrderByDescending(p => p.InstallmentNumber == paid.InstallmentNumber)
            .ThenByDescending(p => p.InstallmentNumber).ToList();

        var owed = pending.Sum(p => p.Amount.Amount);
        var cancelled = new List<Payment>();
        foreach (var payment in pending)
        {
            if (payment.InstallmentNumber != paid.InstallmentNumber && completed + owed <= Total)
                continue;

            payment.Cancel();
            owed -= payment.Amount.Amount;
            cancelled.Add(payment);
        }

        var rest = Math.Min(cancelled.Sum(p => p.Amount.Amount) - paid.Amount.Amount, Total!.Value - completed - owed);
        if (rest <= 0)
            return null;

        // Placeno je u delovima, ma sta da je bilo izabrano.
        Kind = PlanKind.Installments;
        var replaced = cancelled[0];
        return Payment.ForInstallment(
            this, new Installment(paid.InstallmentNumber == 1 ? 2 : 1, rest, replaced.DueAt!.Value), now, replaced.DueAtFixed);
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
