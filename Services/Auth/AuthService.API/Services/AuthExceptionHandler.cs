using AuthService.API.DTOs;
using AuthService.API.Entities;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AuthService.API.Services;

// Neocekivane greske u Auth-u: odgovor je u istom obliku kao ostale greske Auth-a
// ({ error, message }), bez internih detalja. Dupli mejl/korisnicko ime koje provera
// u kontroleru nije uhvatila (dve registracije u isto vreme) je 409, ne 500.
public sealed class AuthExceptionHandler : IExceptionHandler
{
    private readonly ILogger<AuthExceptionHandler> _logger;

    public AuthExceptionHandler(ILogger<AuthExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, error) = exception switch
        {
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique } =>
                (StatusCodes.Status409Conflict, ConflictFor(unique.ConstraintName)),
            _ => (StatusCodes.Status500InternalServerError,
                new ErrorResponseDto { Error = "INTERNAL_ERROR", Message = "An unexpected error occurred." })
        };

        if (status == StatusCodes.Status500InternalServerError)
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            _logger.LogInformation("Unique violation on {Path}: {Code}", context.Request.Path, error.Error);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(error, cancellationToken);
        return true;
    }

    private static ErrorResponseDto ConflictFor(string? constraint) => constraint switch
    {
        "IX_users_email" => new ErrorResponseDto { Error = AuthErrorCodes.EmailExists, Message = "Email already exists" },
        "IX_users_username" or "IX_users_username_lower" =>
            new ErrorResponseDto { Error = AuthErrorCodes.UsernameExists, Message = "Username already exists" },
        _ => new ErrorResponseDto { Error = "CONFLICT", Message = "The request conflicts with existing data." }
    };
}
