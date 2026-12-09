using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AuthService.API.Entities;

namespace AuthService.API.Services;

// Pristup drugih servisa (Groups, Notifications) bez admin JWT-a koji istice.
// Servis salje "Authorization: Bearer <ServiceAuth:ApiKey>" (kod njih je to
// AuthService:ServiceAdminToken = AUTH_SERVICE_ADMIN_TOKEN u .env). Ako se kljuc
// poklopi, zahtev dobija ulogu admina, ali SAMO za citanje korisnika:
// GET /auth/admin/users i GET /auth/admin/users/{id}. Sve ostalo i dalje trazi pravi JWT.
// Ako ServiceAuth:ApiKey nije podesen, middleware ne radi nista.
public class ServiceApiKeyMiddleware
{
    private const string AllowedPathPrefix = "/auth/admin/users";

    private readonly RequestDelegate _next;
    private readonly byte[]? _key;

    public ServiceApiKeyMiddleware(RequestDelegate next, IConfiguration config)
    {
        _next = next;

        var key = config["ServiceAuth:ApiKey"];
        _key = string.IsNullOrWhiteSpace(key) || key.Length < 32 ? null : Encoding.UTF8.GetBytes(key);
    }

    public Task InvokeAsync(HttpContext context)
    {
        if (_key != null
            && HttpMethods.IsGet(context.Request.Method)
            && context.Request.Path.StartsWithSegments(AllowedPathPrefix)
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

    private bool IsServiceKey(string authorization)
    {
        const string prefix = "Bearer ";

        if (!authorization.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var presented = Encoding.UTF8.GetBytes(authorization[prefix.Length..].Trim());
        return CryptographicOperations.FixedTimeEquals(presented, _key);
    }
}
