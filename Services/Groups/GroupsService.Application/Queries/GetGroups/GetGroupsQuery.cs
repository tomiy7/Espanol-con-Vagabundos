using GroupsService.Domain.Enums;

namespace GroupsService.Application.Queries.GetGroups;

// Svi filteri su opcioni. ProfessorId vraca grupe u kojima taj profesor drzi bar jedan
// termin - "moje grupe", i individualne zahteve upucene njemu koji cekaju potvrdu termina.
public record GetGroupsQuery(Guid? CourseId, GroupStatus? Status, GroupType? Type, Guid? ProfessorId);