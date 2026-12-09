using System.ComponentModel.DataAnnotations;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;

namespace PaymentsService.API.DTOs;

// Kupovina e-knjige. Iznos i valutu odredjuje server (cena iz Courses-a).
// Kurs se ne kupuje ovde: uplatnice za kurs nastaju same kad je grupa potvrdjena.
public class CreatePaymentRequest
{
    public Guid? CourseId { get; set; }
    public ProductType ProductType { get; set; } = ProductType.Ebook;

    // Ime uplatioca na uplatnici (najvise 70 znakova, kao u IPS QR); prazno = ime iz naloga.
    [MaxLength(70)]
    public string PayerName { get; set; } = string.Empty;
}

public class ChangePlanKindRequest
{
    public PlanKind Kind { get; set; }
}

public class ResolveReviewRequest
{
    [MaxLength(PaymentPlan.MaxResolutionLength)]
    public string Resolution { get; set; } = string.Empty;
}

public record EbookPaymentResponse(
    Guid PaymentId, string ReferenceNumber, decimal Amount, string Currency,
    string QrCodeImageBase64, string UplatnicaPdfBase64);
