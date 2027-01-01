using System.Net.Http.Headers;
using System.Text.Json;
using AuthService.API.Data;
using AuthService.API.Entities;
using AuthService.API.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AuthService.Tests;

// Pravi Auth servis nad pravim Postgres-om (posebna test baza, prave migracije).
// Env: AUTH_TEST_CONNECTION; bez njega se testovi preskacu. RabbitMQ nije potreban:
// slanje je iskljuceno, a outbox se i dalje upisuje.
public sealed class AuthFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Lozinka123!";
    public const string ServiceKey = "auth-tests-service-key-auth-tests-service-key";
    private const string Database = "auth_integration_tests";

    // Jedan bcrypt hash za sve test korisnike (hesiranje je namerno sporo).
    private static readonly string PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, 4);

    public static string? ConnectionString =>
        Environment.GetEnvironmentVariable("AUTH_TEST_CONNECTION") is { Length: > 0 } value ? value : null;

    private static string DbConnection =>
        new NpgsqlConnectionStringBuilder(ConnectionString) { Database = Database }.ConnectionString;

    public async Task InitializeAsync()
    {
        if (ConnectionString is null) return;

        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" }.ConnectionString;
        await using (var connection = new NpgsqlConnection(admin))
        {
            await connection.OpenAsync();
            await new NpgsqlCommand($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)", connection).ExecuteNonQueryAsync();
            await new NpgsqlCommand($"CREATE DATABASE {Database}", connection).ExecuteNonQueryAsync();
        }

        Environment.SetEnvironmentVariable("ConnectionStrings__Default", DbConnection);
        Environment.SetEnvironmentVariable("Jwt__Secret", "auth-tests-secret-auth-tests-secret-1234567890");
        Environment.SetEnvironmentVariable("ServiceAuth__ApiKey", ServiceKey);
        Environment.SetEnvironmentVariable("RabbitMq__Enabled", "false");
        // Svi testovi dolaze sa iste adrese; ogranicenje ima svoje testove (RateLimitTests).
        Environment.SetEnvironmentVariable("RateLimit__AttemptsPerMinute", "100000");

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");

    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(DbConnection);
        await connection.OpenAsync();
        await new NpgsqlCommand("TRUNCATE TABLE users, outbox_messages CASCADE", connection).ExecuteNonQueryAsync();
    }

    public T WithDb<T>(Func<AppDbContext, T> action)
    {
        using var scope = Services.CreateScope();
        return action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public User AddUser(string firstName, string lastName, string role = Roles.Student, string? username = null, string? email = null)
    {
        var id = Guid.NewGuid();
        var user = new User
        {
            Id = id,
            Username = username ?? $"u{id:N}",
            Email = email ?? $"{id:N}@test.local",
            Phone = "+381601234567",
            PasswordHash = PasswordHash,
            FirstName = firstName,
            LastName = lastName,
            Gender = "other",
            Role = role,
            EmailConfirmed = true
        };
        WithDb(db => { db.Users.Add(user); return db.SaveChanges(); });
        return user;
    }

    // Token pravi sam servis, pa test proverava i claim-ove koje on zaista izdaje.
    public HttpClient ClientFor(User? user)
    {
        if (user is null) return CreateClient();
        using var scope = Services.CreateScope();
        return ClientWithToken(scope.ServiceProvider.GetRequiredService<TokenService>().GenerateAccessToken(user));
    }

    public HttpClient ClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (ConnectionString is not null) await base.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class AuthCollection : ICollectionFixture<AuthFactory>
{
    public const string Name = "auth";
}

public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (AuthFactory.ConnectionString is null) Skip = "Set AUTH_TEST_CONNECTION to run integration tests.";
    }
}

public sealed class IntegrationTheoryAttribute : TheoryAttribute
{
    public IntegrationTheoryAttribute()
    {
        if (AuthFactory.ConnectionString is null) Skip = "Set AUTH_TEST_CONNECTION to run integration tests.";
    }
}

[Collection(AuthCollection.Name)]
public abstract class AuthTestBase(AuthFactory factory) : IAsyncLifetime
{
    protected readonly AuthFactory Factory = factory;

    public Task InitializeAsync() => AuthFactory.ConnectionString is null ? Task.CompletedTask : Factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    protected static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    protected static async Task<string?> Error(HttpResponseMessage response) =>
        (await Json(response)).GetProperty("error").GetString();
}
