namespace GroupsService.Infrastructure.Clients;

public class AuthServiceOptions
{
    public const string SectionName = "AuthService";

    public string BaseUrl { get; set; } = string.Empty;

    // Servisni kljuc za Auth GET /auth/admin/users/{id} (AUTH_SERVICE_ADMIN_TOKEN u .env,
    // isti kao ServiceAuth:ApiKey na Auth-u, najmanje 32 znaka). NE upisivati ovde admin JWT
    // korisnika: on bi davao pun admin pristup dok ne istekne.
    public string ServiceAdminToken { get; set; } = string.Empty;
}