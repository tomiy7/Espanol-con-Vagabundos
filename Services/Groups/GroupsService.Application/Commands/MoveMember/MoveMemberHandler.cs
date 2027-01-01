using GroupsService.Application.Interfaces;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Exceptions;

namespace GroupsService.Application.Commands.MoveMember;

// Osoblje premesta ucenika u drugu grupu istog kursa. Upis (Id, izbor placanja) ostaje isti,
// pa nema otkazivanja ni novog upisa; pravila su u Group.MoveMemberTo.
public class MoveMemberHandler
{
    private readonly IGroupRepository _groupRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;

    public MoveMemberHandler(IGroupRepository groupRepository, IEnrollmentRepository enrollmentRepository)
    {
        _groupRepository = groupRepository;
        _enrollmentRepository = enrollmentRepository;
    }

    public async Task Handle(MoveMemberCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = await _groupRepository.GetByIdAsync(command.GroupId)
            ?? throw EntityNotFoundException.Group(command.GroupId);
        var target = await _groupRepository.GetByIdAsync(command.TargetGroupId)
            ?? throw EntityNotFoundException.Group(command.TargetGroupId);

        var enrollment = await _enrollmentRepository.GetByIdAsync(command.EnrollmentId);
        if (enrollment is null || !source.HasMember(enrollment.Id))
            throw EntityNotFoundException.Enrollment(command.EnrollmentId);

        var sourceWasReady = source.Status == GroupStatus.Ready;
        var targetWasReady = target.Status == GroupStatus.Ready;

        source.MoveMemberTo(target, enrollment.Id);

        // Upit ide u bazu, gde je premesteni upis jos u staroj grupi, pa se on izuzima.
        if (sourceWasReady && source.Status == GroupStatus.Forming)
            foreach (var other in (await _enrollmentRepository.GetByGroupIdAsync(source.Id))
                         .Where(e => e.Id != enrollment.Id && e.Status == EnrollmentStatus.Ready))
                other.RevertToSearching();

        if (!targetWasReady && target.Status == GroupStatus.Ready)
            foreach (var other in (await _enrollmentRepository.GetByGroupIdAsync(target.Id))
                         .Where(e => e.Id != enrollment.Id && e.Status == EnrollmentStatus.Searching))
                other.MarkReady();

        // LeaveGroup ne salje "ponovo trazis grupu" (za razliku od RevertToSearching).
        enrollment.LeaveGroup();
        enrollment.AssignToGroup(target.Id);
        if (target.Status == GroupStatus.Ready)
            enrollment.MarkReady();

        // Repozitorijumi dele isti DbContext: jedno snimanje = jedna transakcija za obe grupe i upise.
        cancellationToken.ThrowIfCancellationRequested();
        await _groupRepository.SaveChangesAsync();
    }
}
