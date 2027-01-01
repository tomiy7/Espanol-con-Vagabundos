using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Tests;

// Postojeca bezbednosna pravila Auth-a: osvezavanje sesije, nova lozinka i servisni kljuc.
public class SessionAndServiceKeyTests(AuthFactory factory) : AuthTestBase(factory)
{
    private readonly HttpClient _anonymous = AuthFactory.ConnectionString is null ? new HttpClient() : factory.CreateClient();

    private Task<HttpResponseMessage> Login(User user, string password = AuthFactory.Password) =>
        _anonymous.PostAsJsonAsync("/auth/login", new { identifier = user.Email, password });

    private static async Task<string> RefreshToken(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("refreshToken").GetString()!;
    }

    private Task<HttpResponseMessage> Refresh(string token) =>
        _anonymous.PostAsJsonAsync("/auth/refresh", new { refreshToken = token });

    [IntegrationFact]
    public async Task Refresh_replaces_the_token()
    {
        var old = await RefreshToken(await Login(Factory.AddUser("Ana", "Student")));

        var fresh = await RefreshToken(await Refresh(old));

        Assert.NotEqual(old, fresh);
        await RefreshToken(await Refresh(fresh));
    }

    [IntegrationFact]
    public async Task Reusing_an_old_refresh_token_later_closes_all_sessions()
    {
        var old = await RefreshToken(await Login(Factory.AddUser("Ana", "Student")));
        var fresh = await RefreshToken(await Refresh(old));
        // Van perioda u kom dva taba smeju da osveze istovremeno.
        Factory.WithDb(db => db.Database.ExecuteSqlRaw(
            "UPDATE refresh_tokens SET revoked_at = revoked_at - interval '1 minute' WHERE revoked_at IS NOT NULL"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(old)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(fresh)).StatusCode);
    }

    [IntegrationFact]
    public async Task Password_reset_changes_the_password_and_closes_open_sessions()
    {
        var user = Factory.AddUser("Ana", "Student");
        var session = await RefreshToken(await Login(user));
        await _anonymous.PostAsJsonAsync("/auth/forgot-password", new { email = user.Email });
        var token = JsonDocument.Parse(Factory.WithDb(db => db.OutboxMessages.Single().Payload))
            .RootElement.GetProperty("token").GetString();

        var body = new { token, password = "NovaLozinka123!", confirmPassword = "NovaLozinka123!" };
        Assert.Equal(HttpStatusCode.OK, (await _anonymous.PostAsJsonAsync("/auth/reset-password", body)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(session)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(user)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(user, body.password)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _anonymous.PostAsJsonAsync("/auth/reset-password", body)).StatusCode);
    }

    [IntegrationFact]
    public async Task Service_key_reads_one_user_and_nothing_else()
    {
        var user = Factory.AddUser("Ana", "Student");
        var service = Factory.ClientWithToken(AuthFactory.ServiceKey);

        Assert.Equal(HttpStatusCode.OK, (await service.GetAsync($"/auth/admin/users/{user.Id}")).StatusCode);
        foreach (var url in new[] { "/auth/admin/users", "/auth/professors", "/auth/users/search?q=ana" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await service.GetAsync(url)).StatusCode);
    }
}
