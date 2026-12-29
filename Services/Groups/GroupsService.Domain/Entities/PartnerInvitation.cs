using System.Net.Mail;
using System.Security.Cryptography;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Events;
using GroupsService.Domain.Exceptions;

namespace GroupsService.Domain.Entities;

// Poziv za upis "u paru" - ucenik poziva partnera na mejl adresu. Pozvani ne mora da ima
// nalog; na poziv odgovara samo onaj ko je prijavljen tim mejlom (sam link nije dovoljan).
public class PartnerInvitation : AggregateRoot
{
    public Guid InviterEnrollmentId { get; private set; }
    public Guid InviterUserId { get; private set; }
    public Guid CourseId { get; private set; }

    // Mejl na koji je poziv poslat (malim slovima). Prazan samo kod starih poziva, koji su
    // isli po korisniku i na koje vise ne moze da se odgovori.
    public string? InviteeEmail { get; private set; }

    // Ko je odgovorio na poziv; prazno dok pozvani ne odgovori (mozda jos nema nalog).
    public Guid? InviteeUserId { get; private set; }

    public InvitationStatus Status { get; private set; }

    // Koliko je ovo puta ista osoba pozvana istog partnera za isti kurs (max 2 - vidi config)
    public int AttemptNumber { get; private set; }

    public string Token { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RespondedAt { get; private set; }

    private PartnerInvitation() { }

    public static PartnerInvitation Create(
        Guid inviterEnrollmentId, Guid inviterUserId, Guid courseId, string inviteeEmail, int attemptNumber, int expiryDays)
    {
        if (inviterEnrollmentId == Guid.Empty)
            throw new GroupsDomainException("Inviter enrollment ID cannot be empty.");

        if (inviterUserId == Guid.Empty)
            throw new GroupsDomainException("Inviter user ID cannot be empty.");

        if (courseId == Guid.Empty)
            throw new GroupsDomainException("Course ID cannot be empty.");

        var email = NormalizeEmail(inviteeEmail);

        if (attemptNumber < 1)
            throw new GroupsDomainException("Attempt number must be at least 1.");

        if (expiryDays <= 0)
            throw new GroupsDomainException("Expiry days must be positive.");

        var invitation = new PartnerInvitation
        {
            Id = Guid.NewGuid(),
            InviterEnrollmentId = inviterEnrollmentId,
            InviterUserId = inviterUserId,
            CourseId = courseId,
            InviteeEmail = email,
            AttemptNumber = attemptNumber,
            Status = InvitationStatus.Pending,
            Token = GenerateToken(),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(expiryDays)
        };

        invitation.AddDomainEvent(new PartnerInvited(invitation.Id, inviterEnrollmentId, email));
        return invitation;
    }

    public const int MaxEmailLength = 254;

    // Isti oblik kao u Auth-u (bez razmaka, mala slova), da bi se poklopio sa mejlom iz tokena.
    // Prihvata se samo cista adresa: bez imena, liste adresa i znakova za novi red.
    public static string NormalizeEmail(string? email)
    {
        var normalized = email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length is 0 or > MaxEmailLength
            || normalized.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
            || !MailAddress.TryCreate(normalized, out var address) || address.Address != normalized)
            throw new GroupsDomainException("Partner email address is not valid.");

        return normalized;
    }

    // Poziv je za korisnika sa ovim mejlom (iz JWT-a). Bez mejla se nikad ne poklapa.
    public bool IsFor(string? email) =>
        InviteeEmail is not null && email is not null && email.Trim().ToLowerInvariant() == InviteeEmail;

    private static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .Replace("=", "");
    }

    public bool IsExpired => DateTime.UtcNow > ExpiresAt;

    public void Accept(Guid groupId, Guid userId)
    {
        EnsurePendingAndNotExpired();

        InviteeUserId = userId;
        Status = InvitationStatus.Accepted;
        RespondedAt = DateTime.UtcNow;
        AddDomainEvent(new InvitationAccepted(Id, groupId));
    }

    public void Decline(Guid userId)
    {
        EnsurePendingAndNotExpired();

        InviteeUserId = userId;
        Status = InvitationStatus.Declined;
        RespondedAt = DateTime.UtcNow;
        AddDomainEvent(new InvitationDeclined(Id));
    } 
    
    // Lenjo oznacavanje isteka - poziva se kad handler primeti da je IsExpired=true
    // pre nego sto dozvoli Accept/Decline, umesto pozadinskog posla koji bi to radio.
    public void MarkExpired()
    {
        if (Status != InvitationStatus.Pending)
            throw new GroupsDomainException($"Cannot expire invitation in status {Status}.");

        Status = InvitationStatus.Expired;
    }
    
    private void EnsurePendingAndNotExpired()
    {
        if (IsExpired && Status == InvitationStatus.Pending)
        {
            MarkExpired();
            throw new GroupsDomainException("This invitation has expired.");
        }

        if (Status != InvitationStatus.Pending)
            throw new GroupsDomainException($"Invitation is not pending (status: {Status}).");
    }
}