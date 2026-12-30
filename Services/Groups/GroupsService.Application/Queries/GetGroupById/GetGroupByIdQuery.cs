using GroupsService.Application.Queries.GetAvailableGroups;
using GroupsService.Domain.Enums;

namespace GroupsService.Application.Queries.GetGroupById;

public record GetGroupByIdQuery(Guid GroupId);

// Clan grupe za profesora/admina: upis, korisnik (ime, mejl i telefon iz Auth-a, prazno
// ako nije dostupno) i status upisa. Profesor kontakt ucenika cita ovde, ne iz Auth-a.
// Napredak po lekcijama vodi Courses.
public record GroupMemberDto(
    Guid EnrollmentId,
    Guid UserId,
    string? FullName,
    EnrollmentStatus Status,
    string? Email = null,
    string? Phone = null);

public record GroupDetailDto(
    Guid Id,
    Guid CourseId,
    GroupType Type,
    GroupStatus Status,
    int MinSize,
    int MaxSize,
    DateTime? FormationWindowEndsAt,
    DateTime? StartedAt,
    DateTime? PlannedStartAt,
    DateTime? ConfirmedAt,
    List<SlotDto> Slots,
    List<GroupMemberDto> Members,
    Guid? RequestedProfessorId = null);
