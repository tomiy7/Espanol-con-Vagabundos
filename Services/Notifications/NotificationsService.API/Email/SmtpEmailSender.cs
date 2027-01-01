using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Messaging;
using Microsoft.Extensions.Options;
using MimeKit;
using NotificationsService.API.Options;
using NotificationsService.API.Templates;

namespace NotificationsService.API.Email;

public interface IEmailSender
{
    Task SendAsync(string toAddress, string? toName, EmailMessage message, CancellationToken cancellationToken);
}

// Adresa primaoca je neispravna ili je SMTP server trajno odbija.
public sealed class EmailRecipientRejectedException(string message, Exception innerException)
    : Exception(message, innerException);

// Slanje preko SMTP-a (lokalno Mailpit, u produkciji bilo koji SMTP provajder).
// Prolazna greska (nedostupan server, 4xx) ide dalje: potrosac poruka ponavlja, pa dead-letter.
// Trajna (5xx) se ne ponavlja: losa adresa -> EmailRecipientRejectedException, sve ostalo
// (odbijen posiljalac ili sadrzaj, zabranjen relay) -> PermanentMessageException, pa poruka
// ostaje u dead-letter redu i moze da se vrati kad se uzrok popravi.
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;

    public SmtpEmailSender(IOptions<SmtpOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendAsync(string toAddress, string? toName, EmailMessage message, CancellationToken cancellationToken)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        try
        {
            mime.To.Add(new MailboxAddress(toName ?? string.Empty, toAddress));
        }
        catch (ParseException e)
        {
            throw new EmailRecipientRejectedException("The email address is invalid.", e);
        }
        mime.Subject = message.Subject;
        var body = new BodyBuilder { HtmlBody = message.Html, TextBody = message.Text };
        if (message.Attachment is { } file)
            body.Attachments.Add(file.FileName, file.Content, ContentType.Parse(file.ContentType));
        mime.Body = body.ToMessageBody();

        using var client = new SmtpClient { Timeout = 15_000 };
        var security = SecurityFor(_options);
        await client.ConnectAsync(_options.Host, _options.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(_options.UserName))
            await client.AuthenticateAsync(_options.UserName, _options.Password ?? string.Empty, cancellationToken);
        try
        {
            await client.SendAsync(FormatOptions.Default, new SendRequest(mime), cancellationToken);
        }
        catch (SmtpCommandException e) when (IsRejectedAddress(e.ErrorCode, (int)e.StatusCode))
        {
            throw new EmailRecipientRejectedException(e.Message, e);
        }
        catch (SmtpCommandException e) when ((int)e.StatusCode >= 500)
        {
            throw new PermanentMessageException(e.Message, e);
        }
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    // Odgovori na RCPT TO koji govore o samoj adresi: 501 i 553 (neispravna), 550 i 551 (ne
    // postoji), 556 (domen ne prima postu). Ostali 5xx (npr. 554 relay) su problem podesavanja.
    public static bool IsRejectedAddress(SmtpErrorCode error, int status) =>
        error == SmtpErrorCode.RecipientNotAccepted && status is (501 or 550 or 551 or 553 or 556);

    // Port 465 trazi TLS odmah na pocetku veze, ostali portovi (587) prelaze na TLS posle
    // pozdrava (STARTTLS). Bez SSL-a samo lokalno (Mailpit).
    public static SecureSocketOptions SecurityFor(SmtpOptions options) => options switch
    {
        { UseSsl: false } => SecureSocketOptions.None,
        { Port: 465 } => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTls
    };
}
