using GroupsService.Application.Interfaces;
using GroupsService.Application.Options;
using GroupsService.Domain.Enums;
using Microsoft.Extensions.Options;

namespace GroupsService.Application.Queries.GetFrozenEnrollments;

public record FrozenEnrollmentDto(
    Guid EnrollmentId, Guid UserId, string? FullName, Guid CourseId, Guid? GroupId, GroupStatus? GroupStatus,
    DateTime FrozenAt, int DaysFrozen, bool Expired);

// Spisak za osoblje: zamrznuti upisi, najduzi prvi, sa oznakom da je dozvoljeno vreme isteklo.
public class GetFrozenEnrollmentsHandler
{
    private readonly IEnrollmentRepository _enrollments;
    private readonly IUserDirectory _users;
    private readonly EnrollmentOptions _options;

    public GetFrozenEnrollmentsHandler(
        IEnrollmentRepository enrollments, IUserDirectory users, IOptions<EnrollmentOptions> options)
    {
        _enrollments = enrollments;
        _users = users;
        _options = options.Value;
    }

    public async Task<List<FrozenEnrollmentDto>> Handle(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var frozen = await _enrollments.GetFrozenAsync(cancellationToken);

        // Zamrznutih je malo, a ime je best-effort (kao u pregledu grupe).
        var contacts = await Task.WhenAll(frozen.Select(f => _users.GetUserContactAsync(f.Enrollment.UserId, cancellationToken)));
        return frozen.Select((f, i) => new FrozenEnrollmentDto(
            f.Enrollment.Id, f.Enrollment.UserId, contacts[i]?.FullName, f.Enrollment.CourseId, f.Enrollment.GroupId, f.GroupStatus,
            f.Enrollment.FrozenAt!.Value, (int)(now - f.Enrollment.FrozenAt.Value).TotalDays,
            f.Enrollment.IsFreezeExpired(_options.MaxFreezeDays, now))).ToList();
    }
}
