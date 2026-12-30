using System.Net;
using System.Net.Http.Json;
using Messaging;
using Microsoft.Extensions.Options;
using NotificationsService.API.Options;
using NotificationsService.API.Payments;

namespace NotificationsService.Tests.Payments;

public class PaymentsServiceSlipClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request));
    }

    private static PaymentsServiceSlipClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond, string baseUrl = "http://payments/") =>
        new(new HttpClient(new Handler(respond)), Options.Create(new PaymentsServiceOptions { BaseUrl = baseUrl, ServiceKey = "secret" }));

    [Fact]
    public async Task Sends_the_key_and_reads_the_slip()
    {
        var id = Guid.NewGuid();
        var slip = await Client(request =>
        {
            Assert.Equal((HttpMethod.Post, $"http://payments/internal/payments/{id}/slip", "secret"),
                (request.Method, request.RequestUri!.ToString(), request.Headers.GetValues("X-Service-Key").Single()));
            Assert.Contains("Ana", request.Content!.ReadAsStringAsync().Result);
            return new HttpResponseMessage { Content = JsonContent.Create(new {
                amount = 4000m, currency = "RSD", dueAt = DateTime.UtcNow, receiverName = "V", receiverAccount = "1", model = "97",
                referenceNumber = "123", purpose = "Kurs", pdf = new byte[] { 1, 2 } }) };
        }).GetAsync(id, "Ana", CancellationToken.None);

        Assert.Equal((4000m, "123"), (slip!.Info.Amount, slip.Info.ReferenceNumber));
        Assert.Equal([1, 2], slip.Pdf);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Payment_that_no_longer_needs_a_slip_is_null(HttpStatusCode status) =>
        Assert.Null(await Client(_ => new HttpResponseMessage(status)).GetAsync(Guid.NewGuid(), "", CancellationToken.None));

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Trouble_in_payments_is_an_error_so_the_message_is_retried(HttpStatusCode status) =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Client(_ => new HttpResponseMessage(status)).GetAsync(Guid.NewGuid(), "", CancellationToken.None));

    // Pogresno podesavanje se ne popravlja cekanjem, a ponavljanje bi zadrzalo sve ostale mejlove.
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Rejected_key_is_not_retried(HttpStatusCode status) =>
        await Assert.ThrowsAsync<PermanentMessageException>(() =>
            Client(_ => new HttpResponseMessage(status)).GetAsync(Guid.NewGuid(), "", CancellationToken.None));

    [Fact]
    public async Task Slips_not_configured_in_payments_is_not_retried() =>
        await Assert.ThrowsAsync<PermanentMessageException>(() =>
            Client(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = JsonContent.Create(new { code = "PAYMENT_SLIPS_UNAVAILABLE" })
            }).GetAsync(Guid.NewGuid(), "", CancellationToken.None));

    [Fact]
    public async Task Missing_address_is_not_retried() =>
        await Assert.ThrowsAsync<PermanentMessageException>(() =>
            Client(_ => new HttpResponseMessage(), "").GetAsync(Guid.NewGuid(), "", CancellationToken.None));
}
