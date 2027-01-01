using AuthService.API.Data;
using AuthService.API.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AuthService.API.Repositories;

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AppDbContext _dbContext;
    
    public RefreshTokenRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }
    
    public async Task<IDbContextTransaction> BeginForUserAsync(Guid userId)
    {
        var transaction = await _dbContext.Database.BeginTransactionAsync();
        await _dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM users WHERE id = {userId} FOR UPDATE");
        return transaction;
    }

    public async Task<Guid?> GetUserIdByTokenAsync(string token)
    {
        var hash = RefreshToken.HashOf(token);
        return await _dbContext.RefreshTokens
            .Where(x => x.Token == hash)
            .Select(x => (Guid?)x.UserId)
            .FirstOrDefaultAsync();
    }

    public async Task<RefreshToken?> GetByTokenAsync(string token)
    {
        var hash = RefreshToken.HashOf(token);
        return await _dbContext.RefreshTokens
            .Include(u => u.User)
            .FirstOrDefaultAsync(x => x.Token == hash);
    }

    // Jedan uslovni UPDATE: od dva istovremena osvezavanja istim tokenom uspeva samo jedno.
    public async Task<bool> TryRevokeAsync(Guid id, DateTime now) =>
        await _dbContext.RefreshTokens
            .Where(x => x.Id == id && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)) == 1;

    public async Task AddAsync(RefreshToken refreshToken) =>
        await _dbContext.RefreshTokens.AddAsync(refreshToken);

    // Odjava, nova lozinka i otkrivena kradja BRISU tokene. Red sa revoked_at zato znaci samo
    // "iskoriscen pri osvezavanju", pa ponovo poslat token odjavljenog uredjaja nije kradja.
    public async Task<bool> DeleteActiveAsync(Guid id) =>
        await _dbContext.RefreshTokens
            .Where(x => x.Id == id && x.RevokedAt == null)
            .ExecuteDeleteAsync() == 1;

    public async Task DeleteAllForUserAsync(Guid userId) =>
        await _dbContext.RefreshTokens
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync();

    public async Task SaveChangesAsync() =>
        await _dbContext.SaveChangesAsync();
}