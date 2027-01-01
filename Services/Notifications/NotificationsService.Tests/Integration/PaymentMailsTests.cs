using Messaging.Contracts;
using NotificationsService.API.Data;
using NotificationsService.Tests.Infrastructure;

namespace NotificationsService.Tests.Integration;

// Uplatnica i podsetnik: podaci i PDF se uzimaju od Payments-a u trenutku slanja.
[Collection(NotificationsCollection.Name)]
public class PaymentMailsTests(NotificationsFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task Publish(params Messaging.IntegrationEvent[] events)
    {
        await using var bus = await TestBus.ConnectAsync();
        foreach (var e in events) await bus.PublishAsync(e);
    }

    [IntegrationTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Slip_mail_has_the_data_and_the_pdf(bool replaces)
    {
        var student = factory.Users.Add("Ana");
        var course = factory.Courses.Add("Španski A1");
        await Publish(new PaymentSlipReady(factory.Payments.AddPending(12500), Guid.NewGuid(), student.UserId, course, replaces));

        var mail = Assert.Single(await factory.Mail.WaitForAsync(student.Email, 1));
        foreach (var part in new[] { "Zdravo Ana", "„Španski A1“", "12.500 RSD", "27. 1. 2027.", "260-0056010016113-79", "97 11261230123456789", "Kurs španskog jezika", "http://front.test" })
            Assert.Contains(part, mail.Text);
        Assert.Equal(replaces, mail.Text.Contains("ne koristi"));
        var pdf = Assert.Single(await factory.Mail.AttachmentsAsync(mail.Id));
        Assert.Equal(("uplatnica-11261230123456789.pdf", "application/pdf"), (pdf.FileName, pdf.ContentType));
        Assert.Equal(FakePayments.Pdf, pdf.Content);
        Assert.Equal(["Ana"], factory.Payments.PayerNames);
    }

    [IntegrationFact]
    public async Task Reminder_says_what_to_do_if_it_is_already_paid()
    {
        var student = factory.Users.Add("Ana");
        await Publish(new PaymentOverdue(factory.Payments.AddPending(), Guid.NewGuid(), student.UserId, Guid.NewGuid()));

        var mail = Assert.Single(await factory.Mail.WaitForAsync(student.Email, 1));
        Assert.Contains("8.000 RSD", mail.Text);
        Assert.Contains("Ako si već platio/la, zanemari ovaj mejl", mail.Text);
        Assert.Single(await factory.Mail.AttachmentsAsync(mail.Id));
    }

    [IntegrationFact]
    public async Task Payment_confirmed_in_the_meantime_gets_no_mail()
    {
        var student = factory.Users.Add("Ana");
        var next = factory.Users.Add("Marko");
        await Publish(new PaymentSlipReady(Guid.NewGuid(), Guid.NewGuid(), student.UserId, Guid.NewGuid(), false),
            new PaymentOverdue(Guid.NewGuid(), Guid.NewGuid(), student.UserId, Guid.NewGuid()),
            new PaymentSlipReady(factory.Payments.AddPending(), Guid.NewGuid(), next.UserId, Guid.NewGuid(), false));

        await factory.Mail.WaitForAsync(next.Email, 1);
        Assert.Empty(await factory.Mail.ToAsync(student.Email));
        Assert.All(factory.Sent().Where(n => n.RecipientUserId == student.UserId), n => Assert.Equal(NotificationStatus.Skipped, n.Status));
    }

    [IntegrationFact]
    public async Task Mail_arrives_once_when_payments_comes_back_and_a_repeated_event_sends_nothing()
    {
        var student = factory.Users.Add("Ana");
        var next = factory.Users.Add("Marko");
        factory.Payments.FailNext(2);
        var e = new PaymentSlipReady(factory.Payments.AddPending(), Guid.NewGuid(), student.UserId, Guid.NewGuid(), false);
        await Publish(e, e, new PaymentSlipReady(factory.Payments.AddPending(), Guid.NewGuid(), next.UserId, Guid.NewGuid(), false));

        await factory.Mail.WaitForAsync(next.Email, 1, seconds: 40);
        Assert.Single(await factory.Mail.ToAsync(student.Email));
    }
}
