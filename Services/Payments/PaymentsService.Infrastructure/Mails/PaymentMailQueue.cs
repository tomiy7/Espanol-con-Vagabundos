using System.Text.Json;
using Messaging;
using Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Infrastructure.Data;
using PaymentsService.Infrastructure.Outbox;

namespace PaymentsService.Infrastructure.Mails;

public sealed class PaymentMailQueue(PaymentDbContext db) : IPaymentMailQueue
{
    // Najvise uplata po krugu; ostatak ide u sledecem.
    private const int BatchSize = 200;

    // Plan na pregledu se preskace: ucenik je verovatno platio po staroj uplatnici.
    private IQueryable<Payment> Unpaid =>
        from payment in db.Payments.AsNoTracking()
        join plan in db.PaymentPlans on payment.PlanId equals plan.Id
        where payment.Status == PaymentStatus.Pending && plan.Status == PlanStatus.Issued && !plan.NeedsReview
        select payment;

    public Task<List<Guid>> GetReadySlipsAsync(DateTime dueBefore, CancellationToken cancellationToken) =>
        Unpaid.Where(p => p.SlipSentAt == null
                && (p.InstallmentNumber == 1 || p.DueAt <= dueBefore
                    || db.Payments.Any(old => old.PlanId == p.PlanId && old.InstallmentNumber == p.InstallmentNumber
                        && old.Status == PaymentStatus.Cancelled && old.SlipSentAt != null)))
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.InstallmentNumber)
            .Take(BatchSize).Select(p => p.Id).ToListAsync(cancellationToken);

    public Task<List<Guid>> GetOverdueAsync(DateTime dueBefore, DateTime sentBefore, CancellationToken cancellationToken) =>
        Unpaid.Where(p => p.OverdueReminderSentAt == null && p.DueAt <= dueBefore && p.SlipSentAt <= sentBefore)
            .OrderBy(p => p.DueAt)
            .Take(BatchSize).Select(p => p.Id).ToListAsync(cancellationToken);

    public void EnqueueSlipReady(Payment payment, bool replaces) => Enqueue(new PaymentSlipReady(
        payment.Id, payment.PlanId!.Value, payment.UserId, payment.CourseId!.Value, replaces));

    public void EnqueueOverdue(Payment payment) => Enqueue(new PaymentOverdue(
        payment.Id, payment.PlanId!.Value, payment.UserId, payment.CourseId!.Value));

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        finally
        {
            // Sledeca uplata krece od cistog stanja iz baze.
            db.ChangeTracker.Clear();
        }
    }

    private void Enqueue(IntegrationEvent e) => db.OutboxMessages.Add(new OutboxMessage
    {
        Id = e.EventId,
        Type = EventEnvelope.TypeOf(e.GetType()),
        Payload = JsonSerializer.Serialize(e, e.GetType(), EventEnvelope.JsonOptions),
        OccurredAt = e.OccurredAt
    });
}
