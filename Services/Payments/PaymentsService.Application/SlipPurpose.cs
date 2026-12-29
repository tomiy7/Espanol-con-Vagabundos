using PaymentsService.Domain.Entities;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Application;

// "Svrha uplate" sa uplatnice. NBS IPS QR dozvoljava najvise 35 znakova (polje S).
public static class SlipPurpose
{
    public const string Ebook = "E-knjiga Español con Vagabundos";

    public static string For(Payment payment, PlanKind? kind) => payment.ProductType switch
    {
        ProductType.Ebook => Ebook,
        _ when kind == PlanKind.Installments => $"Kurs španskog jezika, rata {payment.InstallmentNumber}/2",
        _ => "Kurs španskog jezika"
    };
}
