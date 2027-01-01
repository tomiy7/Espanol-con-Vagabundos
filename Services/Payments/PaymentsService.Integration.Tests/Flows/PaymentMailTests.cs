using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using PaymentsService.Application.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Flows;

// Koja uplata i kada ide na mejl. Proverava se outbox (sam mejl salje Notifications).
public class PaymentMailTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private List<(string Type, JsonElement Data)> Events(Guid userId) =>
        Factory.WithDb(db => db.OutboxMessages.OrderBy(m => m.OccurredAt).ToList())
            .Select(m => (m.Type, JsonDocument.Parse(m.Payload).RootElement.Clone()))
            .Where(e => e.Item2.GetProperty("userId").GetGuid() == userId).ToList();

    private int Slips(Guid userId) => Events(userId).Count(e => e.Type == "PaymentSlipReady");
    private int Reminders(Guid userId) => Events(userId).Count(e => e.Type == "PaymentOverdue");

    // Provera radi svake sekunde: posle ovoga su sigurno prosla bar dva kruga.
    private static Task TwoRounds() => Task.Delay(2500);

    private async Task<GroupMemberInfo> Issued(string plan = "Full", bool paused = false)
    {
        Factory.MailsPaused = paused;
        var member = Member(plan: plan);
        await Publish(Confirmed(Factory.Pricing.AddCourse(), "Group", FirstLesson, member));
        await Eventually(() => PaymentsOf(member.UserId).Count > 0, "slips are issued");
        return member;
    }

    private Task Due(GroupMemberInfo member, int installment, string dueAt, string sentAt = "slip_sent_at") => Factory.ExecuteSqlAsync(
        $"UPDATE payments SET due_at = {dueAt}, slip_sent_at = {sentAt} WHERE user_id = '{member.UserId}' AND installment_number = {installment}");

    [IntegrationFact]
    public async Task Full_payment_is_announced_once_and_published()
    {
        var member = await Issued();
        await Eventually(() => Slips(member.UserId) == 1, "the slip is announced");
        await TwoRounds();

        var data = Assert.Single(Events(member.UserId)).Data;
        var payment = Assert.Single(PaymentsOf(member.UserId));
        Assert.Equal((payment.Id, payment.PlanId, payment.CourseId, false), (data.GetProperty("paymentId").GetGuid(),
            data.GetProperty("planId").GetGuid(), data.GetProperty("courseId").GetGuid(), data.GetProperty("replaces").GetBoolean()));
        Assert.NotNull(payment.SlipSentAt);
        Assert.True(Factory.WithDb(db => db.OutboxMessages.All(m => m.ProcessedAt != null)));
    }

    [IntegrationFact]
    public async Task Second_installment_waits_until_seven_days_before_its_deadline()
    {
        var member = await Issued("Installments");
        await Eventually(() => Slips(member.UserId) == 1, "the first slip is announced");
        await Due(member, 2, "now() + interval '7 days 1 hour'");
        await TwoRounds();
        Assert.Equal(1, Slips(member.UserId));

        await Due(member, 2, "now() + interval '6 days 23 hours'");
        await Eventually(() => Slips(member.UserId) == 2, "the second slip is announced");
    }

    [IntegrationFact]
    public async Task Changed_payment_plan_announces_a_replacement_slip()
    {
        var member = await Issued();
        await Eventually(() => Slips(member.UserId) == 1, "the slip is announced");

        await Put(new TestUser(member.UserId, "student"), $"/payments/plans/{Plans().Single().Id}/kind", new { kind = "Installments" });

        await Eventually(() => Slips(member.UserId) == 2, "the new slip is announced");
        Assert.True(Events(member.UserId)[1].Data.GetProperty("replaces").GetBoolean());
    }

    // Ucenik vec ima poslatu uplatnicu koja vise ne vazi, pa se ne ceka 7 dana pre roka.
    [IntegrationFact]
    public async Task Reissued_second_installment_is_announced_at_once_if_the_old_slip_was_sent()
    {
        var member = await Issued("Installments");
        await Due(member, 2, "now() + interval '6 days'");
        await Eventually(() => Slips(member.UserId) == 2, "both slips are announced");

        await AssertStatus(System.Net.HttpStatusCode.Created, await Post(TestUser.Professor(),
            $"/payments/{PaymentsOf(member.UserId)[1].Id}/reissue", new { dueAt = DateTime.UtcNow.AddDays(20) }));

        await Eventually(() => Slips(member.UserId) == 3, "the new slip is announced");
        Assert.Equal([false, false, true], Events(member.UserId).Select(e => e.Data.GetProperty("replaces").GetBoolean()));
    }

    // Placeno po staroj uplatnici: plan je na pregledu, pa se ne juri onaj ko je vec platio.
    [IntegrationFact]
    public async Task Nothing_is_sent_until_the_review_is_resolved()
    {
        var member = await Issued("Installments");
        await Eventually(() => Slips(member.UserId) == 1, "the first slip is announced");
        var old = PaymentsOf(member.UserId)[0].Id;
        Factory.MailsPaused = true;
        await TwoRounds();
        await AssertStatus(System.Net.HttpStatusCode.Created, await Post(TestUser.Professor(), $"/payments/{old}/reissue"));
        await AssertStatus(System.Net.HttpStatusCode.NoContent, await Post(TestUser.Professor(), $"/payments/{old}/confirm"));
        await Due(member, 2, "now() + interval '5 days'");
        Factory.MailsPaused = false;
        await TwoRounds();
        Assert.Equal(1, Slips(member.UserId));

        await AssertStatus(System.Net.HttpStatusCode.NoContent, await Post(TestUser.Professor(),
            $"/payments/plans/{Plans().Single().Id}/resolve-review", new { resolution = "Paid by the old slip" }));

        // Samo druga rata; zamenska uplatnica za vec placenu prvu ne sme da ode.
        await Eventually(() => Slips(member.UserId) == 2, "the second slip is announced");
        await TwoRounds();
        Assert.Equal(2, Slips(member.UserId));
        Assert.Equal(PaymentsOf(member.UserId).Single(p => p.InstallmentNumber == 2).Id,
            Events(member.UserId)[1].Data.GetProperty("paymentId").GetGuid());
    }

    [IntegrationFact]
    public async Task Overdue_payment_gets_one_reminder_two_days_after_the_deadline()
    {
        var member = await Issued();
        await Eventually(() => Slips(member.UserId) == 1, "the slip is announced");
        await Due(member, 1, "now() - interval '1 day 23 hours'", "now() - interval '20 days'");
        await TwoRounds();
        Assert.Equal(0, Reminders(member.UserId));

        await Due(member, 1, "now() - interval '2 days 1 hour'");
        await Eventually(() => Reminders(member.UserId) == 1, "the reminder is sent");
        await TwoRounds();
        Assert.Equal((1, 1), (Slips(member.UserId), Reminders(member.UserId)));
    }

    // Uplatnica je tek poslata (npr. servis je danima bio ugasen): podsetnik ceka.
    [IntegrationFact]
    public async Task Reminder_does_not_follow_a_slip_that_was_just_sent()
    {
        var member = await Issued(paused: true);
        await Due(member, 1, "now() - interval '5 days'");
        Factory.MailsPaused = false;

        await Eventually(() => Slips(member.UserId) == 1, "the slip is announced");
        await TwoRounds();
        Assert.Equal(0, Reminders(member.UserId));
    }

    [IntegrationTheory]
    [InlineData("confirm")]
    [InlineData("cancel")]
    public async Task Paid_or_cancelled_payment_is_not_announced(string action)
    {
        var member = await Issued(paused: true);
        await Post(TestUser.Professor(), $"/payments/{PaymentsOf(member.UserId)[0].Id}/{action}");
        Factory.MailsPaused = false;
        await TwoRounds();

        Assert.Empty(Events(member.UserId));
    }

    [IntegrationFact]
    public async Task Nothing_is_announced_while_slips_are_not_available()
    {
        var member = await Issued(paused: true);
        await TwoRounds();
        Assert.Empty(Events(member.UserId));

        Factory.MailsPaused = false;
        await Eventually(() => Slips(member.UserId) == 1, "the slip is announced later");
    }

    [IntegrationFact]
    public async Task Parallel_checks_announce_every_slip_exactly_once()
    {
        Factory.MailsPaused = true;
        var members = Enumerable.Range(0, 6).Select(_ => Member()).ToArray();
        await Publish(Confirmed(Factory.Pricing.AddCourse(), "Group", FirstLesson, members));
        await Eventually(() => Payments().Count == 6, "slips are issued");
        Factory.MailsPaused = false;

        await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using var scope = Factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<PaymentMailsHandler>().Handle(CancellationToken.None);
        }));
        await TwoRounds();

        Assert.All(members, m => Assert.Equal(1, Slips(m.UserId)));
    }
}
