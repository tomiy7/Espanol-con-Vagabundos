using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using PaymentsService.Application.Interfaces;
using PaymentsService.Infrastructure.Data;
using RabbitMQ.Client;

namespace PaymentsService.Integration.Tests.Infrastructure;

// Pravi Payments servis nad pravim Postgres-om i RabbitMQ-om (svoj exchange i red).
// Env: PAYMENTS_TEST_CONNECTION i PAYMENTS_TEST_RABBITMQ (amqp://user:pass@host:port).
// Bez njih se testovi preskacu. Cene iz Courses-a su zamenjene lazima (FakePricing).
public class PaymentsFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string JwtSecret = "payments-tests-secret-payments-tests-secret-1234";
    public const string TestExchange = "coursesite-tests.events";
    // Ispravan racun (kontrolni broj po MOD 97) iz IBAN primera za Srbiju.
    public const string TestAccount = "260-0056010016113-79";
    public const string TestQueue = "payments-tests";
    private const string Database = "payments_integration_tests";

    private static string? Env(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

    public static string? ConnectionString => Env("PAYMENTS_TEST_CONNECTION");
    public static Uri? RabbitMqUri => Env("PAYMENTS_TEST_RABBITMQ") is { } v ? new Uri(v) : null;
    public static bool IsConfigured => ConnectionString is not null && RabbitMqUri is not null;

    public const string ServiceKey = "payments-tests-service-key-payments-tests-1234";

    public FakePricing Pricing { get; } = new();
    public FakeUserDirectory Users { get; } = new();

    // Pauza: provera uplata za mejl ne radi, kao kad racun ili servisni kljuc nije podesen.
    // Podrazumevano ukljucena, da provera ne menja uplate usred testova koji nisu o mejlovima.
    public volatile bool MailsPaused = true;

    public string DbConnection => new NpgsqlConnectionStringBuilder(ConnectionString) { Database = Database }.ConnectionString;

    public async Task InitializeAsync()
    {
        if (!IsConfigured) return;

        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" }.ConnectionString;
        await using (var connection = new NpgsqlConnection(admin))
        {
            await connection.OpenAsync();
            await new NpgsqlCommand($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)", connection).ExecuteNonQueryAsync();
            await new NpgsqlCommand($"CREATE DATABASE {Database}", connection).ExecuteNonQueryAsync();
        }

        var rabbit = RabbitMqUri!;
        var userInfo = rabbit.UserInfo.Split(':', 2);
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", DbConnection);
        Environment.SetEnvironmentVariable("Jwt__Secret", JwtSecret);
        Environment.SetEnvironmentVariable("RabbitMq__Enabled", "true");
        Environment.SetEnvironmentVariable("RabbitMq__HostName", rabbit.Host);
        Environment.SetEnvironmentVariable("RabbitMq__Port", rabbit.Port.ToString());
        Environment.SetEnvironmentVariable("RabbitMq__UserName", Uri.UnescapeDataString(userInfo[0]));
        Environment.SetEnvironmentVariable("RabbitMq__Password", userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "");
        Environment.SetEnvironmentVariable("RabbitMq__Exchange", TestExchange);
        Environment.SetEnvironmentVariable("RabbitMq__QueueName", TestQueue);
        Environment.SetEnvironmentVariable("RabbitMq__MaxDeliveryAttempts", "3");
        Environment.SetEnvironmentVariable("Payments__Issuer__IntervalSeconds", "1");
        Environment.SetEnvironmentVariable("Payments__Receiver__Account", TestAccount);
        Environment.SetEnvironmentVariable("Payments__Mails__IntervalSeconds", "1");
        Environment.SetEnvironmentVariable("ServiceAuth__ApiKey", ServiceKey);

        await using (var bus = await TestBus.ConnectAsync())
        {
            await bus.DeleteQueueAsync(TestQueue);
            await bus.DeleteQueueAsync(TestQueue + ".dead");
        }

        // Prava migracija (testira se i ona).
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();

        await TestBus.WaitForConsumerAsync(TestQueue);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICoursePricing>();
            services.AddSingleton<ICoursePricing>(Pricing);
            services.RemoveAll<IUserDirectory>();
            services.AddSingleton<IUserDirectory>(Users);
            services.RemoveAll<ISlipAvailability>();
            services.AddSingleton<ISlipAvailability>(new PausableSlips(this));
        });
    }

    public async Task ResetAsync()
    {
        Pricing.Clear();
        Users.Clear();
        MailsPaused = true;
        if (!IsConfigured) return;
        await ExecuteSqlAsync("TRUNCATE TABLE payments, payment_plans, group_schedules, promotions, outbox_messages, audit_entries CASCADE");
    }

    public async Task<string> CreateDatabaseAsync(string name)
    {
        await DropDatabaseAsync(name);
        await ExecuteSqlAsync($"CREATE DATABASE {name}");
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    public Task DropDatabaseAsync(string name) => ExecuteSqlAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");

    public async Task<int> ExecuteSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(DbConnection);
        await connection.OpenAsync();
        return await new NpgsqlCommand(sql, connection).ExecuteNonQueryAsync();
    }

    private sealed class PausableSlips(PaymentsFactory factory) : ISlipAvailability
    {
        public bool Available => !factory.MailsPaused;
    }

    public T WithDb<T>(Func<PaymentDbContext, T> action)
    {
        using var scope = Services.CreateScope();
        return action(scope.ServiceProvider.GetRequiredService<PaymentDbContext>());
    }

    public HttpClient ClientFor(TestUser? user)
    {
        var client = CreateClient();
        if (user is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token());
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (IsConfigured) await base.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class PaymentsCollection : ICollectionFixture<PaymentsFactory>
{
    public const string Name = "payments";
}

public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (!PaymentsFactory.IsConfigured)
            Skip = "Set PAYMENTS_TEST_CONNECTION and PAYMENTS_TEST_RABBITMQ to run integration tests.";
    }
}

public sealed class IntegrationTheoryAttribute : TheoryAttribute
{
    public IntegrationTheoryAttribute()
    {
        if (!PaymentsFactory.IsConfigured) Skip = new IntegrationFactAttribute().Skip;
    }
}

public record TestUser(Guid Id, string Role)
{
    public static TestUser Student() => new(Guid.NewGuid(), "student");
    public static TestUser Professor() => new(Guid.NewGuid(), "professor");
    public static TestUser Admin() => new(Guid.NewGuid(), "admin");

    public string Token()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(PaymentsFactory.JwtSecret));
        var token = new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.NameIdentifier, Id.ToString()), new Claim(ClaimTypes.Role, Role),
                new Claim("firstName", "Ana"), new Claim("lastName", "Anić")],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

// Courses zamena: cene po kursu (null cena = nije uneta), ili simuliran kvar.
public sealed class FakePricing : ICoursePricing
{
    private readonly ConcurrentDictionary<Guid, CoursePrices> _prices = new();

    public volatile bool Unavailable;

    public Guid AddCourse(decimal? individual = 15000, decimal? pair = 11000, decimal? group = 8000, decimal? ebook = 1500)
    {
        var id = Guid.NewGuid();
        Set(id, individual, pair, group, ebook);
        return id;
    }

    public void Set(Guid courseId, decimal? individual, decimal? pair, decimal? group, decimal? ebook, string currency = "RSD") =>
        _prices[courseId] = new CoursePrices(currency, individual, pair, group, ebook);

    public void Clear()
    {
        _prices.Clear();
        Unavailable = false;
    }

    public Task<CoursePrices?> GetAsync(Guid courseId, CancellationToken cancellationToken)
    {
        if (Unavailable) throw new CoursePricingUnavailableException("Courses is down (test).");
        return Task.FromResult(_prices.TryGetValue(courseId, out var p) ? p : null);
    }
}

// Auth zamena: poznati kontakti; nepoznat ili "Auth ne radi" = null.
public sealed class FakeUserDirectory : IUserDirectory
{
    private readonly ConcurrentDictionary<Guid, UserContact> _users = new();

    public void Add(Guid id, string name) => _users[id] = new UserContact(name, $"{id:N}@test.local", "0641234567");
    public void Clear() => _users.Clear();

    public Task<IReadOnlyDictionary<Guid, UserContact>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, UserContact>>(
            _users.Where(u => userIds.Contains(u.Key)).ToDictionary(u => u.Key, u => u.Value));
}

public sealed class TestBus : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly string _exchange;

    private TestBus(IConnection connection, IChannel channel, string exchange)
    {
        _connection = connection;
        _channel = channel;
        _exchange = exchange;
    }

    public static async Task<TestBus> ConnectAsync(string exchange = PaymentsFactory.TestExchange)
    {
        var connection = await new ConnectionFactory { Uri = PaymentsFactory.RabbitMqUri! }.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true);
        return new TestBus(connection, channel, exchange);
    }

    public Task DeleteQueueAsync(string queue) => _channel.QueueDeleteAsync(queue, ifUnused: false, ifEmpty: false);

    public Task<uint> MessageCountAsync(string queue) => _channel.MessageCountAsync(queue);

    public async Task PublishAsync(IntegrationEvent integrationEvent) =>
        await _channel.BasicPublishAsync(_exchange, EventEnvelope.TypeOf(integrationEvent.GetType()),
            JsonSerializer.SerializeToUtf8Bytes(EventEnvelope.From(integrationEvent), EventEnvelope.JsonOptions));

    public static async Task WaitForConsumerAsync(string queue)
    {
        var until = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < until)
        {
            await using var probe = await ConnectAsync();
            try
            {
                if (await probe._channel.ConsumerCountAsync(queue) > 0) return;
            }
            catch (Exception)
            {
                // red jos ne postoji
            }
            await Task.Delay(200);
        }
        throw new TimeoutException($"No consumer attached to {queue}.");
    }

    public async ValueTask DisposeAsync()
    {
        try { await _channel.DisposeAsync(); } catch (Exception) { /* kanal zatvoren posle neuspele provere */ }
        await _connection.DisposeAsync();
    }
}
