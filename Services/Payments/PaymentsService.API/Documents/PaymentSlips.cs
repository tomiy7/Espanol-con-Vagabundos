using Microsoft.Extensions.Options;
using PaymentsService.API.Security;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Entities;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.API.Documents;

// Racun, naziv i adresa primaoca uplate (podesavanja, ne kod). Racun: 18 cifara ili
// "160-0000000012345-67"; prazan = uplatnice nisu dostupne (503), neispravan = servis ne startuje.
public sealed class PaymentReceiverOptions
{
    public const string SectionName = "Payments:Receiver";

    // Sifra placanja 289: transakcije po nalogu gradjana (bezgotovinski, kao u m-bankingu).
    public const string PaymentCode = "289";

    public string Account { get; set; } = string.Empty;
    public string Name { get; set; } = "Español con Vagabundos";
    public string Address { get; set; } = string.Empty;

    // Za info traku na vrhu uplatnice (opciono).
    public string Pib { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;

    public bool IsValid() => string.IsNullOrWhiteSpace(Account) || Mod97.NormalizeAccount(Account) is not null;
}

// Pravi uplatnicu (podaci, QR i PDF) za ucenika, osoblje i mejl.
public sealed class PaymentSlips
{
    private readonly IQrCodeGenerator _qr;
    private readonly IPaymentSlipGenerator _slips;
    private readonly PaymentReceiverOptions _receiver;

    public PaymentSlips(IQrCodeGenerator qr, IPaymentSlipGenerator slips, IOptions<PaymentReceiverOptions> receiver)
    {
        _qr = qr;
        _slips = slips;
        _receiver = receiver.Value;
    }

    // Bez racuna primaoca uplatnica nema smisla (QR ne bi radio).
    public bool ReceiverConfigured => Mod97.NormalizeAccount(_receiver.Account) is not null;

    public (PaymentSlipData Data, byte[] Qr, byte[] Pdf) Create(Payment payment, string purpose, string payerName)
    {
        var data = new PaymentSlipData(
            Mod97.NormalizeAccount(_receiver.Account)!, _receiver.Name, _receiver.Address, payerName,
            payment.Amount.Amount, payment.Amount.Currency, PaymentReceiverOptions.PaymentCode,
            Payment.ReferenceModel, payment.ReferenceNumber, purpose, payment.DueAt,
            _receiver.Pib, _receiver.RegistrationNumber);
        var qr = _qr.GenerateIpsQrCode(data);
        return (data, qr, _slips.GeneratePaymentSlipPdf(data, qr));
    }
}

// Mejl moze da ode samo ako Notifications ume da preuzme uplatnicu.
public sealed class SlipAvailability(IOptions<PaymentReceiverOptions> receiver, IOptions<ServiceAuthOptions> serviceAuth)
    : ISlipAvailability
{
    public bool Available { get; } =
        Mod97.NormalizeAccount(receiver.Value.Account) is not null && !string.IsNullOrWhiteSpace(serviceAuth.Value.ApiKey);
}
