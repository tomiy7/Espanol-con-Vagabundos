using System.Security.Claims;
using AuthService.API.DTOs;
using AuthService.API.Entities;
using AuthService.API.Repositories;
using AuthService.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AuthService.API.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly ILogger<AuthController> _logger;
    private readonly IConfiguration _config;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly TokenService _tokenService;
    private readonly UserTokenService _userTokens;

    public AuthController(
        ILogger<AuthController> logger,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        TokenService tokenService,
        UserTokenService userTokens,
        IConfiguration config)
    {
        _logger = logger;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _tokenService = tokenService;
        _userTokens = userTokens;
        _config = config;
    }

    // Nalog se pravi nepotvrdjen i salje se mejl sa linkom za potvrdu. Tokeni (prijava)
    // se dobijaju tek posle potvrde: POST /auth/confirm-email.
    [HttpPost("register")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(
        typeof(RegisterResponseDto),
        StatusCodes.Status201Created
    )]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status409Conflict
    )]
    public async Task<IActionResult> RegisterAsync(
        RegisterRequestDto registerRequestDto)
    {
        // Prioritet provera: prvo korisnicko ime, pa email
        if (await _userRepository.UsernameExistsAsync(
                registerRequestDto.Username))
        {
            _logger.LogWarning(
                "Registration failed: username {Username} alredy exists",
                registerRequestDto.Username
            );

            return Conflict(new ErrorResponseDto
            {
                Error = AuthErrorCodes.UsernameExists,
                Message = "Username already exists"
            });
        }

        if (await _userRepository.EmailExistsAsync(
                registerRequestDto.Email))
        {
            _logger.LogWarning(
                "Registration failed: email {Email} alredy exists",
                registerRequestDto.Email
            );

            return Conflict(new ErrorResponseDto
            {
                Error = AuthErrorCodes.EmailExists,
                Message = "Email already exists"
            });
        }

        var user = new User
        {
            Username = registerRequestDto.Username,
            Email = Entities.User.NormalizeEmail(registerRequestDto.Email),
            Phone = registerRequestDto.Phone,
            FirstName = registerRequestDto.FirstName,
            LastName = registerRequestDto.LastName,
            Gender = registerRequestDto.Gender,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                registerRequestDto.Password
            ),
            Role = Roles.Student
        };

        await _userRepository.AddUserAsync(user);
        await _userTokens.RequestEmailConfirmationAsync(user);
        await _userRepository.SaveChangesAsync();

        _logger.LogInformation(
            "User {Username} with email {Email} successfully registered: Id - {UserId}",
            user.Username,
            user.Email,
            user.Id
        );

        return StatusCode(
            StatusCodes.Status201Created,
            new RegisterResponseDto
            {
                Message = "Account created. Check your email to confirm the address.",
                Email = user.Email
            }
        );
    }

    [HttpGet("check-username")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CheckUsernameAsync(
        [FromQuery] string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return BadRequest();
        }

        var exists = await _userRepository.UsernameExistsAsync(
            username.Trim()
        );

        return Ok(new { available = !exists });
    }

    [HttpGet("check-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CheckEmailAsync(
        [FromQuery] string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest();
        }

        var exists = await _userRepository.EmailExistsAsync(
            email.Trim()
        );

        return Ok(new { available = !exists });
    }

    [HttpPost("login")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(
        typeof(AuthResponseDto),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status401Unauthorized
    )]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status403Forbidden
    )]
    public async Task<IActionResult> LoginAsync(
        LoginRequestDto loginRequestDto)
    {
        var user = await _userRepository.GetByIdentifierAsync(
            loginRequestDto.Identifier
        );

        if (user == null ||
            !BCrypt.Net.BCrypt.Verify(
                loginRequestDto.Password,
                user.PasswordHash))
        {
            _logger.LogWarning(
                "Failed login attempt for identifier: {Identifier}",
                loginRequestDto.Identifier
            );

            return Unauthorized(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidCredentials,
                Message = "Wrong username or password"
            });
        }

        if (!user.EmailConfirmed)
        {
            _logger.LogInformation(
                "Login blocked for {Username}: email not confirmed",
                user.Username
            );

            return StatusCode(StatusCodes.Status403Forbidden, new ErrorResponseDto
            {
                Error = AuthErrorCodes.EmailNotConfirmed,
                Message = "Email address is not confirmed"
            });
        }

        // Lozinka je mozda promenjena (reset) dok je stara proveravana. Uz zakljucan red korisnika
        // proverava se jos jednom, da prijava starom lozinkom ne napravi sesiju posle reseta.
        await using var transaction = await _refreshTokenRepository.BeginForUserAsync(user.Id);

        if (await _userRepository.GetPasswordHashAsync(user.Id) != user.PasswordHash)
        {
            _logger.LogWarning(
                "Login rejected for user {UserId}: password changed during login",
                user.Id
            );

            return Unauthorized(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidCredentials,
                Message = "Wrong username or password"
            });
        }

        var tokens = await IssueTokens(user);

        await transaction.CommitAsync();

        _logger.LogInformation(
            "User {Username} successfully logged in",
            user.Username
        );

        return Ok(tokens);
    }

    // Link iz mejla posle registracije. Uspeh = korisnik je odmah prijavljen (isti odgovor kao login).
    [HttpPost("confirm-email")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponseDto), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmailAsync(TokenRequestDto request)
    {
        var token = await _userTokens.FindValidAsync(request.Token, UserTokenPurposes.EmailConfirmation);

        if (token == null)
        {
            return BadRequest(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidToken,
                Message = "The link is invalid or has expired"
            });
        }

        var user = token.User;
        var now = DateTime.UtcNow;

        token.UsedAt = now;
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            user.EmailConfirmedAt = now;
            user.UpdatedAt = now;
        }

        await _userRepository.SaveChangesAsync();

        _logger.LogInformation("Email confirmed for user {UserId}", user.Id);

        return Ok(await IssueTokens(user));
    }

    // Ponovno slanje mejla za potvrdu. Uvek 200 (ne otkriva da li nalog postoji).
    [HttpPost("resend-confirmation")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResendConfirmationAsync(EmailRequestDto request)
    {
        var user = await _userRepository.GetUserByEmailAsync(request.Email.Trim());

        if (user is { EmailConfirmed: false } && await _userTokens.RequestEmailConfirmationAsync(user))
        {
            await _userRepository.SaveChangesAsync();
            _logger.LogInformation("Email confirmation resent for user {UserId}", user.Id);
        }

        return Ok(new { message = "If the account exists and is not confirmed, an email has been sent." });
    }

    // Zaboravljena lozinka. Uvek 200 (ne otkriva da li nalog postoji).
    [HttpPost("forgot-password")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPasswordAsync(EmailRequestDto request)
    {
        var user = await _userRepository.GetUserByEmailAsync(request.Email.Trim());

        if (user != null && await _userTokens.RequestPasswordResetAsync(user))
        {
            await _userRepository.SaveChangesAsync();
            _logger.LogInformation("Password reset requested for user {UserId}", user.Id);
        }

        return Ok(new { message = "If the account exists, an email has been sent." });
    }

    // Nova lozinka preko linka iz mejla. Odjavljuje sve uredjaje (brise refresh tokene)
    // i potvrdjuje mejl (korisnik je pokazao da ima pristup sanducetu).
    [HttpPost("reset-password")]
    [EnableRateLimiting(PublicAccountRateLimit.Policy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponseDto), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPasswordAsync(ResetPasswordRequestDto request)
    {
        var token = await _userTokens.FindValidAsync(request.Token, UserTokenPurposes.PasswordReset);

        if (token == null)
        {
            return BadRequest(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidToken,
                Message = "The link is invalid or has expired"
            });
        }

        var user = token.User;
        var now = DateTime.UtcNow;

        token.UsedAt = now;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        user.UpdatedAt = now;
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            user.EmailConfirmedAt = now;
        }

        await using var transaction = await _refreshTokenRepository.BeginForUserAsync(user.Id);
        await _refreshTokenRepository.DeleteAllForUserAsync(user.Id);
        await _userRepository.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Password reset for user {UserId}", user.Id);

        return Ok(new { message = "Password has been changed." });
    }

    [HttpPost("refresh")]
    [ProducesResponseType(
        typeof(AuthResponseDto),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status401Unauthorized
    )]
    public async Task<IActionResult> RefreshAsync(
        RefreshRequestDto refreshRequestDto)
    {
        var userId =
            await _refreshTokenRepository.GetUserIdByTokenAsync(
                refreshRequestDto.RefreshToken
            );

        if (userId == null)
        {
            _logger.LogWarning(
                "Unknown refresh token attempted"
            );

            return InvalidRefreshToken();
        }

        // Stari token se ponistava i novi upisuje u istoj transakciji: ako upis ne uspe, stari
        // i dalje vazi. Token se cita tek posle zakljucavanja, da se vidi upravo zavrsen reset.
        await using var transaction = await _refreshTokenRepository.BeginForUserAsync(userId.Value);

        var storedToken =
            await _refreshTokenRepository.GetByTokenAsync(
                refreshRequestDto.RefreshToken
            );

        var now = DateTime.UtcNow;

        // Ponovo poslat vec iskoriscen token: verovatno je ukraden (ili je lopov vec osvezio
        // sesiju). Brisu se sve sesije korisnika. Izuzetak je par sekundi posle
        // osvezavanja - to su dva taba koja su osvezila u isto vreme, ne kradja.
        if (storedToken is { RevokedAt: { } revokedAt } && storedToken.ExpiresAt > now
            && now - revokedAt > RefreshReuseGrace)
        {
            await _refreshTokenRepository.DeleteAllForUserAsync(storedToken.UserId);
            await transaction.CommitAsync();
            _logger.LogWarning(
                "Revoked refresh token reused for user {UserId}; all sessions revoked",
                storedToken.UserId
            );
            return InvalidRefreshToken();
        }

        if (storedToken == null || !storedToken.IsActive
            || !await _refreshTokenRepository.TryRevokeAsync(storedToken.Id, now))
        {
            _logger.LogWarning(
                "Invalid or expired refresh token attempted"
            );

            return InvalidRefreshToken();
        }

        var tokens = await IssueTokens(
            storedToken.User
        );

        await transaction.CommitAsync();

        _logger.LogInformation(
            "Token refreshed for user {UserId}",
            storedToken.UserId
        );

        return Ok(tokens);
    }

    private static readonly TimeSpan RefreshReuseGrace = TimeSpan.FromSeconds(10);

    private UnauthorizedObjectResult InvalidRefreshToken() =>
        Unauthorized(new ErrorResponseDto
        {
            Error = AuthErrorCodes.InvalidRefreshToken,
            Message = "Refresh token is invalid or expired"
        });

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LogoutAsync(
        RefreshRequestDto refreshRequestDto)
    {
        var storedToken =
            await _refreshTokenRepository.GetByTokenAsync(
                refreshRequestDto.RefreshToken
            );

        // Samo svoj token: tudji (ako ga neko zna) se ne dira, odgovor je isti kao za nepoznat.
        var isOwn = storedToken != null
            && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId)
            && storedToken.UserId == currentUserId;

        if (isOwn && await _refreshTokenRepository.DeleteActiveAsync(storedToken!.Id))
        {
            _logger.LogInformation(
                "User logged out: {UserId}",
                storedToken.UserId
            );
        }
        else
        {
            _logger.LogWarning(
                "Logout attempted with an unknown, foreign or already-revoked refresh token"
            );
        }

        return Ok(new
        {
            message = "Successfuly logged out"
        });
    }

    // Profesori za izbor pri individualnom upisu (samo ime).
    [HttpGet("professors")]
    [Authorize]
    [ProducesResponseType(typeof(List<ProfessorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProfessorsAsync(CancellationToken cancellationToken)
    {
        var professors = await _userRepository.GetProfessorsAsync(cancellationToken);
        return Ok(professors.Select(u => new ProfessorDto(u.Id, FullName(u))));
    }

    private const int SearchMinLength = 3;
    private const int SearchMaxLength = 100;
    private const int SearchLimit = 20;

    // Osoblje trazi ucenika kog dodaje u grupu.
    [HttpGet("users/search")]
    [Authorize(Roles = $"{Roles.Professor},{Roles.Admin}")]
    [ProducesResponseType(typeof(List<UserSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponseDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SearchStudentsAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var text = q?.Trim() ?? string.Empty;
        if (text.Length is < SearchMinLength or > SearchMaxLength)
        {
            return BadRequest(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidSearch,
                Message = $"Search text must have {SearchMinLength} to {SearchMaxLength} characters"
            });
        }

        var students = await _userRepository.SearchStudentsAsync(text, SearchLimit, cancellationToken);
        return Ok(students.Select(u => new UserSearchResultDto(u.Id, FullName(u), u.Username, u.Email)));
    }

    private static string FullName(User user) => $"{user.FirstName} {user.LastName}".Trim();

    [HttpGet("admin/users")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(
        typeof(List<UserDetailResponseDto>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAllUsers()
    {
        var users =
            await _userRepository.GetAllUsersAsync();

        var response = users.Select(user =>
            new UserDetailResponseDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Phone = user.Phone,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Role = user.Role,
                EmailConfirmed = user.EmailConfirmed,
                CreatedAt = user.CreatedAt
            }
        ).ToList();

        return Ok(response);
    }

    // Samo admin (i drugi servisi preko servisnog kljuca). Profesor kontakt ucenika
    // dobija kroz Groups GET /groups/{id}, samo za clanove grupe.
    [HttpGet("admin/users/{userId}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(
        typeof(UserDetailResponseDto),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status404NotFound
    )]
    public async Task<IActionResult> GetUserById(
        Guid userId)
    {
        var user =
            await _userRepository.GetUserByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new ErrorResponseDto
            {
                Error = AuthErrorCodes.UserNotFound,
                Message = "User not found"
            });
        }

        return Ok(new UserDetailResponseDto
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Phone = user.Phone,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role,
            EmailConfirmed = user.EmailConfirmed,
            CreatedAt = user.CreatedAt
        });
    }

    // Admin menja ulogu korisniku. Nova uloga ulazi u token pri sledecoj prijavi ili
    // osvezavanju tokena. Admin ne moze sebi da promeni ulogu (da ne ostane bez admina).
    [HttpPatch("admin/users/{userId}/role")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(
        typeof(UserDetailResponseDto),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status400BadRequest
    )]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status404NotFound
    )]
    public async Task<IActionResult> ChangeUserRole(
        Guid userId,
        ChangeRoleRequestDto request)
    {
        var role = request.Role.Trim().ToLowerInvariant();

        if (role is not (Roles.Student or Roles.Professor or Roles.Admin))
        {
            return BadRequest(new ErrorResponseDto
            {
                Error = AuthErrorCodes.InvalidRole,
                Message = "Role must be student, professor or admin"
            });
        }

        var currentUserId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

        if (Guid.TryParse(currentUserId, out var adminId)
            && adminId == userId)
        {
            return BadRequest(new ErrorResponseDto
            {
                Error = AuthErrorCodes.CannotChangeOwnRole,
                Message = "You cannot change your own role"
            });
        }

        var user =
            await _userRepository.GetUserByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new ErrorResponseDto
            {
                Error = AuthErrorCodes.UserNotFound,
                Message = "User not found"
            });
        }

        if (user.Role != role)
        {
            var previousRole = user.Role;

            user.Role = role;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.SaveChangesAsync();

            _logger.LogInformation(
                "Admin {AdminId} changed role of user {UserId} from {OldRole} to {NewRole}",
                currentUserId,
                user.Id,
                previousRole,
                role
            );
        }

        return Ok(new UserDetailResponseDto
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Phone = user.Phone,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role,
            EmailConfirmed = user.EmailConfirmed,
            CreatedAt = user.CreatedAt
        });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(
        typeof(UserDetailResponseDto),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        typeof(ErrorResponseDto),
        StatusCodes.Status404NotFound
    )]
    public async Task<IActionResult> Me()
    {
        var userIdClaim =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

        if (!Guid.TryParse(
                userIdClaim,
                out var userId))
        {
            return Unauthorized();
        }

        var user =
            await _userRepository.GetUserByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new ErrorResponseDto
            {
                Error = AuthErrorCodes.UserNotFound,
                Message = "User not found"
            });
        }

        return Ok(new UserDetailResponseDto
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Phone = user.Phone,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role,
            EmailConfirmed = user.EmailConfirmed,
            CreatedAt = user.CreatedAt
        });
    }

    private async Task<AuthResponseDto> IssueTokens(
        User user)
    {
        var accessToken =
            _tokenService.GenerateAccessToken(user);

        var refreshTokenValue =
            _tokenService.GenerateRefreshToken();

        var refreshTokenDays =
            _config.GetValue<int>(
                "Jwt:RefreshTokenDays",
                60
            );

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            Token = RefreshToken.HashOf(refreshTokenValue),
            ExpiresAt =
                DateTime.UtcNow.AddDays(refreshTokenDays)
        };

        await _refreshTokenRepository.AddAsync(
            refreshToken
        );

        await _refreshTokenRepository.SaveChangesAsync();

        return new AuthResponseDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshTokenValue
        };
    }
}