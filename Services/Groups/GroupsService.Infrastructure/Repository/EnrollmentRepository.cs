using GroupsService.Application.Interfaces;
using GroupsService.Domain.Entities;
using GroupsService.Domain.Enums;
using GroupsService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GroupsService.Infrastructure.Repository;

public class EnrollmentRepository : RepositoryBase<Enrollment>, IEnrollmentRepository
{
    private readonly GroupDbContext _db;

    public EnrollmentRepository(GroupDbContext dbContext) : base(dbContext)
    {
        _db = dbContext;
    }
    
    public async Task<List<Enrollment>> GetByUserIdAsync(Guid userId) =>
        await _db.Enrollments
            .Where(e => e.UserId == userId)
            .ToListAsync();

    public async Task<List<Enrollment>> GetByGroupIdAsync(Guid groupId) =>
        await _db.Enrollments
            .Where(e => e.GroupId == groupId)
            .ToListAsync();

    public async Task<Enrollment?> GetNonCancelledAsync(Guid userId, Guid courseId) =>
        await _db.Enrollments.FirstOrDefaultAsync(e =>
            e.UserId == userId && e.CourseId == courseId &&
            e.Status != EnrollmentStatus.Cancelled);

    public async Task<Dictionary<Guid, Guid>> GetRequestedProfessorsAsync(
        IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken) =>
        await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId != null && groupIds.Contains(e.GroupId.Value) && e.ProfessorId != null)
            .ToDictionaryAsync(e => e.GroupId!.Value, e => e.ProfessorId!.Value, cancellationToken);

    public async Task<List<(Enrollment Enrollment, GroupStatus? GroupStatus)>> GetFrozenAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from enrollment in _db.Enrollments.AsNoTracking()
            where enrollment.Status == EnrollmentStatus.Frozen
            join g in _db.Groups on enrollment.GroupId equals (Guid?)g.Id into groups
            from g in groups.DefaultIfEmpty()
            orderby enrollment.FrozenAt
            select new { enrollment, Status = g == null ? (GroupStatus?)null : g.Status }).ToListAsync(cancellationToken);
        return rows.Select(r => (r.enrollment, r.Status)).ToList();
    }
}