using System.Globalization;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.ValueObjects;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PaymentsService.Infrastructure.Documents;

// Nalog za uplatu u rasporedu Obrasca 1 (levo uplatilac / svrha / primalac, desno sifra
// placanja, valuta, iznos, racun primaoca, model i poziv na broj, NBS IPS QR kod), sa
// info trakom primaoca iznad. Moze se odstampati i predati u banci/posti ili skenirati.
public class PaymentSlipPdfDocument(PaymentSlipData slip, byte[] qrCodeImage) : IDocument
{
    private const string Ink = "#1f3a5f";
    private const float Label = 7;
    private const float Value = 10;

    public DocumentMetadata GetMetadata() => new()
    {
        Title = "Nalog za uplatu - Español con Vagabundos",
        Author = "Español con Vagabundos"
    };

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(12, Unit.Millimetre);
            page.DefaultTextStyle(t => t.FontSize(Value).FontColor(Colors.Black));

            page.Content().Column(column =>
            {
                column.Item().PaddingBottom(2, Unit.Millimetre).Element(InfoBar);
                column.Item().Element(Form);
            });
        });
    }

    // Traka iznad naloga (kao kod EPS-a): podaci primaoca i rok za uplatu.
    private void InfoBar(IContainer container)
    {
        var parts = new[]
        {
            slip.ReceiverAddress,
            string.IsNullOrWhiteSpace(slip.ReceiverPib) ? "" : $"PIB: {slip.ReceiverPib}",
            string.IsNullOrWhiteSpace(slip.ReceiverRegistrationNumber) ? "" : $"Matični broj: {slip.ReceiverRegistrationNumber}"
        }.Where(p => !string.IsNullOrWhiteSpace(p));

        container.BorderBottom(0.75f).BorderColor(Ink).PaddingBottom(1.5f, Unit.Millimetre).Row(row =>
        {
            row.RelativeItem().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8).FontColor(Ink));
                t.Span(slip.ReceiverName).Bold();
                foreach (var part in parts)
                    t.Span($"     {part}");
            });
            if (slip.DueAt is { } dueAt)
                row.AutoItem().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(Ink));
                    t.Span("Rok za uplatu: ");
                    t.Span(dueAt.ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture)).Bold();
                });
        });
    }

    // Sam nalog: okvir ~186 x 95 mm, kao na obrascu iz banke.
    private void Form(IContainer container)
    {
        container.Height(95, Unit.Millimetre).Border(1).BorderColor(Ink).Padding(4, Unit.Millimetre).Row(row =>
        {
            row.RelativeItem().PaddingRight(4, Unit.Millimetre).Column(left =>
            {
                left.Item().Element(c => Field(c, "uplatilac", slip.PayerName, 15));
                left.Item().PaddingTop(2, Unit.Millimetre).Element(c => Field(c, "svrha uplate", slip.Purpose, 15));
                left.Item().PaddingTop(2, Unit.Millimetre).Element(c =>
                    Field(c, "primalac", string.IsNullOrWhiteSpace(slip.ReceiverAddress)
                        ? slip.ReceiverName
                        : $"{slip.ReceiverName}\n{slip.ReceiverAddress}", 15));
                left.Item().ExtendVertical().AlignBottom().Row(sign =>
                {
                    sign.RelativeItem().Element(c => SignatureLine(c, "pečat i potpis uplatioca"));
                    sign.ConstantItem(6, Unit.Millimetre);
                    sign.RelativeItem().Element(c => SignatureLine(c, "mesto i datum prijema"));
                });
            });

            row.ConstantItem(1).Background(Ink);

            row.RelativeItem().PaddingLeft(4, Unit.Millimetre).Column(right =>
            {
                right.Item().AlignRight().Text("NALOG ZA UPLATU").Bold().FontSize(12).FontColor(Ink);
                right.Item().PaddingTop(3, Unit.Millimetre).Row(r =>
                {
                    r.ConstantItem(18, Unit.Millimetre).Element(c => Field(c, "šifra plaćanja", slip.PaymentCode));
                    r.ConstantItem(2, Unit.Millimetre);
                    r.ConstantItem(14, Unit.Millimetre).Element(c => Field(c, "valuta", slip.Currency));
                    r.ConstantItem(2, Unit.Millimetre);
                    r.RelativeItem().Element(c => Field(c, "iznos", $"= {FormatAmount(slip.Amount)}", alignRight: true));
                });
                right.Item().PaddingTop(2, Unit.Millimetre)
                    .Element(c => Field(c, "račun primaoca", Mod97.FormatAccount(slip.ReceiverAccount)));
                right.Item().PaddingTop(2, Unit.Millimetre).Row(r =>
                {
                    r.ConstantItem(12, Unit.Millimetre).Element(c => Field(c, "model", slip.Model));
                    r.ConstantItem(2, Unit.Millimetre);
                    r.RelativeItem().Element(c => Field(c, "poziv na broj (odobrenje)", slip.ReferenceNumber));
                });
                right.Item().ExtendVertical().PaddingTop(3, Unit.Millimetre).Row(bottom =>
                {
                    bottom.ConstantItem(32, Unit.Millimetre).Column(qr =>
                    {
                        qr.Item().Image(qrCodeImage);
                        qr.Item().AlignCenter().Text("NBS IPS QR").FontSize(Label).FontColor(Ink);
                    });
                    bottom.ConstantItem(6, Unit.Millimetre);
                    bottom.RelativeItem().AlignBottom().Element(c => SignatureLine(c, "datum valute"));
                });
            });
        });
    }

    private static void Field(IContainer container, string label, string value, float minHeightMm = 0, bool alignRight = false)
    {
        container.Column(c =>
        {
            c.Item().Text(label).FontSize(Label).FontColor(Ink);
            var box = c.Item().Border(0.75f).BorderColor(Ink).PaddingHorizontal(2).PaddingVertical(1.5f);
            if (minHeightMm > 0)
                box = box.MinHeight(minHeightMm, Unit.Millimetre);
            var text = box.Text(value).FontSize(Value);
            if (alignRight)
                text.AlignRight();
        });
    }

    private static void SignatureLine(IContainer container, string label)
    {
        container.Column(c =>
        {
            c.Item().Height(6, Unit.Millimetre).BorderBottom(0.75f).BorderColor(Ink);
            c.Item().Text(label).FontSize(Label).FontColor(Ink);
        });
    }

    // 12000 -> "12.000,00" (srpski zapis), bez zavisnosti od kulture servera.
    private static string FormatAmount(decimal amount) =>
        amount.ToString("#,##0.00", CultureInfo.InvariantCulture).Replace(',', ' ').Replace('.', ',').Replace(' ', '.');
}
