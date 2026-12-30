using GroupsService.Application.Interfaces;
using GroupsService.Application.Queries.GetAvailableGroups;
using GroupsService.Domain.Enums;

namespace GroupsService.Application.Queries.GetGroups;

public class GetGroupsHandler
{
    private readonly IGroupRepository _repository;
    private readonly IEnrollmentRepository _enrollments;

    public GetGroupsHandler(IGroupRepository repository, IEnrollmentRepository enrollments)
    {
        _repository = repository;
        _enrollments = enrollments;
    }
    
    public async Task<List<GroupSummaryDto>> Handle(GetGroupsQuery query, CancellationToken cancellationToken)
    {
        var groups = await _repository.GetListAsync(query.CourseId, query.Status, query.Type, query.ProfessorId);
        var requested = await _enrollments.GetRequestedProfessorsAsync(
            groups.Where(g => g.Type == GroupType.Individual).Select(g => g.Id).ToList(), cancellationToken);

        return groups.Select(g => GetAvailableGroupsHandler.MapToDto(g) with
        {
            RequestedProfessorId = requested.TryGetValue(g.Id, out var professorId) ? professorId : null
        }).ToList();
    }
}