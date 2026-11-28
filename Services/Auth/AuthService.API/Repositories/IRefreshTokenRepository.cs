using AuthService.API.Entities;

namespace AuthService.API.Repositories;

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenAsync(string token);
    Task AddAsync(RefreshToken refreshToken);
    /// <summary>Ponistava sve aktivne refresh tokene korisnika (odjava sa svih uredjaja).</summary>
    Task RevokeAllForUserAsync(Guid userId);
    Task SaveChangesAsync();
}