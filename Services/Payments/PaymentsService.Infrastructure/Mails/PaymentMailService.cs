using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Application.Plans;

namespace PaymentsService.Infrastructure.Mails;

// Pozadinska provera uplata za mejl. Greska u jednom krugu se loguje, sledeci pokusava ponovo.
public sealed class PaymentMailService(
    IServiceScopeFactory scopes,
    ISlipAvailability slips,
    IOptions<PaymentMailOptions> options,
    ILogger<PaymentMailService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!slips.Available)
            logger.LogWarning("Payment mails are paused: Payments:Receiver:Account or ServiceAuth:ApiKey is not configured.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<PaymentMailsHandler>().Handle(stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(e, "Checking payments for mails failed; retrying in {Seconds} s", options.Value.IntervalSeconds);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // gasenje servisa
        }
    }
}
