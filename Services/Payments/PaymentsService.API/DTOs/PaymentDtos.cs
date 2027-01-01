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

// dueAt prazno = zadrzava se stari rok, ali najmanje 3 dana od danas.
public class ReissuePaymentRequest
{
    public DateTime? DueAt { get; set; }
}

public class InternalSlipRequest
{
    public string? PayerName { get; set; }
}

// Pdf ide kao base64.
public record InternalSlipResponse(
    decimal Amount, string Currency, DateTime? DueAt, string ReceiverName, string ReceiverAccount,
    string Model, string ReferenceNumber, string Purpose, byte[] Pdf);

public record EbookPaymentResponse(
    Guid PaymentId, string ReferenceNumber, decimal Amount, string Currency,
    string QrCodeImageBase64, string UplatnicaPdfBase64);

public record EbookAccessResponse(bool HasAccess);
