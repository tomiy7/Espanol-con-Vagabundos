using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;

namespace PaymentsService.Infrastructure.Pricing;

public sealed class CoursesServiceOptions
{
    public const string SectionName = "CoursesService";

    public string BaseUrl { get; set; } = "http://localhost:5002";
}

// Cene iz Courses-a: GET /courses/{id}/pricing (javan endpoint, radi i za kurs skinut iz ponude).
public sealed class CoursePricingClient(HttpClient http, IOptions<CoursesServiceOptions> options) : ICoursePricing
{
    private sealed record PricingResponse(
        Guid CourseId, string? Currency, decimal? Individual, decimal? Pair, decimal? Group, decimal? Ebook);

    public async Task<CoursePrices?> GetAsync(Guid courseId, CancellationToken cancellationToken)
    {
        var url = $"{options.Value.BaseUrl.TrimEnd('/')}/courses/{courseId}/pricing";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            if (!response.IsSuccessStatusCode)
                throw new CoursePricingUnavailableException($"Courses returned {(int)response.StatusCode}.");

            var body = await response.Content.ReadFromJsonAsync<PricingResponse>(cancellationToken)
                ?? throw new CoursePricingUnavailableException("Courses returned an empty body.");

            return new CoursePrices(
                string.IsNullOrWhiteSpace(body.Currency) ? "RSD" : body.Currency.Trim().ToUpperInvariant(),
                body.Individual, body.Pair, body.Group, body.Ebook);
        }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException
                                      || (e is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new CoursePricingUnavailableException("Courses did not respond.", e);
        }
    }
}
