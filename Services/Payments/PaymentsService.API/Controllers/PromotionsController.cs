using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentsService.API.Constants;
using PaymentsService.API.Errors;
using PaymentsService.Application.Promotions;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.API.Controllers;

// StartsAt prazno = odmah; CourseId i Type prazni = svi. Kraj nije ukljucen.
public sealed record CreatePromotionRequest(
    [Required] string Name, int Percent, Guid? CourseId, PriceType? Type, DateTime? StartsAt, [Required] DateTime? EndsAt);

// Akcije unosi, prekida i ponistava osoblje (profesor ili admin).
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("payments/promotions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class PromotionsController(PromotionCommands commands, PromotionQueries queries) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ProducesResponseType<List<PromotionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) => Ok(await queries.GetAll(cancellationToken));

    [HttpPost]
    [ErrorCode(ErrorCodes.InvalidPromotion)]
    [ProducesResponseType<PromotionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(CreatePromotionRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.Handle(new CreatePromotionCommand(
            request.Name, request.Percent, request.CourseId, request.Type, request.StartsAt, request.EndsAt!.Value, CurrentUserId),
            cancellationToken));

    [HttpPost("{promotionId:guid}/end")]
    [ErrorCode(ErrorCodes.CannotEndPromotion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> End(Guid promotionId, CancellationToken cancellationToken)
    {
        await commands.Handle(new EndPromotionCommand(promotionId, CurrentUserId), cancellationToken);
        return NoContent();
    }

    [HttpPost("{promotionId:guid}/void")]
    [ErrorCode(ErrorCodes.CannotEndPromotion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Void(Guid promotionId, CancellationToken cancellationToken)
    {
        await commands.Handle(new VoidPromotionCommand(promotionId, CurrentUserId), cancellationToken);
        return NoContent();
    }
}
