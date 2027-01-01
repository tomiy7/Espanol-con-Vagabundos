using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Messaging;
using Microsoft.Extensions.Options;
using NotificationsService.API.Options;
using NotificationsService.API.Templates;

namespace NotificationsService.API.Payments;

public sealed record PaymentSlip(PaymentSlipInfo Info, byte[] Pdf);

// Uplatnica se uzima tek pri slanju, pa je uvek vazeca. null = uplata je u medjuvremenu
// placena, ponistena ili ne postoji (mejl se preskace). Kvar baca izuzetak (poruka se ponavlja), a
// pogresno podesavanje PermanentMessageException: ponavljanje ga ne popravlja, a zadrzalo bi sve
// ostale mejlove. Takva poruka ide u .dead i moze da se vrati kad se podesavanje ispravi.
public interface IPaymentSlipClient
{
    Task<PaymentSlip?> GetAsync(Guid paymentId, string payerName, CancellationToken cancellationToken);
}

public sealed class PaymentsServiceSlipClient(HttpClient http, IOptions<PaymentsServiceOptions> options) : IPaymentSlipClient
{
    // Oblik odgovora iz PaymentsService.API.DTOs.InternalSlipResponse.
    private sealed record SlipDto(
        decimal Amount, string Currency, DateTime? DueAt, string ReceiverName, string ReceiverAccount,
        string Model, string ReferenceNumber, string Purpose, byte[] Pdf);

    public async Task<PaymentSlip?> GetAsync(Guid paymentId, string payerName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.BaseUrl))
            throw new PermanentMessageException("PaymentsService:BaseUrl is not configured.");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{options.Value.BaseUrl.TrimEnd('/')}/internal/payments/{paymentId}/slip");
        request.Headers.Add("X-Service-Key", options.Value.ServiceKey);
        request.Content = JsonContent.Create(new { payerName });

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
            return null;

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new PermanentMessageException("Payments rejected the service key (PaymentsService:ServiceKey).");

        if (response.StatusCode == HttpStatusCode.ServiceUnavailable && await SlipsNotConfigured(response, cancellationToken))
            throw new PermanentMessageException("Payments cannot create slips: the receiver account is not configured.");

        response.EnsureSuccessStatusCode();

        var dto = await response.Content.ReadFromJsonAsync<SlipDto>(cancellationToken)
            ?? throw new HttpRequestException("Payments returned an empty payment slip.");
        return new PaymentSlip(
            new PaymentSlipInfo(dto.Amount, dto.Currency, dto.DueAt, dto.ReceiverName, dto.ReceiverAccount,
                dto.Model, dto.ReferenceNumber, dto.Purpose),
            dto.Pdf);
    }

    // 503 moze da vrati i neko izmedju servisa, pa se gleda kod iz tela (Payments ErrorCodes).
    private static async Task<bool> SlipsNotConfigured(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            return problem.ValueKind == JsonValueKind.Object
                && problem.TryGetProperty("code", out var code)
                && code.ValueKind == JsonValueKind.String && code.GetString() == "PAYMENT_SLIPS_UNAVAILABLE";
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
