using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;

namespace AuthService.Tests;

// Pogadjanje lozinke i zatrpavanje mejlovima: ogranicen broj pokusaja po adresi i ruti.
public class RateLimitTests(AuthFactory factory) : AuthTestBase(factory)
{
    // Kao u produkciji, iza proxy-ja: adresa korisnika dolazi u X-Forwarded-For.
    private HttpClient Client(int attempts) => Factory.WithWebHostBuilder(builder => builder
        .UseSetting("RateLimit:AttemptsPerMinute", attempts.ToString())
        .UseSetting("ForwardedHeaders_Enabled", "true")).CreateClient();

    private static Task<HttpResponseMessage> Post(HttpClient client, string route, object body, string ip = "203.0.113.1")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/auth/{route}") { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Forwarded-For", ip);
        return client.SendAsync(request);
    }

    [IntegrationFact]
    public async Task Too_many_logins_from_one_address_are_refused_even_with_the_right_password()
    {
        var user = Factory.AddUser("Ana", "Student");
        var client = Client(attempts: 3);
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "login", new { identifier = user.Email, password = "Pogresna1!" })).StatusCode);

        var good = new { identifier = user.Email, password = AuthFactory.Password };
        var refused = await Post(client, "login", good);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("TOO_MANY_REQUESTS", await Error(refused));
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);

        // Druga adresa i druga ruta nisu pogodjene.
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "login", good, "203.0.113.2")).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await Post(client, "forgot-password", new { email = user.Email })).StatusCode);
    }

    [IntegrationTheory]
    [InlineData("register")]
    [InlineData("confirm-email")]
    [InlineData("resend-confirmation")]
    [InlineData("forgot-password")]
    [InlineData("reset-password")]
    public async Task Public_account_routes_are_limited(string route)
    {
        var client = Client(attempts: 1);
        await Post(client, route, new { });

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post(client, route, new { })).StatusCode);
    }

    // Vise tabova i vise ucenika iza iste adrese stalno osvezavaju sesiju.
    [IntegrationFact]
    public async Task Refresh_is_not_limited()
    {
        var client = Client(attempts: 1);
        await Post(client, "refresh", new { refreshToken = "x" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "refresh", new { refreshToken = "x" })).StatusCode);
    }
}
