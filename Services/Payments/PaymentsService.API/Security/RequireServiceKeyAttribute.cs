using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using PaymentsService.API.Errors;

namespace PaymentsService.API.Security;

// Kljuc kojim se drugi servisi (Notifications) predstavljaju: PAYMENTS_SERVICE_TOKEN u .env.
// Prazan = interne rute odbijaju sve; kraci od 32 znaka = servis ne startuje.
public sealed class ServiceAuthOptions
{
    public const string SectionName = "ServiceAuth";
    public const int MinKeyLength = 32;

    public string ApiKey { get; set; } = string.Empty;

    public bool IsValid() => string.IsNullOrWhiteSpace(ApiKey) || ApiKey.Length >= MinKeyLength;
}

// Pristup internoj ruti samo uz zaglavlje X-Service-Key. JWT (ni admina) ovde ne vazi.
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireServiceKeyAttribute : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Service-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var key = context.HttpContext.RequestServices.GetRequiredService<IOptions<ServiceAuthOptions>>().Value.ApiKey;
        var presented = context.HttpContext.Request.Headers[HeaderName].ToString();
        if (!string.IsNullOrWhiteSpace(key)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented), Encoding.UTF8.GetBytes(key)))
            return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = "A valid service key is required.",
            Extensions = { ["code"] = ErrorCodes.Unauthorized }
        }) { StatusCode = StatusCodes.Status401Unauthorized, ContentTypes = { "application/problem+json" } };
    }
}
