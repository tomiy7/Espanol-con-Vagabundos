using System.Threading.RateLimiting;
using AuthService.API.DTOs;
using Microsoft.AspNetCore.RateLimiting;

namespace AuthService.API.Services;

// Prijava, registracija i mejlovi za nalog su javni: broj pokusaja je ogranicen po adresi i ruti,
// da se lozinka ne pogadja i da se tudje sanduce ne zatrpava. Iza proxy-ja je potrebno
// ASPNETCORE_FORWARDEDHEADERS_ENABLED=true (inace svi dele adresu proxy-ja).
public static class PublicAccountRateLimit
{
    public const string Policy = "public-account";
    private const int DefaultAttemptsPerMinute = 20;

    public static IServiceCollection AddPublicAccountRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        var attempts = configuration.GetValue("RateLimit:AttemptsPerMinute", DefaultAttemptsPerMinute);
        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Policy, context => RateLimitPartition.GetFixedWindowLimiter(
                (context.Connection.RemoteIpAddress, context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant()),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = attempts, Window = TimeSpan.FromMinutes(1) }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                    response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString();

                await response.WriteAsJsonAsync(
                    new ErrorResponseDto { Error = "TOO_MANY_REQUESTS", Message = "Too many attempts. Try again in a minute." },
                    cancellationToken);
            };
        });
    }
}
