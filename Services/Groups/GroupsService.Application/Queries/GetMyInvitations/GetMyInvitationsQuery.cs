namespace GroupsService.Application.Queries.GetMyInvitations;

// Email: mejl prijavljenog korisnika (iz JWT-a).
public record GetMyInvitationsQuery(string? Email);

public record MyInvitationDto(string Token, Guid CourseId, string? CourseName, string? InviterName, DateTime ExpiresAt);
