using AuthService.API.Entities;
using Microsoft.EntityFrameworkCore.Storage;

namespace AuthService.API.Repositories;

public interface IRefreshTokenRepository
{
    /// <summary>
    /// Otvara transakciju i zakljucava red korisnika. Osvezavanje, nova lozinka i odjava svih
    /// uredjaja istog korisnika tako idu jedno po jedno. Bez Commit-a se sve ponistava.
    /// </summary>
    Task<IDbContextTransaction> BeginForUserAsync(Guid userId);
    /// <summary>Vlasnik tokena (bez pracenja u kontekstu); null = token ne postoji.</summary>
    Task<Guid?> GetUserIdByTokenAsync(string token);
    /// <summary>Trazi po sirovom tokenu (u bazi je samo heš).</summary>
    Task<RefreshToken?> GetByTokenAsync(string token);
    /// <summary>Ponistava token ako jos nije ponisten; false = neko ga je vec iskoristio.</summary>
    Task<bool> TryRevokeAsync(Guid id, DateTime now);
    Task AddAsync(RefreshToken refreshToken);
    /// <summary>Brise token ako nije iskoriscen (odjava jednog uredjaja).</summary>
    Task<bool> DeleteActiveAsync(Guid id);
    /// <summary>Brise sve refresh tokene korisnika (odjava sa svih uredjaja).</summary>
    Task DeleteAllForUserAsync(Guid userId);
    Task SaveChangesAsync();
}