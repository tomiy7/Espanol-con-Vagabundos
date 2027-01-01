using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AuthService.API.Entities;

namespace AuthService.API.Services;

// Pristup drugih servisa (Groups, Notifications) bez admin JWT-a koji istice.
// Servis salje "Authorization: Bearer <ServiceAuth:ApiKey>" (kod njih je to
// AuthService:ServiceAdminToken = AUTH_SERVICE_ADMIN_TOKEN u .env). Ako se kljuc
// poklopi, zahtev dobija ulogu admina, ali SAMO za citanje jednog korisnika po id-u:
// GET /auth/admin/users/{id}. Lista svih korisnika i sve ostalo i dalje traze pravi JWT.
// Ako ServiceAuth:ApiKey nije podesen, middleware ne radi nista. Ako je podesen, a kraci
// od 32 znaka, servis ne startuje (umesto da se kljuc tiho ignorise).
public class ServiceApiKeyMiddleware
{
    private const string AllowedPathPrefix = "/auth/admin/users";
    private const int MinKeyLength = 32;

    private readonly RequestDelegate _next;
    private readonly byte[]? _key;

    public ServiceApiKeyMiddleware(RequestDelegate next, IConfiguration config)
    {
        _next = next;

        var key = config["ServiceAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            return;

        if (key.Length < MinKeyLength)
            throw new InvalidOperationException(
                $"ServiceAuth:ApiKey must be at least {MinKeyLength} characters long.");

        _key = Encoding.UTF8.GetBytes(key);
    }

    public Task InvokeAsync(HttpContext context)
    {
        if (_key != null
            && HttpMethods.IsGet(context.Request.Method)
            && IsSingleUserPath(context.Request.Path)
            && IsServiceKey(context.Request.Headers.Authorization.ToString()))
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Name, "internal-service"),
                    new Claim(ClaimTypes.Role, Roles.Admin)
                ],
                authenticationType: "ServiceApiKey");

            context.User = new ClaimsPrincipal(identity);
        }

        return _next(context);
    }

    // Tacno /auth/admin/users/{guid}, bez daljih segmenata.
    private static bool IsSingleUserPath(PathString path) =>
        path.StartsWithSegments(AllowedPathPrefix, out var rest)
        && rest.HasValue
        && Guid.TryParse(rest.Value!.TrimStart('/'), out _);

    private bool IsServiceKey(string authorization)
    {
        const string prefix = "Bearer ";

        if (!authorization.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var presented = Encoding.UTF8.GetBytes(authorization[prefix.Length..].Trim());
        return CryptographicOperations.FixedTimeEquals(presented, _key);
    }
}
