using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentsService.API.Documents;
using PaymentsService.API.DTOs;
using PaymentsService.API.Errors;
using PaymentsService.API.Security;
using PaymentsService.Application.Plans;
using PaymentsService.Domain.Exceptions;

namespace PaymentsService.API.Controllers;

// Rute za druge servise, ne za front (reverse proxy ne propusta /internal).
[ApiController]
[AllowAnonymous]
[RequireServiceKey]
[Route("internal/payments")]
[ApiExplorerSettings(IgnoreApi = true)]
public class InternalPaymentsController : ControllerBase
{
    private const int MaxPayerNameLength = 70;

    private readonly PlanQueries _queries;
    private readonly PaymentSlips _slips;

    public InternalPaymentsController(PlanQueries queries, PaymentSlips slips)
    {
        _queries = queries;
        _slips = slips;
    }

    // Podaci i PDF za mejl. POST jer ime uplatioca ide u telu, da ne ostane u logovima.
    // 409 = uplata je u medjuvremenu placena ili ponistena, pa mejl vise ne treba.
    [HttpPost("{paymentId:guid}/slip")]
    public async Task<IActionResult> Slip(Guid paymentId, InternalSlipRequest request, CancellationToken cancellationToken)
    {
        if (!_slips.ReceiverConfigured)
            return Error(StatusCodes.Status503ServiceUnavailable, ErrorCodes.ReceiverNotConfigured, "Payment slips are not available right now.");

        (Domain.Entities.Payment Payment, string Purpose)? found;
        try
        {
            found = await _queries.ForSlip(new GetPaymentByIdQuery(paymentId, Guid.Empty, IsStaff: true), cancellationToken);
        }
        catch (PaymentsDomainException e)
        {
            return Error(StatusCodes.Status409Conflict, ErrorCodes.NoSlip, e.Message);
        }

        if (found is not { } slip)
            return Error(StatusCodes.Status404NotFound, "PAYMENT_NOT_FOUND", "Payment does not exist.");

        var payer = request.PayerName?.Trim() ?? string.Empty;
        var (data, _, pdf) = _slips.Create(slip.Payment, slip.Purpose, payer.Length > MaxPayerNameLength ? payer[..MaxPayerNameLength] : payer);
        return Ok(new InternalSlipResponse(
            data.Amount, data.Currency, data.DueAt, data.ReceiverName, data.ReceiverAccount,
            data.Model, data.ReferenceNumber, data.Purpose, pdf));
    }

    private ObjectResult Error(int status, string code, string detail)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: detail);
        problem.Extensions["code"] = code;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
