using System.Net;
using System.Net.Http.Json;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Ruta za Notifications (podaci i PDF za mejl): samo uz servisni kljuc.
public class InternalSlipTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private async Task<HttpResponseMessage> Slip(Guid id, string? key, TestUser? user = null)
    {
        var client = Factory.ClientFor(user);
        if (key is not null) client.DefaultRequestHeaders.Add("X-Service-Key", key);
        return await client.PostAsJsonAsync($"/internal/payments/{id}/slip", new { payerName = "Ana Anić" });
    }

    private async Task<Guid> PaymentId()
    {
        var member = Member(plan: "Installments");
        await Publish(Confirmed(Factory.Pricing.AddCourse(group: 8000), "Group", FirstLesson, member));
        await Eventually(() => PaymentsOf(member.UserId).Count == 2, "slips are issued");
        return PaymentsOf(member.UserId)[0].Id;
    }

    [IntegrationFact]
    public async Task Service_key_gets_the_data_and_the_pdf()
    {
        var id = await PaymentId();
        var response = await Slip(id, PaymentsFactory.ServiceKey);
        await AssertStatus(HttpStatusCode.OK, response);

        var body = await Json(response);
        Assert.Equal(4000m, body.GetProperty("amount").GetDecimal());
        Assert.Equal("RSD", body.GetProperty("currency").GetString());
        Assert.Equal(PaymentsFactory.TestAccount.Replace("-", ""), body.GetProperty("receiverAccount").GetString()!.Replace("-", ""));
        Assert.Equal(Payments().Single(p => p.Id == id).ReferenceNumber, body.GetProperty("referenceNumber").GetString());
        Assert.Contains("rata 1/2", body.GetProperty("purpose").GetString());
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(body.GetProperty("pdf").GetBytesFromBase64(), 0, 4));
    }

    [IntegrationFact]
    public async Task Without_the_right_key_nobody_gets_in()
    {
        var id = await PaymentId();
        foreach (var response in new[]
                 {
                     await Slip(id, null), await Slip(id, ""), await Slip(id, PaymentsFactory.ServiceKey + "x"),
                     await Slip(id, null, TestUser.Admin())
                 })
            await AssertProblem(HttpStatusCode.Unauthorized, "UNAUTHORIZED", response);
    }

    [IntegrationFact]
    public async Task Paid_payment_is_a_conflict_and_unknown_is_not_found()
    {
        var id = await PaymentId();
        await Post(TestUser.Professor(), $"/payments/{id}/confirm");

        await AssertProblem(HttpStatusCode.Conflict, "NO_PAYMENT_SLIP", await Slip(id, PaymentsFactory.ServiceKey));
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Slip(Guid.NewGuid(), PaymentsFactory.ServiceKey));
    }
}
