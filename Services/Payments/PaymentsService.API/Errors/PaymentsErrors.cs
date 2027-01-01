using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using PaymentsService.Application;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;

namespace PaymentsService.API.Errors;

// Stabilni kodovi gresaka koje front mapira na svoje poruke (isti oblik kao Groups/Courses).
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string BusinessRule = "BUSINESS_RULE_VIOLATION";
    public const string Conflict = "CONFLICT";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string Internal = "INTERNAL_ERROR";

    public const string InvalidPayment = "INVALID_PAYMENT";
    public const string CannotConfirm = "CANNOT_CONFIRM";
    public const string CannotCancel = "CANNOT_CANCEL";
    public const string CannotReissue = "CANNOT_REISSUE";
    public const string CannotChangePlan = "CANNOT_CHANGE_PLAN";
    public const string PlanHasPayments = "PLAN_HAS_PAYMENTS";
    public const string CannotResolveReview = "CANNOT_RESOLVE_REVIEW";
    public const string AlreadyOwned = "ALREADY_OWNED";
    public const string CoursePaymentIsAutomatic = "COURSE_PAYMENT_IS_AUTOMATIC";
    public const string PricingUnavailable = "PRICING_UNAVAILABLE";
    public const string InvalidPromotion = "INVALID_PROMOTION";
    public const string CannotEndPromotion = "CANNOT_END_PROMOTION";
    public const string NoSlip = "NO_PAYMENT_SLIP";
    public const string ReceiverNotConfigured = "PAYMENT_SLIPS_UNAVAILABLE";

    public static string ForStatus(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => ValidationFailed,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status409Conflict => Conflict,
        _ => Internal
    };
}

// Kod greske za akciju (npr. CANNOT_CONFIRM) kad domen odbije operaciju.
[AttributeUsage(AttributeTargets.Method)]
public sealed class ErrorCodeAttribute(string code) : Attribute
{
    public string Code { get; } = code;
}

// Izuzeci -> ProblemDetails sa "code". Domen ne zna za HTTP; status se odlucuje ovde.
public sealed class PaymentsExceptionHandler(IProblemDetailsService problemDetails, ILogger<PaymentsExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var actionCode = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint?
            .Metadata.GetMetadata<ErrorCodeAttribute>()?.Code;

        var (status, code, detail) = exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message),
            AlreadyOwnedException e => (StatusCodes.Status409Conflict, ErrorCodes.AlreadyOwned, e.Message),
            PlanHasPaymentsException e => (StatusCodes.Status409Conflict, ErrorCodes.PlanHasPayments, e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, ErrorCodes.Conflict,
                "The data was changed in the meantime. Please try again."),
            // Dva istovremena zahteva (npr. dve kupovine iste e-knjige): drugi pokusaj vraca postojece.
            DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation } } =>
                (StatusCodes.Status409Conflict, ErrorCodes.Conflict, "The same request is already being processed. Please try again."),
            CoursePricingUnavailableException => (StatusCodes.Status503ServiceUnavailable, ErrorCodes.PricingUnavailable,
                "Prices are not available right now. Please try again later."),
            PaymentsDomainException e => (StatusCodes.Status400BadRequest, actionCode ?? ErrorCodes.BusinessRule, e.Message),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, "Authentication is required."),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.Internal, "An unexpected error occurred.")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogWarning("Request {Method} {Path} rejected with {Status} {Code}: {Message}",
                httpContext.Request.Method, httpContext.Request.Path, status, code, exception.Message);

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = ReasonPhrases.GetReasonPhrase(status),
                Detail = detail,
                Extensions = { ["code"] = code }
            }
        });
    }
}
