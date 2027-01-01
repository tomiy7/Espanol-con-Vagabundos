using System.ComponentModel.DataAnnotations;

namespace AuthService.API.DTOs;

// Odgovor na registraciju: nalog je napravljen, ali se prijava ceka do potvrde mejla.
public class RegisterResponseDto
{
    public string Message { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool EmailConfirmationRequired { get; set; } = true;
}

public class TokenRequestDto
{
    [Required]
    [MaxLength(200)]
    public string Token { get; set; } = string.Empty;
}

public class EmailRequestDto
{
    [Required(ErrorMessage = "Email is required")]
    [MaxLength(254)]
    [EmailAddress(ErrorMessage = "Email is in invalid format")]
    public string Email { get; set; } = string.Empty;
}

// Ista pravila za lozinku kao pri registraciji (RegisterRequestDto).
public class ResetPasswordRequestDto
{
    [Required]
    [MaxLength(200)]
    public string Token { get; set; } = string.Empty;

    [Required]
    [MinLength(8, ErrorMessage = "Password must have at least 8 characters")]
    [MaxUtf8Bytes(72, ErrorMessage = "Password must have at most 72 bytes")]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9\s]).{8,}$",
        ErrorMessage = "Password must contain an uppercase letter, a lowercase letter, a number and a special character"
    )]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
