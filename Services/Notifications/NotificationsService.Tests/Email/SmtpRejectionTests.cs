using MailKit.Net.Smtp;
using Messaging;
using NotificationsService.API.Email;
using NotificationsService.API.Options;
using NotificationsService.API.Templates;
using NotificationsService.Tests.Infrastructure;

namespace NotificationsService.Tests.Email;

// Koje SMTP greske se ponavljaju, a koje ne.
public class SmtpRejectionTests
{
    private static async Task<Exception?> Send(FakeSmtpServer server, string address = "ana@test.local")
    {
        var sender = new SmtpEmailSender(Microsoft.Extensions.Options.Options.Create(
            new SmtpOptions { Host = "127.0.0.1", Port = server.Port }));
        return await Record.ExceptionAsync(() =>
            sender.SendAsync(address, "Ana", new EmailMessage("Naslov", "<p>x</p>", "x"), CancellationToken.None));
    }

    [Theory]
    [InlineData("550 5.1.1 No such user")]
    [InlineData("501 Bad address")]
    [InlineData("553 Mailbox name not allowed")]
    public async Task Rejected_address_is_reported_as_such(string reply)
    {
        await using var server = new FakeSmtpServer(_ => reply);
        Assert.IsType<EmailRecipientRejectedException>(await Send(server));
    }

    [Theory]
    [InlineData("450 4.2.0 Greylisted")]
    [InlineData("451 Try again later")]
    public async Task Temporary_rejection_is_left_for_a_retry(string reply)
    {
        await using var server = new FakeSmtpServer(_ => reply);
        Assert.IsType<SmtpCommandException>(await Send(server));
    }

    [Fact]
    public async Task Relay_denied_is_permanent_but_not_a_bad_address()
    {
        await using var server = new FakeSmtpServer(_ => "554 5.7.1 Relay access denied");
        Assert.IsType<PermanentMessageException>(await Send(server));
    }

    [Theory]
    [InlineData("554 Message rejected")]
    [InlineData("550 Message rejected")]
    public async Task Rejected_content_is_permanent_but_not_a_bad_address(string reply)
    {
        await using var server = new FakeSmtpServer(onData: reply);
        Assert.IsType<PermanentMessageException>(await Send(server));
    }

    [Fact]
    public async Task Malformed_address_is_rejected_without_connecting()
    {
        await using var server = new FakeSmtpServer();
        Assert.IsType<EmailRecipientRejectedException>(await Send(server, "ana@"));
        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task Accepted_mail_does_not_throw()
    {
        await using var server = new FakeSmtpServer();
        Assert.Null(await Send(server));
        Assert.Equal("ana@test.local", Assert.Single(server.Accepted));
    }
}
