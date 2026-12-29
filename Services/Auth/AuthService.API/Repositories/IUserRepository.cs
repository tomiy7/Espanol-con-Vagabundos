using AuthService.API.Entities;

namespace AuthService.API.Repositories;

public interface IUserRepository
{
    Task<User?> GetUserByEmailAsync(string email);
    Task<User?> GetUserByIdAsync(Guid id);
    /// <summary>Heš lozinke pravo iz baze (ne iz vec ucitanog korisnika).</summary>
    Task<string?> GetPasswordHashAsync(Guid id);
    Task<User?> GetByUsenameAsync(string username);
    Task<User?> GetByIdentifierAsync(string identifier);
    Task<List<User>>  GetAllUsersAsync();
    Task<List<User>> GetProfessorsAsync(CancellationToken cancellationToken);
    /// <summary>Ucenici cije ime i prezime, korisnicko ime ili mejl sadrze tekst.</summary>
    Task<List<User>> SearchStudentsAsync(string text, int limit, CancellationToken cancellationToken);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> UsernameExistsAsync(string username);
    Task AddUserAsync(User user);
    Task SaveChangesAsync();
}