namespace AuthService.API.DTOs;

// Profesor za izbor pri individualnom upisu. Bez mejla i telefona: listu vidi svaki ucenik.
public record ProfessorDto(Guid Id, string FullName);

// Ucenik u pretrazi za osoblje (dodavanje u grupu).
public record UserSearchResultDto(Guid Id, string FullName, string Username, string Email);
