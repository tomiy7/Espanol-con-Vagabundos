using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;

namespace PaymentsService.Infrastructure.Users;

public sealed class AuthServiceOptions
{
    public const string SectionName = "AuthService";

    public string BaseUrl { get; set; } = string.Empty;

    // Servisni kljuc za Auth GET /auth/admin/users/{id} (AUTH_SERVICE_ADMIN_TOKEN u .env).
    public string ServiceAdminToken { get; set; } = string.Empty;
}

// Kontakti iz Auth-a, jedan zahtev po korisniku. Ceo spisak ima jedno zajednicko vreme, pa
// ugasen Auth samo ostavlja prazna polja umesto da spisak dugova stoji.
public sealed class AuthUserDirectory(
    HttpClient http, IOptions<AuthServiceOptions> options, ILogger<AuthUserDirectory> logger) : IUserDirectory
{
    private const int Parallelism = 8;
    private static readonly TimeSpan TotalTime = TimeSpan.FromSeconds(5);

    // Oblik odgovora iz AuthService.API.DTOs.UserDetailResponseDto (samo polja koja trebaju).
    private sealed record AuthUserDto(Guid Id, string? Email, string? Phone, string? FirstName, string? LastName);

    public async Task<IReadOnlyDictionary<Guid, UserContact>> GetAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var found = new ConcurrentDictionary<Guid, UserContact>();
        if (userIds.Count == 0 || string.IsNullOrWhiteSpace(options.Value.BaseUrl))
            return found;

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TotalTime);
        try
        {
            await Parallel.ForEachAsync(userIds,
                new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = limit.Token },
                async (id, ct) =>
                {
                    if (await GetOneAsync(id, ct) is { } contact)
                        found[id] = contact;
                });
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "Auth did not return all contacts ({Found} of {Total}).", found.Count, userIds.Count);
        }
        return found;
    }

    private async Task<UserContact?> GetOneAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{options.Value.BaseUrl.TrimEnd('/')}/auth/admin/users/{userId}");
        if (!string.IsNullOrWhiteSpace(options.Value.ServiceAdminToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ServiceAdminToken);

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();

        var user = await response.Content.ReadFromJsonAsync<AuthUserDto>(cancellationToken);
        return user is null || user.Id != userId || string.IsNullOrWhiteSpace(user.Email)
            ? null
            : new UserContact($"{user.FirstName} {user.LastName}".Trim(), user.Email,
                string.IsNullOrWhiteSpace(user.Phone) ? null : user.Phone);
    }
}
