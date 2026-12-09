namespace AuthService.API.DTOs;

public class UserDetailResponseDto
{
    public Guid Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public bool EmailConfirmed { get; set; }

    public DateTime CreatedAt { get; set; }
}