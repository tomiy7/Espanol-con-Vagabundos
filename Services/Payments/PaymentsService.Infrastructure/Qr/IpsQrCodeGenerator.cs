using System.Globalization;
using PaymentsService.Application.Interfaces;
using QRCoder;

namespace PaymentsService.Infrastructure.Qr;

// NBS IPS QR kod za "preseni" nalog (K:PR), kao na uplatnicama koje se skeniraju u m-bankingu.
// Pravila standarda: polja odvojena sa "|", UTF-8, iznos sa decimalnim zarezom, racun od
// 18 cifara, naziv primaoca do 70 znakova, svrha do 35, poziv na broj = model + broj.
public class IpsQrCodeGenerator : IQrCodeGenerator
{
    public byte[] GenerateIpsQrCode(PaymentSlipData slip)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(BuildIpsString(slip), QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        using var qrCode = new PngByteQRCode(qrCodeData);
        return qrCode.GetGraphic(10);
    }

    public static string BuildIpsString(PaymentSlipData slip)
    {
        var receiver = string.IsNullOrWhiteSpace(slip.ReceiverAddress)
            ? Clean(slip.ReceiverName)
            : $"{Clean(slip.ReceiverName)}\r\n{Clean(slip.ReceiverAddress)}";

        var fields = new List<string>
        {
            "K:PR",
            "V:01",
            "C:1",
            $"R:{slip.ReceiverAccount}",
            $"N:{Cut(receiver, 70)}",
            $"I:{slip.Currency}{slip.Amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')}"
        };
        if (!string.IsNullOrWhiteSpace(slip.PayerName))
            fields.Add($"P:{Cut(Clean(slip.PayerName), 70)}");
        fields.Add($"SF:{slip.PaymentCode}");
        if (!string.IsNullOrWhiteSpace(slip.Purpose))
            fields.Add($"S:{Cut(Clean(slip.Purpose), 35)}");
        if (!string.IsNullOrWhiteSpace(slip.ReferenceNumber))
            fields.Add($"RO:{slip.Model}{slip.ReferenceNumber}");

        return string.Join('|', fields);
    }

    // "|" je separator polja, a novi red je dozvoljen samo izmedju naziva i adrese primaoca.
    private static string Clean(string value) =>
        value.Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..max].TrimEnd();
}
