using System.ComponentModel.DataAnnotations;

namespace AuthService.API.DTOs;

public class RegisterRequestDto
{
    [Required, MinLength(3), MaxLength(30)]
    [RegularExpression("^[a-zA-Z0-9_]+$")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required")]
    [MaxLength(254, ErrorMessage = "Email must have at most 254 characters")]
    [EmailAddress(ErrorMessage = "Email is in invalid format")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone is required")]
    [RegularExpression(
        @"^(\+381|0)6[0-9]{7,8}$",
        ErrorMessage = "Phone number must be in format 06XXXXXXXX or +3816XXXXXXXX"
    )]
    public string Phone { get; set; } = string.Empty;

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

    [Required]
    [MaxLength(50, ErrorMessage = "First name must have at most 50 characters")]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(50, ErrorMessage = "Last name must have at most 50 characters")]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [RegularExpression(
        "^(Male|Female)$",
        ErrorMessage = "Gender must be Male or Female"
    )]
    public string Gender { get; set; } = string.Empty;
}