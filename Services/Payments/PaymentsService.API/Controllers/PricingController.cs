using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentsService.Application.Promotions;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.API.Controllers;

// Cena sa vazecom akcijom za sajt; javno, kao i cene kurseva.
[ApiController]
[AllowAnonymous]
[Route("pricing")]
public class PricingController(PromotionQueries queries) : ControllerBase
{
    [HttpGet("quote")]
    [ProducesResponseType<QuoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Quote(
        [FromQuery, Required] Guid? courseId, [FromQuery, Required] PriceType? type, CancellationToken cancellationToken) =>
        Ok(await queries.Quote(new GetQuoteQuery(courseId!.Value, type!.Value), cancellationToken));
}
