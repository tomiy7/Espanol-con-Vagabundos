using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GroupsService.API.Constants;
using GroupsService.API.DTOs;
using GroupsService.API.Errors;
using GroupsService.Application.Commands.AssignProfessorToSlot;
using GroupsService.Application.Commands.CompleteGroup;
using GroupsService.Application.Commands.CreateGroup;
using GroupsService.Application.Commands.DissolveGroup;
using GroupsService.Application.Commands.JoinGroup;
using GroupsService.Application.Commands.MoveMember;
using GroupsService.Application.Commands.SchedulePlannedStart;
using GroupsService.Application.Commands.StartGroup;
using GroupsService.Application.Interfaces;
using GroupsService.Application.Queries.GetAvailableGroups;
using GroupsService.Application.Queries.GetGroupById;
using GroupsService.Application.Queries.GetGroups;
using GroupsService.Domain.Enums;

namespace GroupsService.API.Controllers;

// Grupe i termini. Sve osim liste dostupnih grupa je za osoblje (profesor ili admin);
// profesori imaju ista prava kao admin, a trag svake akcije ostaje u audit logu.
[Route("groups")]
public class GroupsController : ApiControllerBase
{
    private readonly GetAvailableGroupsHandler _getAvailable;
    private readonly GetGroupsHandler _getGroups;
    private readonly GetGroupByIdHandler _getGroupById;
    private readonly CreateGroupHandler _createGroup;
    private readonly JoinGroupHandler _joinGroup;
    private readonly MoveMemberHandler _moveMember;
    private readonly DissolveGroupHandler _dissolveGroup;
    private readonly AssignProfessorToSlotHandler _assignProfessor;
    private readonly StartGroupHandler _startGroup;
    private readonly CompleteGroupHandler _completeGroup;
    private readonly SchedulePlannedStartHandler _schedulePlannedStart;
    private readonly IAuditLog _audit;

    public GroupsController(
        GetAvailableGroupsHandler getAvailable,
        GetGroupsHandler getGroups,
        GetGroupByIdHandler getGroupById,
        CreateGroupHandler createGroup,
        JoinGroupHandler joinGroup,
        MoveMemberHandler moveMember,
        DissolveGroupHandler dissolveGroup,
        AssignProfessorToSlotHandler assignProfessor,
        StartGroupHandler startGroup,
        CompleteGroupHandler completeGroup,
        SchedulePlannedStartHandler schedulePlannedStart,
        IAuditLog audit)
    {
        _getAvailable = getAvailable;
        _getGroups = getGroups;
        _getGroupById = getGroupById;
        _createGroup = createGroup;
        _joinGroup = joinGroup;
        _moveMember = moveMember;
        _dissolveGroup = dissolveGroup;
        _assignProfessor = assignProfessor;
        _startGroup = startGroup;
        _completeGroup = completeGroup;
        _schedulePlannedStart = schedulePlannedStart;
        _audit = audit;
    }

    // Grupe u koje ucenik moze da udje (otvorene, nisu pune, rok nije istekao).
    // Jedina ruta ovde dostupna i ucenicima.
    [HttpGet("available")]
    [ProducesResponseType<List<GroupSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAvailable([FromQuery] Guid courseId)
    {
        if (courseId == Guid.Empty)
            return ProblemWithCode(StatusCodes.Status400BadRequest, ErrorCodes.InvalidCourseId, "courseId is required.");

        return Ok(await _getAvailable.Handle(new GetAvailableGroupsQuery(courseId)));
    }

    // Lista grupa za osoblje; svi filteri su opcioni. professorId vraca grupe u kojima profesor
    // drzi termin i individualne zahteve upucene njemu koji cekaju potvrdu termina.
    [HttpGet]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<List<GroupSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroups(
        [FromQuery] Guid? courseId, [FromQuery] GroupStatus? status,
        [FromQuery] GroupType? type, [FromQuery] Guid? professorId, CancellationToken cancellationToken) =>
        Ok(await _getGroups.Handle(new GetGroupsQuery(courseId, status, type, professorId), cancellationToken));

    [HttpGet("{groupId:guid}")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<GroupDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroup(Guid groupId)
    {
        var group = await _getGroupById.Handle(new GetGroupByIdQuery(groupId));
        return group == null
            ? ProblemWithCode(StatusCodes.Status404NotFound, ErrorCodes.GroupNotFound, "Group does not exist.")
            : Ok(group);
    }

    // Osoblje otvara grupu sa gotovim rasporedom (tacno 3 termina, npr. pon/sre/pet).
    [HttpPost]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotCreateGroup)]
    [ProducesResponseType<GroupCreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateGroup(CreateGroupRequest request)
    {
        var slots = request.Slots.Select(s => new SlotInput(s.DayOfWeek, s.Time, s.ProfessorId)).ToList();
        var result = await _createGroup.Handle(new CreateGroupCommand(
            CurrentUserId, IsAdmin, request.CourseId, slots, request.FormationWindowDays));

        await _audit.RecordAsync(CurrentUserId, "CreateGroup", "Group", result.GroupId, $"course={request.CourseId}");
        return CreatedAtAction(nameof(GetGroup), new { groupId = result.GroupId }, new GroupCreatedResponse(result.GroupId));
    }

    // Osoblje ubacuje ucenika u grupu (npr. po odgovorima iz Google forme). Izbacivanje ide
    // kroz POST /enrollments/{id}/cancel, a premestanje kroz /move ispod.
    [HttpPost("{groupId:guid}/members")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotAddMember)]
    [ProducesResponseType<EnrollmentCreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddMember(Guid groupId, AddMemberRequest request)
    {
        var result = await _joinGroup.Handle(new JoinGroupCommand(request.UserId, groupId, AddedByStaff: true, request.PaymentPlan));

        await _audit.RecordAsync(CurrentUserId, "AddMember", "Group", groupId,
            $"user={request.UserId}, enrollment={result.EnrollmentId}");
        return CreatedAtAction(nameof(EnrollmentsController.GetById), "Enrollments",
            new { enrollmentId = result.EnrollmentId },
            new EnrollmentCreatedResponse(result.EnrollmentId, result.GroupId));
    }

    // Premestanje ucenika u drugu grupu istog kursa pre pocetka (dogovor sa ucenikom je van
    // sistema). Upis i izbor placanja ostaju isti; ucenik dobija mejl sa novim terminima.
    [HttpPost("{groupId:guid}/members/{enrollmentId:guid}/move")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotMoveMember)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MoveMember(
        Guid groupId, Guid enrollmentId, MoveMemberRequest request, CancellationToken cancellationToken)
    {
        await _moveMember.Handle(new MoveMemberCommand(groupId, enrollmentId, request.TargetGroupId), cancellationToken);

        await _audit.RecordAsync(CurrentUserId, "MoveMember", "Group", groupId,
            $"enrollment={enrollmentId}, target={request.TargetGroupId}");
        return NoContent();
    }

    // Dodela ili izmena profesora i termina (za Pair/Individual profesor potvrdjuje
    // termin tek posle upisa). Vec dodeljen termin menja osoblje (zapis u audit logu).
    [HttpPost("{groupId:guid}/assign-professor-slot")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotAssign)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignProfessorToSlot(Guid groupId, AssignProfessorToSlotRequest request)
    {
        await _assignProfessor.Handle(new AssignProfessorToSlotCommand(
            groupId, request.SlotIndex, request.DayOfWeek, request.Time, request.ProfessorId, IsStaff));

        await _audit.RecordAsync(CurrentUserId, "AssignSlot", "Group", groupId,
            $"slot={request.SlotIndex}, {request.DayOfWeek} {request.Time}, professor={request.ProfessorId}");
        return NoContent();
    }

    // Planirani datum prvog casa (postavljanje ili pomeranje), samo pre starta grupe.
    // Kad grupa ima i dovoljno clanova i datum, postaje potvrdjena i izdaju se uplatnice.
    [HttpPut("{groupId:guid}/planned-start")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotSchedule)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SchedulePlannedStart(
        Guid groupId, SchedulePlannedStartRequest request, CancellationToken cancellationToken)
    {
        await _schedulePlannedStart.Handle(
            new SchedulePlannedStartCommand(groupId, request.PlannedStartAt), cancellationToken);

        await _audit.RecordAsync(CurrentUserId, "SchedulePlannedStart", "Group", groupId,
            $"plannedStartAt={request.PlannedStartAt:O}");
        return NoContent();
    }

    // Telo je opciono: { "force": true } pokrece grupu ispod minimuma, a unlockStartsAt
    // pomera pocetak otvaranja lekcija.
    [HttpPost("{groupId:guid}/start")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotStart)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Start(Guid groupId, [FromBody] StartGroupRequest? request)
    {
        var force = request?.Force ?? false;
        await _startGroup.Handle(new StartGroupCommand(groupId, force, request?.UnlockStartsAt));

        await _audit.RecordAsync(CurrentUserId, "StartGroup", "Group", groupId,
            $"force={force}, unlockStartsAt={request?.UnlockStartsAt:O}");
        return NoContent();
    }

    // Zatvaranje prazne grupe koja nije pocela: oslobadja termine profesora.
    [HttpPost("{groupId:guid}/dissolve")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotDissolve)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Dissolve(Guid groupId, CancellationToken cancellationToken)
    {
        await _dissolveGroup.Handle(new DissolveGroupCommand(groupId), cancellationToken);
        await _audit.RecordAsync(CurrentUserId, "DissolveGroup", "Group", groupId);
        return NoContent();
    }

    // Rucno zatvaranje (osoblje, tesko se vraca - zapis u audit logu). Automatski se grupa zatvara kad svi
    // clanovi koji nisu otkazani ili zamrznuti zavrse kurs (vidi CourseCompletedHandler).
    [HttpPost("{groupId:guid}/complete")]
    [Authorize(Roles = Roles.Staff)]
    [ErrorCode(ErrorCodes.CannotComplete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Complete(Guid groupId)
    {
        await _completeGroup.Handle(new CompleteGroupCommand(groupId));
        await _audit.RecordAsync(CurrentUserId, "CompleteGroup", "Group", groupId);
        return NoContent();
    }
}
