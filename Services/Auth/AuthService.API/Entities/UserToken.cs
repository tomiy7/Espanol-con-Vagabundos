using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.API.Entities;

// Jednokratni token iz mejla (potvrda mejla, nova lozinka). Cuva se samo SHA-256 hash,
// pa procurela baza ne daje upotrebljive linkove.
[Table("user_tokens")]
public class UserToken
{
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("user_id")]
    public Guid UserId { get; set; }

    // UserTokenPurposes.*
    [Column("purpose")]
    public string Purpose { get; set; } = string.Empty;

    [Column("token_hash")]
    public string TokenHash { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("expires_at")]
    public DateTime ExpiresAt { get; set; }

    // Iskoriscen ili ponisten (novi token iste namene ponistava stare).
    [Column("used_at")]
    public DateTime? UsedAt { get; set; }

    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;

    public bool IsValid => UsedAt == null && ExpiresAt > DateTime.UtcNow;
}

public static class UserTokenPurposes
{
    public const string EmailConfirmation = "email_confirmation";
    public const string PasswordReset = "password_reset";
}
