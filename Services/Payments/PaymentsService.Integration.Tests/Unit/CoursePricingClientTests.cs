using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using PaymentsService.Domain.Promotions;
using PaymentsService.Application.Interfaces;
using PaymentsService.Infrastructure.Pricing;

namespace PaymentsService.Integration.Tests.Unit;

// Pravi klijent prema Courses-u (integracioni testovi koriste lazne cene, pa se ovde proverava
// adresa, citanje odgovora i prevodjenje kvarova).
public class CoursePricingClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            return Task.FromResult(respond(request));
        }
    }

    private static (CoursePricingClient Client, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var options = Options.Create(new CoursesServiceOptions { BaseUrl = "http://courses.test/" });
        return (new CoursePricingClient(new HttpClient(handler), options), handler);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Reads_the_courses_pricing_response()
    {
        var courseId = Guid.NewGuid();
        var (client, handler) = Create(_ => Json(
            $$"""{"courseId":"{{courseId}}","currency":"RSD","individual":15000,"pair":11000.5,"group":null,"ebook":1500}"""));

        var prices = await client.GetAsync(courseId, CancellationToken.None);

        Assert.Equal($"http://courses.test/courses/{courseId}/pricing", handler.Last!.RequestUri!.ToString());
        Assert.Equal(new CoursePrices("RSD", 15000m, 11000.5m, null, 1500m), prices);
        Assert.Equal(11000.5m, prices!.For(PriceType.Pair));
        Assert.Null(prices.For(PriceType.Group));
    }

    [Fact]
    public async Task Missing_currency_defaults_to_dinars()
    {
        var (client, _) = Create(_ => Json("""{"individual":1}"""));

        Assert.Equal("RSD", (await client.GetAsync(Guid.NewGuid(), CancellationToken.None))!.Currency);
    }

    [Fact]
    public async Task Unknown_course_is_null()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await client.GetAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Server_errors_mean_pricing_is_unavailable(HttpStatusCode status)
    {
        var (client, _) = Create(_ => new HttpResponseMessage(status));

        await Assert.ThrowsAsync<CoursePricingUnavailableException>(() => client.GetAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task Unreadable_body_means_pricing_is_unavailable()
    {
        var (client, _) = Create(_ => Json("<html>gateway error</html>"));

        await Assert.ThrowsAsync<CoursePricingUnavailableException>(() => client.GetAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task Connection_failure_and_timeout_mean_pricing_is_unavailable()
    {
        var (refused, _) = Create(_ => throw new HttpRequestException("connection refused"));
        var (slow, _) = Create(_ => throw new TaskCanceledException("timeout"));

        await Assert.ThrowsAsync<CoursePricingUnavailableException>(() => refused.GetAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<CoursePricingUnavailableException>(() => slow.GetAsync(Guid.NewGuid(), CancellationToken.None));
    }
}
