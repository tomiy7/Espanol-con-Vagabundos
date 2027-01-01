using Messaging;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NotificationsService.API.Data;
using NotificationsService.API.Email;
using NotificationsService.API.Recipients;
using NotificationsService.API.Templates;

namespace NotificationsService.API.Sending;

// Salje jedan mejl jednom primaocu za jedan dogadjaj, najvise jednom:
//  1. vec poslato (ili namerno preskoceno) za isti (dogadjaj, primalac, sablon) -> nista;
//  2. kontakt iz Auth-a (ili iz samog dogadjaja - knownContact, npr. mejlovi iz Auth-a);
//     nedostupan Auth -> izuzetak (poruka se ponavlja), nepostojeci korisnik ili bez
//     mejla -> zapis "Skipped", bez mejla;
//  3. zapis "Pending", slanje, zapis "Sent". Neuspelo slanje ostaje Pending sa greskom i
//     izuzetak ide dalje (ponavljanje, pa dead-letter);
//  4. trajno odbijena adresa -> zapis "Failed", bez izuzetka: ne ponavlja se, ne zadrzava
//     red, a ostali clanovi grupe iz istog dogadjaja dobijaju svoj mejl.
// Ako proces padne izmedju slanja i upisa "Sent", ponovljena poruka salje mejl jos jednom -
// redak slucaj, prihvacen (bolje dupli nego izgubljen mejl).
public sealed class Notifier
{
    private readonly NotificationsDbContext _db;
    private readonly IUserDirectory _users;
    private readonly IEmailSender _sender;
    private readonly ILogger<Notifier> _logger;

    public Notifier(NotificationsDbContext db, IUserDirectory users, IEmailSender sender, ILogger<Notifier> logger)
    {
        _db = db;
        _users = users;
        _sender = sender;
        _logger = logger;
    }

    public Task NotifyAsync(
        IntegrationEvent integrationEvent, Guid recipientUserId, string template,
        Func<UserContact, EmailMessage> compose, CancellationToken cancellationToken,
        UserContact? knownContact = null) =>
        NotifyAsync(integrationEvent, recipientUserId, template,
            (contact, _) => Task.FromResult<EmailMessage?>(compose(contact)), cancellationToken, knownContact);

    // Sadrzaj koji tek treba preuzeti (npr. uplatnica). null = mejl vise nije potreban -> "Skipped";
    // izuzetak = isto kao neuspelo slanje (poruka se ponavlja).
    public async Task NotifyAsync(
        IntegrationEvent integrationEvent, Guid recipientUserId, string template,
        Func<UserContact, CancellationToken, Task<EmailMessage?>> compose, CancellationToken cancellationToken,
        UserContact? knownContact = null)
    {
        var record = await _db.SentNotifications.SingleOrDefaultAsync(n =>
            n.EventId == integrationEvent.EventId && n.RecipientUserId == recipientUserId && n.Template == template,
            cancellationToken);

        if (record is { Status: NotificationStatus.Sent or NotificationStatus.Skipped or NotificationStatus.Failed })
        {
            _logger.LogInformation("Notification {Template} for event {EventId} was already handled, skipping.",
                template, integrationEvent.EventId);
            return;
        }

        var contact = knownContact ?? await _users.GetUserContactAsync(recipientUserId, cancellationToken);

        if (record is null)
        {
            record = new SentNotification
            {
                Id = Guid.NewGuid(),
                EventId = integrationEvent.EventId,
                EventType = integrationEvent.GetType().Name,
                RecipientUserId = recipientUserId,
                Template = template,
                Status = NotificationStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            _db.SentNotifications.Add(record);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Isti dogadjaj upravo obradjuje druga instanca - ona salje mejl.
                _logger.LogInformation("Notification {Template} for event {EventId} is handled elsewhere.",
                    template, integrationEvent.EventId);
                return;
            }
        }

        if (contact is null)
        {
            record.Status = NotificationStatus.Skipped;
            record.Error = "User does not exist or has no email address.";
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("No email address for user {UserId}, {Template} for event {EventId} was not sent.",
                recipientUserId, template, integrationEvent.EventId);
            return;
        }

        record.Email = contact.Email;
        record.Attempts++;
        try
        {
            if (await compose(contact, cancellationToken) is not { } message)
            {
                record.Status = NotificationStatus.Skipped;
                record.Error = "No longer needed.";
                await _db.SaveChangesAsync(CancellationToken.None);
                _logger.LogInformation("{Template} for event {EventId} is no longer needed, skipping.",
                    template, integrationEvent.EventId);
                return;
            }

            await _sender.SendAsync(contact.Email, contact.FullName, message, cancellationToken);
        }
        catch (EmailRecipientRejectedException e)
        {
            record.Status = NotificationStatus.Failed;
            record.Error = Truncate(e.Message);
            await _db.SaveChangesAsync(CancellationToken.None);
            _logger.LogError("Email address of user {UserId} was rejected, {Template} for event {EventId} was not sent.",
                recipientUserId, template, integrationEvent.EventId);
            return;
        }
        catch (Exception e)
        {
            record.Error = Truncate(e.Message);
            await _db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        record.Status = NotificationStatus.Sent;
        record.SentAt = DateTime.UtcNow;
        record.Error = null;
        await _db.SaveChangesAsync(CancellationToken.None);
        _logger.LogInformation("Sent {Template} to user {UserId} for event {EventId}.",
            template, recipientUserId, integrationEvent.EventId);
    }

    private static string Truncate(string error) => error.Length > 2000 ? error[..2000] : error;
}
