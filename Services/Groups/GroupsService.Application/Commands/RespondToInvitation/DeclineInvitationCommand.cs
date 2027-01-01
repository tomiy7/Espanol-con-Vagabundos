namespace GroupsService.Application.Commands.RespondToInvitation;

// UserId i UserEmail: prijavljeni korisnik (iz JWT-a); mejl mora biti onaj na koji je poziv poslat.
public record DeclineInvitationCommand(string Token, Guid UserId, string? UserEmail);