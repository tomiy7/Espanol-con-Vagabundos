using GroupsService.Domain.Enums;

namespace GroupsService.Application.Commands.RespondToInvitation;

// UserId i UserEmail: prijavljeni korisnik (iz JWT-a); mejl mora biti onaj na koji je poziv poslat.
// PaymentPlan: izbor placanja pozvanog (null = odjednom).
public record AcceptInvitationCommand(string Token, Guid UserId, string? UserEmail, PaymentPlan? PaymentPlan = null);

public record AcceptInvitationResult(Guid GroupId, Guid InviteeEnrollmentId);