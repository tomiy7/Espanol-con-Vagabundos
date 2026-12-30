using GroupsService.Application.Interfaces;

namespace GroupsService.Application.Queries.GetMyInvitations;

public class GetMyInvitationsHandler
{
    private const int Limit = 20;

    private readonly IPartnerInvitationRepository _invitations;
    private readonly IUserDirectory _users;
    private readonly ICourseDirectory _courses;

    public GetMyInvitationsHandler(
        IPartnerInvitationRepository invitations, IUserDirectory users, ICourseDirectory courses)
    {
        _invitations = invitations;
        _users = users;
        _courses = courses;
    }

    public async Task<List<MyInvitationDto>> Handle(GetMyInvitationsQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Email))
            return [];

        var invitations = await _invitations.GetOpenForEmailAsync(
            query.Email.Trim().ToLowerInvariant(), Limit, cancellationToken);

        // Imena su best-effort (null ako Auth/Courses ne odgovore), svako se cita jednom.
        var courseNames = new Dictionary<Guid, string?>();
        foreach (var id in invitations.Select(i => i.CourseId).Distinct())
            courseNames[id] = await _courses.GetCourseNameAsync(id, cancellationToken);

        var inviterNames = new Dictionary<Guid, string?>();
        foreach (var id in invitations.Select(i => i.InviterUserId).Distinct())
            inviterNames[id] = (await _users.GetUserContactAsync(id, cancellationToken))?.FullName;

        return invitations.Select(i => new MyInvitationDto(
            i.Token, i.CourseId, courseNames[i.CourseId], inviterNames[i.InviterUserId], i.ExpiresAt)).ToList();
    }
}
