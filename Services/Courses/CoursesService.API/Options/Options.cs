namespace CoursesService.API.Options;

public sealed class PricingOptions
{
    public const string Section = "Pricing";

    // Valuta u kojoj su unete cene u Directus-u (uplatnica i IPS QR rade u RSD).
    public string Currency { get; set; } = "RSD";
}

// Pregled iz Directusa: ko posalje ovaj kljuc (X-Preview-Secret) vidi i neobjavljen kurs
// i naslove neobjavljenih lekcija. Sadrzaj lekcije i dalje samo osoblje / upisani.
public sealed class PreviewOptions
{
    public const string Section = "Preview";

    public string Secret { get; set; } = "";
}

public sealed class GroupsServiceOptions
{
    public const string Section = "GroupsService";

    public string BaseUrl { get; set; } = "http://localhost:5003";
}
