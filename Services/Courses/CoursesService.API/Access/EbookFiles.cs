using System.Net;
using System.Net.Http.Headers;
using CoursesService.API.Options;
using Microsoft.Extensions.Options;

namespace CoursesService.API.Access;

// Payments nije odgovorio - fajl se ne daje "na slepo".
public sealed class PaymentsUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

// Payments je odbio korisnikov token (npr. istekao) - za klijenta je to 401.
public sealed class PaymentsRejectedTokenException() : Exception("Payments rejected the user token.");

// Directus ne daje fajl (ne radi, token nije podesen ili nema prava).
public sealed class EbookUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

// Placena e-knjiga: Payments kaze da li je placena, a Directus cuva PDF. Adresa i ID fajla ne
// izlaze iz servisa.
public sealed class EbookFiles(HttpClient http, IOptions<PaymentsServiceOptions> payments, IOptions<DirectusOptions> directus)
{
    private sealed record EbookAccess(bool HasAccess);

    // Pita se KORISNIKOVIM tokenom, kao i Groups za lekcije.
    public async Task<bool> IsPaidAsync(string bearerToken, Guid courseId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await SendAsync(
                $"{payments.Value.BaseUrl.TrimEnd('/')}/payments/ebook-access?courseId={courseId}", bearerToken, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new PaymentsRejectedTokenException();

            if (!response.IsSuccessStatusCode)
                throw new PaymentsUnavailableException($"Payments service returned {(int)response.StatusCode}.");

            return (await response.Content.ReadFromJsonAsync<EbookAccess>(cancellationToken))?.HasAccess ?? false;
        }
        catch (Exception e) when (IsFailure(e, cancellationToken))
        {
            throw new PaymentsUnavailableException("Payments service did not respond.", e);
        }
    }

    // null = fajl ne postoji. Fajl se prosledjuje kako stize, ne cita se ceo u memoriju.
    public async Task<Stream?> OpenAsync(Guid fileId, CancellationToken cancellationToken)
    {
        // Bez tokena bi zahtev isao kao Public i uspeo samo ako je placeni fajl javan.
        if (string.IsNullOrWhiteSpace(directus.Value.Token))
            throw new EbookUnavailableException("Directus:Token is not set.");

        try
        {
            var response = await SendAsync(
                $"{directus.Value.BaseUrl.TrimEnd('/')}/assets/{fileId}", directus.Value.Token, cancellationToken);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsStreamAsync(cancellationToken);

            using (response)
                return response.StatusCode == HttpStatusCode.NotFound
                    ? null
                    : throw new EbookUnavailableException(
                        $"Directus returned {(int)response.StatusCode}; check the token, its file permissions and that the file exists.");
        }
        catch (Exception e) when (IsFailure(e, cancellationToken))
        {
            throw new EbookUnavailableException("Directus did not respond.", e);
        }
    }

    private Task<HttpResponseMessage> SendAsync(string url, string token, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private static bool IsFailure(Exception e, CancellationToken cancellationToken) =>
        e is HttpRequestException or System.Text.Json.JsonException
        || (e is TaskCanceledException && !cancellationToken.IsCancellationRequested);
}
