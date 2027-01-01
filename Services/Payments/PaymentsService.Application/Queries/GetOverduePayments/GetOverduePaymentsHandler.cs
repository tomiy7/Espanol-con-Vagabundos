using PaymentsService.Application.Interfaces;

namespace PaymentsService.Application.Queries.GetOverduePayments;

public sealed record GetOverduePaymentsQuery(Guid? CourseId, Guid? GroupId);

// Kontakt (ime, mejl, telefon) je null kad Auth ne odgovara ili korisnik vise ne postoji.
public sealed record OverduePaymentDto(
    Guid PaymentId, Guid PlanId, Guid UserId, Guid CourseId, Guid GroupId,
    string? FullName, string? Email, string? Phone,
    int? InstallmentNumber, decimal Amount, string Currency, string ReferenceNumber,
    DateTime DueAt, int DaysOverdue, DateTime? ReminderSentAt);

// Spisak za osoblje: ko kasni sa uplatom, najduze kasnjenje prvo.
public sealed class GetOverduePaymentsHandler
{
    private readonly IPlanPaymentQueries _payments;
    private readonly IUserDirectory _users;

    public GetOverduePaymentsHandler(IPlanPaymentQueries payments, IUserDirectory users)
    {
        _payments = payments;
        _users = users;
    }

    public async Task<List<OverduePaymentDto>> Handle(GetOverduePaymentsQuery query, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var overdue = await _payments.GetOverdueAsync(now, query.CourseId, query.GroupId, cancellationToken);
        var contacts = await _users.GetAsync(overdue.Select(o => o.Payment.UserId).Distinct().ToList(), cancellationToken);

        return overdue.Select(o =>
        {
            var p = o.Payment;
            var contact = contacts.GetValueOrDefault(p.UserId);
            return new OverduePaymentDto(
                p.Id, p.PlanId!.Value, p.UserId, p.CourseId!.Value, o.GroupId,
                contact?.FullName, contact?.Email, contact?.Phone,
                p.InstallmentNumber, p.Amount.Amount, p.Amount.Currency, p.ReferenceNumber,
                p.DueAt!.Value, (int)(now - p.DueAt.Value).TotalDays, p.OverdueReminderSentAt);
        }).ToList();
    }
}
