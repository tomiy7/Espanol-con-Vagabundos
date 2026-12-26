namespace GroupsService.Application.Commands.RespondToInvitation;

// UserId: prijavljeni korisnik (iz JWT-a), mora biti pozvani.
public record DeclineInvitationCommand(string Token, Guid UserId);