using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Promotions;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.Application.Commands;

public sealed record ConfirmPaymentCommand(Guid PaymentId, Guid ConfirmedByUserId);

public sealed record CancelPaymentCommand(Guid PaymentId, Guid RequestingUserId, bool IsStaff);

public sealed record CreateEbookPaymentCommand(Guid UserId, Guid CourseId, string PayerName);

public sealed record EbookPaymentResult(Payment Payment, string Purpose, bool AlreadyExisted);

// Potvrda i ponistavanje pojedinacne uplate, i kupovina e-knjige (placa se odmah).
public sealed class PaymentCommands
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentPlanRepository _plans;
    private readonly IPlanPaymentQueries _planPayments;
    private readonly ICoursePricing _pricing;
    private readonly IPromotionRepository _promotions;
    private readonly IAuditTrail _audit;

    public PaymentCommands(
        IPaymentRepository payments, IPaymentPlanRepository plans, IPlanPaymentQueries planPayments,
        ICoursePricing pricing, IPromotionRepository promotions, IAuditTrail audit)
    {
        _payments = payments;
        _plans = plans;
        _planPayments = planPayments;
        _pricing = pricing;
        _promotions = promotions;
        _audit = audit;
    }

    // Osoblje (profesor ili admin) potvrdjuje uplatu po izvodu (poziv na broj). Ako je uplata
    // vec bila ponistena (upis otkazan, promenjen nacin placanja), novac je ipak stigao:
    // plan ide na pregled, a povracaj ili prenos odlucuju profesori. Nove uplatnice koje bi naplatile
    // isto se ponistavaju u istom snimanju (PaymentPlan.AcceptLatePayment).
    public async Task Handle(ConfirmPaymentCommand command, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(command.PaymentId) ?? throw NotFoundException.Payment();
        var wasCancelled = payment.Status != PaymentStatus.Pending;

        payment.Confirm(command.ConfirmedByUserId);

        if (wasCancelled && payment.PlanId is { } planId && await _plans.GetByIdAsync(planId) is { } plan)
        {
            var rest = plan.AcceptLatePayment(
                payment, await _planPayments.GetByPlanAsync(planId, cancellationToken), DateTime.UtcNow);
            if (rest is not null)
                await _payments.AddAsync(rest);

            // Red plana se uvek menja (xmin), i kad je plan vec na pregledu: istovremeno ponovno
            // izdavanje iste uplatnice tada ne prolazi.
            _plans.Update(plan);
        }

        // Ucenik je platio po staroj uplatnici za e-knjigu: nova bi naplatila istu knjigu jos jednom.
        if (wasCancelled && payment.ProductType == ProductType.Ebook)
        {
            foreach (var other in (await _payments.GetByUserIdAsync(payment.UserId)).Where(p =>
                         p.ProductType == ProductType.Ebook && p.CourseId == payment.CourseId && p.Status == PaymentStatus.Pending))
                other.Cancel();
        }

        _audit.Add(command.ConfirmedByUserId, "ConfirmPayment", "Payment", payment.Id, wasCancelled ? "wasCancelled=true" : null);

        cancellationToken.ThrowIfCancellationRequested();
        await _payments.SaveChangesAsync();
    }

    // Osoblje ponistava bilo koju neplacenu uplatu. Ucenik samo svoju neplacenu uplatu za
    // e-knjigu; rate kursa prate upis (otkazivanje upisa ih ponistava).
    public async Task Handle(CancelPaymentCommand command, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(command.PaymentId);
        if (payment is null || (!command.IsStaff && payment.UserId != command.RequestingUserId))
            throw NotFoundException.Payment();

        if (!command.IsStaff && payment.ProductType == ProductType.Course)
            throw new PaymentsDomainException("Course payments are cancelled together with the enrollment.");

        payment.Cancel();
        _audit.Add(command.RequestingUserId, "CancelPayment", "Payment", payment.Id);

        cancellationToken.ThrowIfCancellationRequested();
        await _payments.SaveChangesAsync();
    }

    // E-knjiga: cena sa servera (Courses). Ako vec postoji neplacena uplata za istu e-knjigu,
    // vraca se ona (da korisnik moze ponovo da preuzme uplatnicu).
    public async Task<EbookPaymentResult> Handle(CreateEbookPaymentCommand command, CancellationToken cancellationToken)
    {
        if (command.CourseId == Guid.Empty)
            throw new PaymentsDomainException("Course ID is required.");

        if (await _plans.UserHasActiveCoursePlanAsync(command.UserId, command.CourseId, cancellationToken))
            throw new AlreadyOwnedException("The course already includes this e-book.");

        var existing = (await _payments.GetByUserIdAsync(command.UserId))
            .Where(p => p.ProductType == ProductType.Ebook && p.CourseId == command.CourseId)
            .ToList();
        if (existing.Any(p => p.Status == PaymentStatus.Completed))
            throw new AlreadyOwnedException("This e-book is already paid.");

        if (existing.FirstOrDefault(p => p.Status == PaymentStatus.Pending) is { } pending)
            return new EbookPaymentResult(pending, Purpose, AlreadyExisted: true);

        var prices = await _pricing.GetAsync(command.CourseId, cancellationToken) ?? throw NotFoundException.Course();
        if (prices.Ebook is not > 0)
            throw new PaymentsDomainException("This e-book is not for sale.");

        if (prices.Currency != Money.Rsd)
            throw new PaymentsDomainException($"Only {Money.Rsd} payments are supported.");

        var price = DiscountedPrice.Calculate(prices.Ebook.Value, command.CourseId, PriceType.Ebook,
            await _promotions.GetAllAsync(cancellationToken), DateTime.UtcNow);
        var payment = Payment.Create(command.UserId, command.CourseId, ProductType.Ebook, new Money(price.Total, prices.Currency));
        await _payments.AddAsync(payment);

        cancellationToken.ThrowIfCancellationRequested();
        await _payments.SaveChangesAsync();
        return new EbookPaymentResult(payment, Purpose, AlreadyExisted: false);
    }

    private static string Purpose => SlipPurpose.Ebook;
}
