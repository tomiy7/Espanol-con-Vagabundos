using AuthService.API.Data;
using AuthService.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.Repositories;

public class UserRepository : IUserRepository
{
    private readonly AppDbContext _dbContext;

    public UserRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }
    
    public async Task<User?> GetUserByEmailAsync(string email)
    {
        var normalized = User.NormalizeEmail(email);
        return await _dbContext.Users.FirstOrDefaultAsync(x => x.Email == normalized);
    }
    

    public async Task<User?> GetUserByIdAsync(Guid id) =>
        await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id);

    public async Task<string?> GetPasswordHashAsync(Guid id) =>
        await _dbContext.Users.Where(u => u.Id == id).Select(u => u.PasswordHash).FirstOrDefaultAsync();
    

    public async Task<User?> GetByUsenameAsync(string username) =>
        await _dbContext.Users.FirstOrDefaultAsync(x => x.Username == username);
    
    // Prijava mejlom ili korisnickim imenom, bez obzira na velika/mala slova
    // (lower(username) ima jedinstveni indeks IX_users_username_lower).
    public async Task<User?> GetByIdentifierAsync(string identifier)
    {
        var email = User.NormalizeEmail(identifier);
        var username = identifier.Trim().ToLower();
        return await _dbContext.Users.FirstOrDefaultAsync(u => u.Email == email || u.Username.ToLower() == username);
    }

    public async Task<List<User>> GetAllUsersAsync() =>
        await _dbContext.Users.ToListAsync();

    public async Task<List<User>> GetProfessorsAsync(CancellationToken cancellationToken) =>
        await _dbContext.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Professor)
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<List<User>> SearchStudentsAsync(string text, int limit, CancellationToken cancellationToken)
    {
        // % i _ su u LIKE-u dzokeri; ovde se traze kao obicni znakovi.
        var pattern = "%" + text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        return await _dbContext.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Student
                        && (EF.Functions.ILike(u.FirstName + " " + u.LastName, pattern, @"\")
                            || EF.Functions.ILike(u.Username, pattern, @"\")
                            || EF.Functions.ILike(u.Email, pattern, @"\")))
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        var normalized = User.NormalizeEmail(email);
        return await _dbContext.Users.AnyAsync(x => x.Email == normalized);
    }

    public async Task<bool> UsernameExistsAsync(string username) =>
        await _dbContext.Users.AnyAsync(x => x.Username.ToLower() == username.ToLower());

    public async Task AddUserAsync(User user) =>
        await _dbContext.Users.AddAsync(user);

    public async Task SaveChangesAsync() =>
        await _dbContext.SaveChangesAsync();
}