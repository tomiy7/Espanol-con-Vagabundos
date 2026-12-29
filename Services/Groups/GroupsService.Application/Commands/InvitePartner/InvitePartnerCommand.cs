using GroupsService.Domain.Enums;

namespace GroupsService.Application.Commands.InvitePartner;

// PaymentPlan: izbor placanja inicijatora (null = odjednom, ili ostaje raniji izbor kod ponovnog poziva).
// InviterEmail: mejl prijavljenog korisnika iz JWT-a (da ne pozove sam sebe).
public record InvitePartnerCommand(
    Guid InviterUserId, string? InviterEmail, string? InviteeEmail, Guid CourseId, PaymentPlan? PaymentPlan = null);

public record InvitePartnerResult(Guid EnrollmentId, Guid InvitationId);