using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application.Commands;

public sealed record ReissuePaymentCommand(Guid PaymentId, Guid StaffUserId, DateTime? DueAt);

// Ponovno izdavanje rate kursa (pravila su u PaymentPlan.Reissue). E-knjiga nema plan: ucenik
// posle ponistene uplate sam pravi novu.
public sealed class ReissuePaymentHandler
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentPlanRepository _plans;
    private readonly IPlanPaymentQueries _planPayments;
    private readonly IAuditTrail _audit;
    private readonly ScheduleRules _rules;

    public ReissuePaymentHandler(
        IPaymentRepository payments, IPaymentPlanRepository plans, IPlanPaymentQueries planPayments,
        IAuditTrail audit, IOptions<ScheduleRules> rules)
    {
        _payments = payments;
        _plans = plans;
        _planPayments = planPayments;
        _audit = audit;
        _rules = rules.Value;
    }

    public async Task<PaymentDto> Handle(ReissuePaymentCommand command, CancellationToken cancellationToken)
    {
        // Plan se cita PRE uplate: njegov xmin tada pokriva i stanje uplate. Obrnutim redom bi
        // potvrda izmedju dva citanja prosla neprimeceno i ista rata bi bila izdata jos jednom.
        var planId = await _planPayments.GetPlanIdAsync(command.PaymentId, cancellationToken);
        var plan = planId is { } id ? await _plans.GetByIdAsync(id) ?? throw NotFoundException.Plan() : null;
        var payment = await _payments.GetByIdAsync(command.PaymentId) ?? throw NotFoundException.Payment();
        if (plan is null)
            throw new PaymentsDomainException("Only course payments can be reissued.");

        var now = DateTime.UtcNow;
        var fresh = plan.Reissue(
            payment, await _planPayments.GetByPlanAsync(plan.Id, cancellationToken), UtcDates.AsUtc(command.DueAt), _rules, now);
        await _payments.AddAsync(fresh);

        // Red plana se uvek menja (xmin): od istovremenih zahteva prolazi samo jedan, i kad je
        // stara uplata vec ponistena pa se ona sama ne menja.
        _plans.Update(plan);
        _audit.Add(command.StaffUserId, "ReissuePayment", "Payment", payment.Id,
            $"newPaymentId={fresh.Id}, dueAt={fresh.DueAt:O}");

        cancellationToken.ThrowIfCancellationRequested();
        await _payments.SaveChangesAsync();
        return PaymentDto.From(fresh, now);
    }
}
