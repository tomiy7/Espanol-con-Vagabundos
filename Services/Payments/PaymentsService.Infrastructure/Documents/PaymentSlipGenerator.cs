using PaymentsService.Application.Interfaces;
using QuestPDF.Fluent;

namespace PaymentsService.Infrastructure.Documents;

public class PaymentSlipGenerator : IPaymentSlipGenerator
{
    public byte[] GeneratePaymentSlipPdf(PaymentSlipData slip, byte[] qrCodeImage) =>
        new PaymentSlipPdfDocument(slip, qrCodeImage).GeneratePdf();
}
