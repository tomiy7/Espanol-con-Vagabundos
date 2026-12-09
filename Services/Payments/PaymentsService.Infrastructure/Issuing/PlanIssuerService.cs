using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;

namespace PaymentsService.Infrastructure.Issuing;

public sealed class IssuerOptions
{
    public const string SectionName = "Payments:Issuer";

    // Koliko cesto se ponovo pokusava za planove koji cekaju cenu (nije uneta / Courses ne radi).
    public int IntervalSeconds { get; set; } = 60;
}

// Signal "pojavio se plan koji ceka cenu" - budi izdavaca odmah, bez cekanja intervala.
public sealed class PlanIssuerSignal : IPlanIssuerSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => _channel.Writer.TryWrite(true);

    internal ChannelReader<bool> Reader => _channel.Reader;
}

// Pozadinski izdavac uplatnica: na signal i periodicno izdaje uplate planovima koji cekaju
// cenu. Greska u jednom krugu se samo loguje - sledeci krug pokusava ponovo.
public sealed class PlanIssuerService(
    IServiceScopeFactory scopes,
    PlanIssuerSignal signal,
    IOptions<IssuerOptions> options,
    ILogger<PlanIssuerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IssueAwaitingPlansHandler>().Handle(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Issuing payment plans failed; retrying in {Interval}", interval);
            }

            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wait.CancelAfter(interval);
            try
            {
                await signal.Reader.ReadAsync(wait.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // isteklo je cekanje - novi krug
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
