using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Messaging;
using Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Integration.Tests.Infrastructure;

[Collection(PaymentsCollection.Name)]
public abstract class PaymentsTestBase(PaymentsFactory factory) : IAsyncLifetime
{
    protected readonly PaymentsFactory Factory = factory;
    protected static readonly DateTime FirstLesson = DateTime.UtcNow.Date.AddDays(30).AddHours(17);

    public Task InitializeAsync() => Factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    protected static async Task Publish(params IntegrationEvent[] events)
    {
        await using var bus = await TestBus.ConnectAsync();
        foreach (var e in events) await bus.PublishAsync(e);
    }

    protected static GroupMemberInfo Member(Guid? userId = null, string plan = "Full") =>
        new(Guid.NewGuid(), userId ?? Guid.NewGuid()) { PaymentPlan = plan };

    protected static GroupConfirmed Confirmed(Guid courseId, string type, DateTime firstLesson, params GroupMemberInfo[] members) =>
        new(Guid.NewGuid(), courseId, type, firstLesson, members);

    protected List<PaymentPlan> Plans() => Factory.WithDb(db => db.PaymentPlans.AsNoTracking().ToList());

    protected List<Payment> Payments() => Factory.WithDb(db => db.Payments.AsNoTracking().ToList());

    protected List<Payment> PaymentsOf(Guid userId) => Payments().Where(p => p.UserId == userId)
        .OrderBy(p => p.InstallmentNumber).ToList();

    protected static async Task Eventually(Func<bool> condition, string because, int seconds = 15)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (condition()) return;
            await Task.Delay(100);
        }
        Assert.Fail($"Timed out waiting until {because}.");
    }

    // Poruke se obradjuju redom: posle "markera" su obradjene i sve ranije.
    protected async Task Drain()
    {
        var marker = new GroupConfirmed(Guid.NewGuid(), Guid.NewGuid(), "Group", FirstLesson, [Member()]);
        await Publish(marker);
        await Eventually(() => Plans().Any(p => p.GroupId == marker.GroupId), "earlier messages are handled");
    }

    protected Task<HttpResponseMessage> Get(TestUser? user, string url) => Factory.ClientFor(user).GetAsync(url);

    protected Task<HttpResponseMessage> Post(TestUser? user, string url, object? body = null) =>
        Factory.ClientFor(user).PostAsJsonAsync(url, body ?? new { });

    protected Task<HttpResponseMessage> Put(TestUser? user, string url, object body) =>
        Factory.ClientFor(user).PutAsJsonAsync(url, body);

    protected static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
        return doc.RootElement.Clone();
    }

    protected static async Task AssertStatus(HttpStatusCode expected, HttpResponseMessage response)
    {
        if (response.StatusCode != expected)
            Assert.Fail($"Expected {(int)expected} {expected} but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    protected static async Task AssertProblem(HttpStatusCode expected, string code, HttpResponseMessage response)
    {
        await AssertStatus(expected, response);
        Assert.Equal(code, (await Json(response)).GetProperty("code").GetString());
    }
}
