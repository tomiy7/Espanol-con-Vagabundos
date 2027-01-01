using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;

namespace PaymentsService.Application.Plans;

public sealed class PaymentMailOptions
{
    public const string SectionName = "Payments:Mails";

    // Koliko cesto se traze uplate za koje treba poslati mejl.
    public int IntervalSeconds { get; set; } = 60;

    // Uplatnica za drugu ratu ide toliko dana pre roka.
    public int SecondSlipDaysBeforeDue { get; set; } = 7;

    // Podsetnik ide toliko dana posle roka (uplate se potvrdjuju rucno, po izvodu), a najmanje
    // toliko i od slanja uplatnice.
    public int ReminderDaysAfterDue { get; set; } = 2;

    public bool IsValid() => IntervalSeconds > 0 && SecondSlipDaysBeforeDue >= 0 && ReminderDaysAfterDue >= 0;
}

// Nalazi uplate za koje treba poslati mejl i najavljuje ih (poruka za Notifications). Svaka
// uplata se snima posebno, zajedno sa svojom porukom: ako je neko u medjuvremenu potvrdio ili
// drugi proces vec najavio, snimanje ne uspe i poruke nema.
public sealed class PaymentMailsHandler
{
    private readonly IPaymentMailQueue _queue;
    private readonly IPaymentRepository _payments;
    private readonly IPlanPaymentQueries _planPayments;
    private readonly ISlipAvailability _slips;
    private readonly PaymentMailOptions _options;
    private readonly ILogger<PaymentMailsHandler> _logger;

    public PaymentMailsHandler(
        IPaymentMailQueue queue, IPaymentRepository payments, IPlanPaymentQueries planPayments,
        ISlipAvailability slips, IOptions<PaymentMailOptions> options, ILogger<PaymentMailsHandler> logger)
    {
        _queue = queue;
        _payments = payments;
        _planPayments = planPayments;
        _slips = slips;
        _options = options.Value;
        _logger = logger;
    }

    public async Task Handle(CancellationToken cancellationToken)
    {
        // Bez racuna ili kljuca Notifications ne bi mogao da preuzme uplatnicu: uplate cekaju.
        if (!_slips.Available)
            return;

        var now = DateTime.UtcNow;
        var slips = 0;
        foreach (var id in await _queue.GetReadySlipsAsync(now.AddDays(_options.SecondSlipDaysBeforeDue), cancellationToken))
        {
            if (await _payments.GetByIdAsync(id) is not { Status: PaymentStatus.Pending, SlipSentAt: null, PlanId: { } planId } payment)
                continue;

            var replaces = (await _planPayments.GetByPlanAsync(planId, cancellationToken)).Any(old => IsReplacedBy(old, payment));
            payment.MarkSlipSent(now);
            _queue.EnqueueSlipReady(payment, replaces);
            if (await _queue.TrySaveAsync(cancellationToken))
                slips++;
        }

        var reminders = 0;
        var cutoff = now.AddDays(-_options.ReminderDaysAfterDue);
        foreach (var id in await _queue.GetOverdueAsync(cutoff, cutoff, cancellationToken))
        {
            if (await _payments.GetByIdAsync(id) is not { Status: PaymentStatus.Pending, OverdueReminderSentAt: null } payment)
                continue;

            payment.MarkOverdueReminderSent(now);
            _queue.EnqueueOverdue(payment);
            if (await _queue.TrySaveAsync(cancellationToken))
                reminders++;
        }

        if (slips + reminders > 0)
            _logger.LogInformation("Announced {Slips} payment slip(s) and {Reminders} reminder(s)", slips, reminders);
    }

    // Ucenik vec ima mejl sa uplatnicom koja vise ne vazi. Uz drugu ratu se pominje samo stara
    // druga rata; sve ostalo je vec receno uz prvu.
    private static bool IsReplacedBy(Payment old, Payment payment) =>
        old.Status == PaymentStatus.Cancelled && old.SlipSentAt is not null
        && (payment.InstallmentNumber == 1 || old.InstallmentNumber == payment.InstallmentNumber);
}
