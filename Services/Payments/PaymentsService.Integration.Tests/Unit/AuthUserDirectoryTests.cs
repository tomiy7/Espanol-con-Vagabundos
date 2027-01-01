using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PaymentsService.Infrastructure.Users;

namespace PaymentsService.Integration.Tests.Unit;

public class AuthUserDirectoryTests
{
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => respond(request, ct);
    }

    private static AuthUserDirectory Directory(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) =>
        new(new HttpClient(new Handler(respond)),
            Options.Create(new AuthServiceOptions { BaseUrl = "http://auth/", ServiceAdminToken = "key" }),
            NullLogger<AuthUserDirectory>.Instance);

    [Fact]
    public async Task Known_users_are_returned_and_missing_ones_are_left_out()
    {
        var (known, missing) = (Guid.NewGuid(), Guid.NewGuid());
        var directory = Directory((request, _) =>
        {
            Assert.Equal("Bearer key", request.Headers.Authorization!.ToString());
            return Task.FromResult(request.RequestUri!.AbsolutePath == $"/auth/admin/users/{known}"
                ? new HttpResponseMessage { Content = JsonContent.Create(new { id = known, email = "ana@test.local", phone = "", firstName = "Ana", lastName = "Anić" }) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var contact = Assert.Single(await directory.GetAsync([known, missing], CancellationToken.None));

        Assert.Equal((known, "Ana Anić", "ana@test.local", null), (contact.Key, contact.Value.FullName, contact.Value.Email, contact.Value.Phone));
    }

    [Fact]
    public async Task Broken_auth_leaves_the_contacts_empty() =>
        Assert.Empty(await Directory((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)))
            .GetAsync([Guid.NewGuid()], CancellationToken.None));

    [Fact]
    public async Task Silent_auth_holds_a_long_list_only_for_a_few_seconds()
    {
        var directory = Directory(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.Empty(await directory.GetAsync(Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList(), CancellationToken.None));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), $"Took {watch.Elapsed}.");
    }
}
