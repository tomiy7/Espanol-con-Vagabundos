namespace PaymentsService.Application.Interfaces;

// Podaci jedne uplatnice (Nalog za uplatu, Obrazac 1) - isti za PDF i za NBS IPS QR kod.
// ReceiverAccount je racun od 18 cifara, bez crtica.
public sealed record PaymentSlipData(
    string ReceiverAccount,
    string ReceiverName,
    string ReceiverAddress,
    string PayerName,
    decimal Amount,
    string Currency,
    string PaymentCode,
    string Model,
    string ReferenceNumber,
    string Purpose,
    DateTime? DueAt,
    string ReceiverPib = "",
    string ReceiverRegistrationNumber = "");

public interface IQrCodeGenerator
{
    byte[] GenerateIpsQrCode(PaymentSlipData slip);
}

public interface IPaymentSlipGenerator
{
    byte[] GeneratePaymentSlipPdf(PaymentSlipData slip, byte[] qrCodeImage);
}
