using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AuthService.API.Entities;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.API.Services;

public class TokenService : ITokenService
{
    // Kratak access token: ukraden token vazi kratko, a promena uloge ili reset lozinke
    // stizu do korisnika najkasnije pri sledecem osvezavanju (refresh cita korisnika iz baze).
    private const int DefaultAccessTokenMinutes = 15;

    private readonly IConfiguration _config;
    private readonly TimeSpan _accessTokenLifetime;

    public TokenService(IConfiguration config)
    {
        _config = config;

        var minutes = config.GetValue("Jwt:AccessTokenMinutes", DefaultAccessTokenMinutes);
        if (minutes <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be a positive number.");
        _accessTokenLifetime = TimeSpan.FromMinutes(minutes);
    }

    public string GenerateAccessToken(User user)
    {
        var secret = _config["Jwt:Secret"]!;

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(secret)
        );

        var claims = new[]
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                user.Id.ToString()
            ),

            new Claim(
                ClaimTypes.Email,
                user.Email
            ),

            new Claim(
                CustomClaimTypes.Username,
                user.Username
            ),

            new Claim(
                CustomClaimTypes.FirstName,
                user.FirstName
            ),

            new Claim(
                CustomClaimTypes.LastName,
                user.LastName
            ),

            new Claim(
                CustomClaimTypes.Gender,
                user.Gender
            ),

            new Claim(
                ClaimTypes.Role,
                user.Role
            )
        };

        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.Add(_accessTokenLifetime),
            signingCredentials: new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256
            )
        );

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];

        using var rng = RandomNumberGenerator.Create();

        rng.GetBytes(randomBytes);

        return Convert.ToBase64String(randomBytes);
    }
}