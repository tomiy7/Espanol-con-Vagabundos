using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuthService.API.Data;
using AuthService.API.Entities;
using AuthService.API.Outbox;
using Messaging;
using Messaging.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.Services;

// Tokeni iz mejla (potvrda mejla, nova lozinka) i dogadjaji za Notifications.
// Metode samo DODAJU promene u kontekst; pozivalac radi SaveChanges, pa token i
// outbox poruka nastaju u istoj transakciji.
public class UserTokenService
{
    public static readonly TimeSpan EmailConfirmationLifetime = TimeSpan.FromHours(24);
    public static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromHours(1);

    // Ponovno slanje mejla iste namene najranije posle ovoliko (zastita od spama).
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    private readonly AppDbContext _db;

    public UserTokenService(AppDbContext db) => _db = db;

    /// <summary>Nov token za potvrdu mejla + dogadjaj. false ako je mejl poslat pre manje od minut.</summary>
    public Task<bool> RequestEmailConfirmationAsync(User user) =>
        IssueAsync(user, UserTokenPurposes.EmailConfirmation, EmailConfirmationLifetime,
            (token, expiresAt) => new EmailConfirmationRequested(user.Id, user.Email, user.FirstName, token, expiresAt));

    /// <summary>Nov token za novu lozinku + dogadjaj. false ako je mejl poslat pre manje od minut.</summary>
    public Task<bool> RequestPasswordResetAsync(User user) =>
        IssueAsync(user, UserTokenPurposes.PasswordReset, PasswordResetLifetime,
            (token, expiresAt) => new PasswordResetRequested(user.Id, user.Email, user.FirstName, token, expiresAt));

    /// <summary>Vazeci (neiskorisceni, neistekli) token date namene, sa korisnikom; inace null.</summary>
    public async Task<UserToken?> FindValidAsync(string rawToken, string purpose)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || rawToken.Length > 200)
            return null;

        var hash = Hash(rawToken.Trim());
        var token = await _db.UserTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == purpose);

        return token is { IsValid: true } ? token : null;
    }

    private async Task<bool> IssueAsync(
        User user, string purpose, TimeSpan lifetime, Func<string, DateTime, IntegrationEvent> createEvent)
    {
        var now = DateTime.UtcNow;
        var active = await _db.UserTokens
            .Where(t => t.UserId == user.Id && t.Purpose == purpose && t.UsedAt == null)
            .ToListAsync();

        if (active.Any(t => t.CreatedAt > now - ResendCooldown))
            return false;

        // Novi link ponistava stare iste namene.
        foreach (var old in active)
            old.UsedAt = now;

        var rawToken = Base64Url(RandomNumberGenerator.GetBytes(32));
        var expiresAt = now + lifetime;

        _db.UserTokens.Add(new UserToken
        {
            UserId = user.Id,
            Purpose = purpose,
            TokenHash = Hash(rawToken),
            CreatedAt = now,
            ExpiresAt = expiresAt
        });

        AddToOutbox(createEvent(rawToken, expiresAt));
        return true;
    }

    private void AddToOutbox(IntegrationEvent integrationEvent) =>
        _db.OutboxMessages.Add(new OutboxMessage
        {
            Id = integrationEvent.EventId,
            Type = EventEnvelope.TypeOf(integrationEvent.GetType()),
            Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), EventEnvelope.JsonOptions),
            OccurredAt = integrationEvent.OccurredAt
        });

    private static string Hash(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
