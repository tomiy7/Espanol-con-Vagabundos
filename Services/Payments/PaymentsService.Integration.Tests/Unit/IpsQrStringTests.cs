using PaymentsService.Application.Interfaces;
using PaymentsService.Infrastructure.Qr;

namespace PaymentsService.Integration.Tests.Unit;

// Sadrzaj NBS IPS QR koda (K:PR) - banke odbijaju kod koji ne postuje format.
public class IpsQrStringTests
{
    private static PaymentSlipData Slip(
        string payer = "Ana Anić", string purpose = "Kurs španskog jezika, rata 1/2", decimal amount = 12000m,
        string address = "Beograd") =>
        new("260005601001611379", "Español con Vagabundos", address, payer, amount, "RSD", "289", "97",
            "45261209123456789", purpose, null);

    [Fact]
    public void Builds_all_fields_in_order_with_decimal_comma_and_model()
    {
        Assert.Equal(
            "K:PR|V:01|C:1|R:260005601001611379|N:Español con Vagabundos\r\nBeograd|I:RSD12000,00|" +
            "P:Ana Anić|SF:289|S:Kurs španskog jezika, rata 1/2|RO:9745261209123456789",
            IpsQrCodeGenerator.BuildIpsString(Slip()));
    }

    [Fact]
    public void Amount_uses_a_comma_whatever_the_server_culture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");
            Assert.Contains("|I:RSD1500,50|", IpsQrCodeGenerator.BuildIpsString(Slip(amount: 1500.5m)));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Long_or_unsafe_values_are_cut_and_cleaned()
    {
        var ips = IpsQrCodeGenerator.BuildIpsString(Slip(payer: "Ana|Anić\nBeograd", purpose: new string('s', 50)));

        Assert.Contains("|P:Ana Anić Beograd|", ips);
        Assert.Contains($"|S:{new string('s', 35)}|", ips);
        Assert.Equal(10, ips.Split('|').Length);
    }

    [Fact]
    public void Optional_payer_and_address_are_left_out()
    {
        var ips = IpsQrCodeGenerator.BuildIpsString(Slip(payer: " ", address: ""));

        Assert.DoesNotContain("|P:", ips);
        Assert.Contains("|N:Español con Vagabundos|", ips);
    }

    [Fact]
    public void Generates_a_png_image()
    {
        var png = new IpsQrCodeGenerator().GenerateIpsQrCode(Slip());

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }
}
