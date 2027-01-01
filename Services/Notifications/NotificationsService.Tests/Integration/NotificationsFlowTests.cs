using Messaging.Contracts;
using NotificationsService.API.Data;
using NotificationsService.API.Options;
using NotificationsService.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace NotificationsService.Tests.Integration;

// Ceo put: poruka na RabbitMQ -> handler -> mejl u Mailpit-u, uz evidenciju u bazi.
[Collection(NotificationsCollection.Name)]
public class NotificationsFlowTests : IAsyncLifetime
{
    private readonly NotificationsFactory _factory;

    public NotificationsFlowTests(NotificationsFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task Publish(params Messaging.IntegrationEvent[] events)
    {
        await using var bus = await TestBus.ConnectAsync();
        foreach (var e in events) await bus.PublishAsync(e);
    }

    [IntegrationFact]
    public async Task Partner_invitation_mail_has_the_link_and_the_inviter()
    {
        var inviter = _factory.Users.Add("Marko");
        var course = _factory.Courses.Add("Španski A1");
        // Pozvani nema nalog: Auth ga ne zna, a adresa dolazi iz dogadjaja.
        var inviteeEmail = $"nova.osoba.{Guid.NewGuid():N}@test.local";
        var invitationId = Guid.NewGuid();

        await Publish(new PartnerInvited(invitationId, inviter.UserId, inviteeEmail, course, "tok-123",
            DateTime.UtcNow.AddDays(5)));

        var mail = Assert.Single(await _factory.Mail.WaitForAsync(inviteeEmail, 1));
        Assert.Equal("Poziv za učenje u paru", mail.Subject);
        Assert.Contains("Zdravo,", mail.Text);
        Assert.Contains("Ako nemaš nalog, registruj se ovim mejlom.", mail.Text);
        Assert.Contains("Marko", mail.Text);
        Assert.Contains("„Španski A1“", mail.Text);
        Assert.Contains("http://front.test/invitations/tok-123", mail.Text);
        Assert.Empty(await _factory.Mail.ToAsync(inviter.Email));

        var record = Assert.Single(_factory.Sent());
        Assert.Equal(NotificationStatus.Sent, record.Status);
        Assert.Equal(inviteeEmail, record.Email);
        Assert.Equal(invitationId, record.RecipientUserId);
    }

    [IntegrationFact]
    public async Task Old_invitation_message_without_an_email_is_skipped_and_does_not_block_the_queue()
    {
        var inviter = _factory.Users.Add("Marko");
        var next = _factory.Users.Add("Ana");
        var course = _factory.Courses.Add("A1");

        await Publish(
            new PartnerInvited(Guid.NewGuid(), inviter.UserId, null, course, "tok-old", DateTime.UtcNow.AddDays(5)),
            new EnrollmentCompleted(Guid.NewGuid(), next.UserId, course));

        await _factory.Mail.WaitForAsync(next.Email, 1);
        Assert.Equal(next.Email, Assert.Single(_factory.Sent()).Email);
    }

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Moved_member_gets_the_new_schedule_and_the_first_lesson_only_when_it_is_known(bool confirmed)
    {
        var student = _factory.Users.Add("Ana");
        var course = _factory.Courses.Add("Španski A1");
        DateTime? firstLesson = confirmed ? new DateTime(2027, 1, 11, 17, 0, 0, DateTimeKind.Utc) : null;

        await Publish(new MemberMoved(Guid.NewGuid(), student.UserId, course, Guid.NewGuid(), Guid.NewGuid(), "Full", firstLesson,
            [new GroupSlotInfo(DayOfWeek.Tuesday, new TimeOnly(19, 30))]));

        var mail = Assert.Single(await _factory.Mail.WaitForAsync(student.Email, 1));
        Assert.Equal("Premešten/a si u drugu grupu", mail.Subject);
        Assert.Contains("„Španski A1“", mail.Text);
        Assert.Contains("utorak u 19:30", mail.Text);
        Assert.Equal(confirmed, mail.Text.Contains("Prvi čas: 11. 1. 2027. u 18:00"));
    }

    [IntegrationFact]
    public async Task The_same_event_delivered_twice_sends_one_mail()
    {
        var student = _factory.Users.Add("Ana");
        var e = new EnrollmentCompleted(Guid.NewGuid(), student.UserId, _factory.Courses.Add("A1"));

        await Publish(e, e);

        var mails = await _factory.Mail.WaitForAsync(student.Email, 1);
        await Task.Delay(1000);
        Assert.Single(await _factory.Mail.ToAsync(student.Email));
        Assert.Single(_factory.Sent());
        Assert.Single(mails);
    }

    [IntegrationFact]
    public async Task Group_start_mails_every_member_with_the_schedule()
    {
        var students = new[] { _factory.Users.Add("Ana"), _factory.Users.Add("Ivan"), _factory.Users.Add("Mila") };
        var course = _factory.Courses.Add("A2");

        await Publish(new GroupStarted(Guid.NewGuid(), course, DateTime.UtcNow, new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc))
        {
            GroupType = "Group",
            Members = students.Select(s => new GroupMemberInfo(Guid.NewGuid(), s.UserId)).ToList(),
            Slots = [new GroupSlotInfo(DayOfWeek.Monday, new TimeOnly(18, 0)), new GroupSlotInfo(DayOfWeek.Wednesday, new TimeOnly(18, 0))]
        });

        foreach (var student in students)
        {
            var mail = Assert.Single(await _factory.Mail.WaitForAsync(student.Email, 1));
            Assert.Equal("Kurs počinje", mail.Subject);
            Assert.Contains($"Zdravo {student.FullName}", mail.Text);
            Assert.Contains("ponedeljak u 18:00", mail.Text);
            Assert.Contains("sreda u 18:00", mail.Text);
        }
    }

    [IntegrationFact]
    public async Task Moved_first_lesson_mails_every_member_the_new_time()
    {
        var students = new[] { _factory.Users.Add("Ana"), _factory.Users.Add("Ivan") };
        var course = _factory.Courses.Add("A2");

        await Publish(new FirstLessonRescheduled(Guid.NewGuid(), course,
            new DateTime(2026, 12, 1, 17, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 8, 17, 0, 0, DateTimeKind.Utc),
            students.Select(s => new GroupMemberInfo(Guid.NewGuid(), s.UserId)).ToList()));

        foreach (var student in students)
        {
            var mail = Assert.Single(await _factory.Mail.WaitForAsync(student.Email, 1));
            Assert.Equal("Prvi čas je pomeren", mail.Subject);
            Assert.Contains("8. 12. 2026. u 18:00", mail.Text);
        }
    }

    [IntegrationFact]
    public async Task Ready_mail_goes_only_to_real_groups_not_to_pairs_or_individuals()
    {
        var pairMember = _factory.Users.Add("Ana");
        var groupMember = _factory.Users.Add("Ivan");
        var course = _factory.Courses.Add("A1");

        await Publish(
            new GroupBecameReady(Guid.NewGuid(), course, "Pair", [])
                { Members = [new GroupMemberInfo(Guid.NewGuid(), pairMember.UserId)] },
            new GroupBecameReady(Guid.NewGuid(), course, "Group", [])
                { Members = [new GroupMemberInfo(Guid.NewGuid(), groupMember.UserId)] });

        await _factory.Mail.WaitForAsync(groupMember.Email, 1); // obradjena posle para (potrosac ide redom)
        Assert.Empty(await _factory.Mail.ToAsync(pairMember.Email));
    }

    [IntegrationFact]
    public async Task A_user_without_an_account_gets_no_mail_and_nothing_breaks()
    {
        var unknown = Guid.NewGuid();
        var known = _factory.Users.Add("Ana");
        var course = _factory.Courses.Add("A1");

        await Publish(new EnrollmentCancelled(Guid.NewGuid(), unknown, course),
            new EnrollmentCancelled(Guid.NewGuid(), known.UserId, course));

        await _factory.Mail.WaitForAsync(known.Email, 1);
        var skipped = Assert.Single(_factory.Sent(), n => n.RecipientUserId == unknown);
        Assert.Equal(NotificationStatus.Skipped, skipped.Status);
        Assert.Single(await _factory.Mail.AllAsync());
    }

    [IntegrationFact]
    public async Task When_auth_is_down_the_message_is_retried_and_dead_lettered_without_a_mail()
    {
        var student = _factory.Users.Add("Ana");
        _factory.Users.MakeUnavailable(student.UserId);
        var after = _factory.Users.Add("Ivan");

        await Publish(new EnrollmentFrozen(Guid.NewGuid(), student.UserId, Guid.NewGuid()),
            new EnrollmentFrozen(Guid.NewGuid(), after.UserId, Guid.NewGuid()));

        await _factory.Mail.WaitForAsync(after.Email, 1); // sledeca poruka i dalje prolazi
        Assert.Equal(3, _factory.Users.Calls(student.UserId)); // MaxDeliveryAttempts u testovima
        Assert.Empty(await _factory.Mail.ToAsync(student.Email));
        Assert.DoesNotContain(_factory.Sent(), n => n.RecipientUserId == student.UserId);

        await using var bus = await TestBus.ConnectAsync();
        Assert.Equal(1u, await bus.MessageCountAsync(NotificationsFactory.TestQueue + ".dead"));

        // poruka u .dead: /health je Degraded, ali i dalje 200 (compose/CI ne padaju)
        var health = await _factory.CreateClient().GetAsync("/health");
        Assert.Equal(System.Net.HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Degraded", await health.Content.ReadAsStringAsync());

        await bus.DeleteQueueAsync(NotificationsFactory.TestQueue + ".dead"); // ostali testovi broje od nule

        // .dead red ne postoji (obrisan): nema mrtvih poruka
        Assert.Equal("Healthy", await (await _factory.CreateClient().GetAsync("/health")).Content.ReadAsStringAsync());
    }

    [IntegrationFact]
    public async Task When_smtp_is_down_the_attempt_is_recorded_and_a_later_delivery_sends_the_mail_once()
    {
        const string exchange = "coursesite-tests-smtp.events";
        const string queue = "notifications-tests-smtp";
        await using (var cleanup = await TestBus.ConnectAsync(exchange))
        {
            await cleanup.DeleteQueueAsync(queue);
            await cleanup.DeleteQueueAsync(queue + ".dead");
        }

        var student = _factory.Users.Add("Ana");
        var e = new EnrollmentUnfrozen(Guid.NewGuid(), student.UserId, _factory.Courses.Add("A1"));

        // 1) SMTP nedostupan: tri pokusaja, pa dead-letter; zapis ostaje Pending sa greskom.
        await using (var smtpDown = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
                     {
                         services.Configure<SmtpOptions>(o => o.Port = 1);
                         services.Configure<Messaging.RabbitMq.RabbitMqOptions>(o => { o.Exchange = exchange; o.QueueName = queue; });
                     })))
        {
            _ = smtpDown.Server;
            await TestBus.WaitForConsumerAsync(queue, exchange);
            await using var bus = await TestBus.ConnectAsync(exchange);
            await bus.PublishAsync(e);

            var until = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < until && await bus.MessageCountAsync(queue + ".dead") == 0)
                await Task.Delay(200);
            Assert.Equal(1u, await bus.MessageCountAsync(queue + ".dead"));
        }

        var pending = Assert.Single(_factory.Sent());
        Assert.Equal(NotificationStatus.Pending, pending.Status);
        Assert.Equal(3, pending.Attempts);
        Assert.False(string.IsNullOrWhiteSpace(pending.Error));
        Assert.Empty(await _factory.Mail.ToAsync(student.Email));

        // 2) Ista poruka ponovo (npr. vracena iz dead-letter reda) kad SMTP radi: jedan mejl.
        await Publish(e);
        Assert.Single(await _factory.Mail.WaitForAsync(student.Email, 1));
        Assert.Equal(NotificationStatus.Sent, Assert.Single(_factory.Sent()).Status);
    }

    // Pokrece jos jednu instancu servisa sa svojim redom, koja salje na lazni SMTP server.
    private async Task WithSmtp(FakeSmtpServer smtp, string name, Func<TestBus, string, Task> test)
    {
        var exchange = $"coursesite-tests-{name}.events";
        var queue = $"notifications-tests-{name}";
        await using var bus = await TestBus.ConnectAsync(exchange);
        await bus.DeleteQueueAsync(queue);
        await bus.DeleteQueueAsync(queue + ".dead");

        await using var api = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.Configure<SmtpOptions>(o => { o.Host = "127.0.0.1"; o.Port = smtp.Port; });
            services.Configure<Messaging.RabbitMq.RabbitMqOptions>(o => { o.Exchange = exchange; o.QueueName = queue; });
        }));
        _ = api.Server;
        await TestBus.WaitForConsumerAsync(queue, exchange);
        await test(bus, queue + ".dead");
    }

    private static async Task WaitUntil(Func<Task<bool>> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(15);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < until, "Condition was not met in time.");
            await Task.Delay(100);
        }
    }

    [IntegrationFact]
    public async Task A_rejected_address_is_not_retried_and_other_members_still_get_the_mail()
    {
        var bad = _factory.Users.Add("Ana");
        var good = _factory.Users.Add("Ivan");
        await using var smtp = new FakeSmtpServer(to => to == bad.Email ? "550 5.1.1 No such user" : "250 OK");

        await WithSmtp(smtp, "rejected", async (bus, dead) =>
        {
            var e = new GroupDissolved(Guid.NewGuid(), _factory.Courses.Add("A1"))
            {
                GroupType = "Group",
                Members = [new GroupMemberInfo(Guid.NewGuid(), bad.UserId), new GroupMemberInfo(Guid.NewGuid(), good.UserId)]
            };
            await bus.PublishAsync(e);
            await WaitUntil(() => Task.FromResult(_factory.Sent().Any(n => n.Status == NotificationStatus.Sent)));

            var failed = Assert.Single(_factory.Sent(), n => n.RecipientUserId == bad.UserId);
            Assert.Equal(NotificationStatus.Failed, failed.Status);
            Assert.Equal(1, failed.Attempts);
            Assert.Equal(good.Email, Assert.Single(smtp.Accepted));
            Assert.Equal(0u, await bus.MessageCountAsync(dead));
        });
    }

    [IntegrationFact]
    public async Task A_permanent_smtp_error_goes_to_the_dead_letter_queue_after_one_attempt()
    {
        var student = _factory.Users.Add("Ana");
        await using var smtp = new FakeSmtpServer(_ => "554 5.7.1 Relay access denied");

        await WithSmtp(smtp, "permanent", async (bus, dead) =>
        {
            await bus.PublishAsync(new EnrollmentFrozen(Guid.NewGuid(), student.UserId, _factory.Courses.Add("A1")));
            await WaitUntil(async () => await bus.MessageCountAsync(dead) == 1);

            var record = Assert.Single(_factory.Sent());
            Assert.Equal(NotificationStatus.Pending, record.Status); // vracena poruka salje ponovo
            Assert.Equal(1, record.Attempts);
        });
    }
}
