namespace GroupsService.Application.Commands.MoveMember;

public record MoveMemberCommand(Guid GroupId, Guid EnrollmentId, Guid TargetGroupId);
