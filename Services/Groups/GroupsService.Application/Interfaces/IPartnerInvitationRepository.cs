using GroupsService.Domain.Entities;
using GroupsService.Domain.Interfaces;

namespace GroupsService.Application.Interfaces;

public interface IPartnerInvitationRepository : IAsyncRepository<PartnerInvitation>
{
    Task<PartnerInvitation?> GetByTokenAsync(string token);

    // Za racunanje AttemptNumber (max 2 pokusaja za isti mejl na istom kursu)
    Task<List<PartnerInvitation>> GetByInviterAndInviteeAsync(
        Guid inviterEnrollmentId, string inviteeEmail, CancellationToken cancellationToken);

    // Svi pozivi korisnika posle datog trenutka, na svim kursevima i za otkazane upise.
    Task<int> CountByInviterSinceAsync(Guid inviterUserId, DateTime since, CancellationToken cancellationToken);

    // Pozivi na koje mejl jos moze da odgovori: cekaju, nisu istekli i pozivalac i dalje trazi partnera.
    Task<List<PartnerInvitation>> GetOpenForEmailAsync(string email, int limit, CancellationToken cancellationToken);

    // Pozivi jednog korisnika se salju jedan po jedan (do Commit-a): provera ogranicenja i
    // upis su dva koraka, pa bi paralelni zahtevi inace presli ogranicenje.
    Task<IScheduleLockScope> LockInviterAsync(Guid inviterUserId, CancellationToken cancellationToken);
}