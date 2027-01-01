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

public sealed class PaymentsServiceOptions
{
    public const string Section = "PaymentsService";

    public string BaseUrl { get; set; } = "http://localhost:5005";
}

// Citanje fajla e-knjige iz Directus-a (samo server; token se ne salje klijentu).
public sealed class DirectusOptions
{
    public const string Section = "Directus";

    public string BaseUrl { get; set; } = "http://localhost:8055";
    public string Token { get; set; } = string.Empty;
}
