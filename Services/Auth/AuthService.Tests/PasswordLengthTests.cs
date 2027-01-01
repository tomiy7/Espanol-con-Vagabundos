using System.Net;
using System.Net.Http.Json;

namespace AuthService.Tests;

// bcrypt gleda samo prva 72 bajta, pa se duza lozinka odbija umesto da joj se kraj precutno zanemari.
public class PasswordLengthTests(AuthFactory factory) : AuthTestBase(factory)
{
    private const string Message = "Password must have at most 72 bytes";

    // "Aa1!" ima 4 bajta, slovo "č" dva: 34 slova = 72 bajta, a 35 slova = 74 bajta (samo 39 znakova).
    private static string WithDiacritics(int count) => "Aa1!" + new string('č', count);

    private Task<HttpResponseMessage> Register(string password) => Factory.CreateClient().PostAsJsonAsync("/auth/register", new
    {
        username = "ana_test", email = "ana@test.local", phone = "0601234567", password, confirmPassword = password,
        firstName = "Ana", lastName = "Test", gender = "Female"
    });

    private Task<HttpResponseMessage> Reset(string password) => Factory.CreateClient().PostAsJsonAsync("/auth/reset-password",
        new { token = "ne-postoji", password, confirmPassword = password });

    [IntegrationFact]
    public async Task Registration_refuses_a_password_over_72_bytes()
    {
        var refused = await Register(WithDiacritics(35));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains(Message, await refused.Content.ReadAsStringAsync());
        Assert.True((await Register(WithDiacritics(34))).IsSuccessStatusCode);
    }

    [IntegrationFact]
    public async Task Password_reset_refuses_a_password_over_72_bytes()
    {
        Assert.Contains(Message, await (await Reset(WithDiacritics(35))).Content.ReadAsStringAsync());
        // 72 bajta prolazi proveru lozinke, pa je greska samo nepostojeci token.
        Assert.Equal("INVALID_TOKEN", await Error(await Reset(WithDiacritics(34))));
    }
}
