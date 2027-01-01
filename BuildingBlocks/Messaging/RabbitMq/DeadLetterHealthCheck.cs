using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Exceptions;

namespace Messaging.RabbitMq;

// Poruke u "{QueueName}.dead" su dogadjaji koji nisu obradjeni ni posle svih pokusaja
// (npr. izgubljen GroupConfirmed = nema plana placanja). /health tada vraca Degraded
// (i dalje HTTP 200, pa compose i CI smoke ne padaju), da monitoring to primeti.
// Pregled i ponovno slanje: scripts/replay-dead-letters.ps1.
public sealed class DeadLetterHealthCheck : IHealthCheck
{
    private readonly RabbitMqConnection _connection;
    private readonly SubscriptionRegistry _subscriptions;
    private readonly RabbitMqOptions _options;

    public DeadLetterHealthCheck(
        RabbitMqConnection connection, SubscriptionRegistry subscriptions, IOptions<RabbitMqOptions> options)
    {
        _connection = connection;
        _subscriptions = subscriptions;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Servis koji samo objavljuje (npr. Auth) nema svoj red.
        if (_subscriptions.All.Count == 0 || string.IsNullOrWhiteSpace(_options.QueueName))
            return HealthCheckResult.Healthy();

        var deadQueue = RabbitMqTopology.DeadLetterQueue(_options);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));

            var connection = await _connection.GetAsync(timeout.Token);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
            var count = await channel.MessageCountAsync(deadQueue, timeout.Token);

            return count == 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded($"{count} message(s) in dead-letter queue {deadQueue}.");
        }
        catch (OperationInterruptedException)
        {
            // Red jos ne postoji (potrosac se nije prvi put povezao) - nema mrtvih poruka.
            return HealthCheckResult.Healthy();
        }
        catch (Exception e)
        {
            // Nedostupan broker prijavljuje "rabbitmq" provera; ova ne obara /health dvaput.
            return HealthCheckResult.Degraded($"Cannot read dead-letter queue {deadQueue}.", e);
        }
    }
}
