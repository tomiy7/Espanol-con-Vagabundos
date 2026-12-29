using GroupsService.Domain.Enums;

namespace GroupsService.Application.Commands.RespondToInvitation;

// UserId: prijavljeni korisnik (iz JWT-a), mora biti pozvani.
// PaymentPlan: izbor placanja pozvanog (null = odjednom).
public record AcceptInvitationCommand(string Token, Guid UserId, PaymentPlan? PaymentPlan = null);

public record AcceptInvitationResult(Guid GroupId, Guid InviteeEnrollmentId);