using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GroupsService.API.DTOs;
using GroupsService.API.Errors;
using GroupsService.Application.Commands.RespondToInvitation;
using GroupsService.Application.Queries.GetInvitationByToken;
using GroupsService.Application.Queries.GetMyInvitations;

namespace GroupsService.API.Controllers;

// Pozivnice za par. Link iz mejla vodi na stranicu fronta ("prihvati/odbij"), koja:
//   1) GET  /invitations/{token}         - prikaze ko poziva i na koji kurs,
//   2) POST /invitations/{token}/accept  - ili /decline, na klik korisnika.
// GET ne menja stanje (mejl klijenti i skeneri linkova automatski otvaraju linkove, pa
// bi GET koji prihvata poziv mogao da ga prihvati bez korisnika). GET pregled je bez JWT-a,
// a accept/decline traze prijavu kao pozvani korisnik: link moze da procuri (prosledjen
// mejl), a prihvatanje bira nacin placanja i vodi do uplatnica.
[Route("invitations")]
public class InvitationsController : ApiControllerBase
{
    private readonly GetInvitationByTokenHandler _getByToken;
    private readonly GetMyInvitationsHandler _getMine;
    private readonly AcceptInvitationHandler _accept;
    private readonly DeclineInvitationHandler _decline;

    public InvitationsController(
        GetInvitationByTokenHandler getByToken,
        GetMyInvitationsHandler getMine,
        AcceptInvitationHandler accept,
        DeclineInvitationHandler decline)
    {
        _getByToken = getByToken;
        _getMine = getMine;
        _accept = accept;
        _decline = decline;
    }

    // Otvoreni pozivi za mejl prijavljenog korisnika (npr. registrovao se posle poziva).
    [HttpGet("mine")]
    [ProducesResponseType<List<MyInvitationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken) =>
        Ok(await _getMine.Handle(new GetMyInvitationsQuery(CurrentUserEmail), cancellationToken));

    [HttpGet("{token}")]
    [AllowAnonymous]
    [ProducesResponseType<InvitationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByToken(string token)
    {
        var invitation = await _getByToken.Handle(new GetInvitationByTokenQuery(token));
        return invitation == null
            ? ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.InvitationNotFound, "Invitation does not exist.")
            : Ok(invitation);
    }

    [HttpPost("{token}/accept")]
    [ErrorCode(ErrorCodes.CannotAcceptInvitation)]
    [ProducesResponseType<InvitationAcceptedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Accept(string token, [FromBody] AcceptInvitationRequest? request)
    {
        var result = await _accept.Handle(new AcceptInvitationCommand(token, CurrentUserId, CurrentUserEmail, request?.PaymentPlan));
        return Ok(new InvitationAcceptedResponse(result.InviteeEnrollmentId, result.GroupId));
    }

    [HttpPost("{token}/decline")]
    [ErrorCode(ErrorCodes.CannotDeclineInvitation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Decline(string token)
    {
        await _decline.Handle(new DeclineInvitationCommand(token, CurrentUserId, CurrentUserEmail));
        return NoContent();
    }
}
