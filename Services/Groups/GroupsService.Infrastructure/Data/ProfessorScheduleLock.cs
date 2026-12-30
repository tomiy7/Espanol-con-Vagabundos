using GroupsService.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GroupsService.Infrastructure.Data;

// Drugi zahtev za istog profesora ceka dok prvi ne zavrsi transakciju, pa tek onda radi
// proveru konflikta i vidi vec upisan termin (vidi AdvisoryLock).
public class ProfessorScheduleLock : IProfessorScheduleLock
{
    private readonly GroupDbContext _db;

    public ProfessorScheduleLock(GroupDbContext db)
    {
        _db = db;
    }

    public Task<IScheduleLockScope> AcquireAsync(
        IEnumerable<Guid> professorIds, CancellationToken cancellationToken = default) =>
        AdvisoryLock.AcquireAsync(_db, professorIds.Select(id => $"professor-schedule:{id}"), cancellationToken);
}

// Postgres advisory lock (pg_advisory_xact_lock) unutar transakcije DbContext-a. Otpusta se
// sam na commit/rollback, pa ne moze da "ostane visiti" ako proces padne.
internal static class AdvisoryLock
{
    public static async Task<IScheduleLockScope> AcquireAsync(
        GroupDbContext db, IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Uvek isti redosled zakljucavanja, da dva zahteva sa istim kljucevima ne
            // zakljucaju jedan drugog (deadlock).
            foreach (var key in keys.Distinct().Order(StringComparer.Ordinal))
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
            }

            return new Scope(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Scope : IScheduleLockScope
    {
        private readonly IDbContextTransaction _transaction;

        public Scope(IDbContextTransaction transaction)
        {
            _transaction = transaction;
        }

        public Task CommitAsync(CancellationToken cancellationToken = default) =>
            _transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
