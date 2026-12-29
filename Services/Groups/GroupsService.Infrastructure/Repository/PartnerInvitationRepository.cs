using GroupsService.Application.Interfaces;
using GroupsService.Domain.Entities;
using GroupsService.Domain.Enums;
using GroupsService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GroupsService.Infrastructure.Repository;

public class PartnerInvitationRepository : RepositoryBase<PartnerInvitation>, IPartnerInvitationRepository
{
    private readonly GroupDbContext _db;
    
    public PartnerInvitationRepository(GroupDbContext dbContext) : base(dbContext)
    {
        _db = dbContext;
    }

    public async Task<PartnerInvitation?> GetByTokenAsync(string token) =>
        await _db.PartnerInvitations.FirstOrDefaultAsync(i => i.Token == token);

    public async Task<List<PartnerInvitation>> GetByInviterAndInviteeAsync(
        Guid inviterEnrollmentId, string inviteeEmail, CancellationToken cancellationToken) =>
        await _db.PartnerInvitations.AsNoTracking()
            .Where(i => i.InviterEnrollmentId == inviterEnrollmentId && i.InviteeEmail == inviteeEmail)
            .ToListAsync(cancellationToken);

    public Task<int> CountByInviterSinceAsync(Guid inviterUserId, DateTime since, CancellationToken cancellationToken) =>
        _db.PartnerInvitations.CountAsync(i => i.InviterUserId == inviterUserId && i.CreatedAt > since, cancellationToken);

    public async Task<List<PartnerInvitation>> GetOpenForEmailAsync(
        string email, int limit, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return await _db.PartnerInvitations.AsNoTracking()
            .Where(i => i.InviteeEmail == email && i.Status == InvitationStatus.Pending && i.ExpiresAt > now
                        && _db.Enrollments.Any(e => e.Id == i.InviterEnrollmentId
                            && e.Status == EnrollmentStatus.Searching && e.GroupId == null))
            .OrderByDescending(i => i.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<IScheduleLockScope> LockInviterAsync(Guid inviterUserId, CancellationToken cancellationToken) =>
        AdvisoryLock.AcquireAsync(_db, [$"partner-invitations:{inviterUserId}"], cancellationToken);
}