using System.Net;
using AuthService.API.Entities;

namespace AuthService.Tests;

// Izbor profesora pri individualnom upisu i pretraga ucenika za osoblje.
public class UserLookupTests(AuthFactory factory) : AuthTestBase(factory)
{
    private Task<HttpResponseMessage> Search(User? user, string q) =>
        Factory.ClientFor(user).GetAsync($"/auth/users/search?q={Uri.EscapeDataString(q)}");

    private async Task<List<string?>> Names(User staff, string q)
    {
        var response = await Search(staff, q);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).EnumerateArray().Select(u => u.GetProperty("fullName").GetString()).ToList();
    }

    [IntegrationFact]
    public async Task Every_logged_in_user_sees_professors_by_name_without_contact_data()
    {
        var student = Factory.AddUser("Ana", "Student");
        var second = Factory.AddUser("Mila", "Prof", Roles.Professor);
        var first = Factory.AddUser("Bojan", "Prof", Roles.Professor);
        Factory.AddUser("Admin", "Admin", Roles.Admin);

        var response = await Factory.ClientFor(student).GetAsync("/auth/professors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await Json(response)).EnumerateArray().ToList();
        Assert.Equal([first.Id, second.Id], list.Select(p => p.GetProperty("id").GetGuid()));
        Assert.Equal("Bojan Prof", list[0].GetProperty("fullName").GetString());
        Assert.All(list, p => Assert.Equal(["id", "fullName"], p.EnumerateObject().Select(x => x.Name)));
    }

    [IntegrationFact]
    public async Task Professors_list_requires_login()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Factory.ClientFor(null).GetAsync("/auth/professors")).StatusCode);
    }

    [IntegrationFact]
    public async Task Only_staff_can_search_students()
    {
        var student = Factory.AddUser("Ana", "Student");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Search(null, "ana")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Search(student, "ana")).StatusCode);
        foreach (var role in new[] { Roles.Professor, Roles.Admin })
            Assert.Equal(["Ana Student"], await Names(Factory.AddUser("Osoba", role, role), "ana"));
    }

    [IntegrationFact]
    public async Task Search_matches_full_name_username_and_email_and_returns_students_only()
    {
        var staff = Factory.AddUser("Marko", "Profesor", Roles.Professor);
        Factory.AddUser("Marko", "Petrović", username: "mpetar", email: "marko.p@skola.rs");
        Factory.AddUser("Jelena", "Ilić", username: "jeca", email: "jelena@skola.rs");

        Assert.Equal(["Marko Petrović"], await Names(staff, "marko"));
        Assert.Equal(["Marko Petrović"], await Names(staff, "RKO PETROV"));
        Assert.Equal(["Jelena Ilić"], await Names(staff, "  jeca "));
        Assert.Equal(["Jelena Ilić", "Marko Petrović"], await Names(staff, "@skola"));

        var found = (await Json(await Search(staff, "jeca")))[0];
        Assert.Equal(["id", "fullName", "username", "email"], found.EnumerateObject().Select(x => x.Name));
    }

    [IntegrationFact]
    public async Task Wildcards_are_plain_characters()
    {
        var staff = Factory.AddUser("Marko", "Profesor", Roles.Professor);
        Factory.AddUser("Ana", "Prva", username: "ana_prva");
        Factory.AddUser("Ana", "Druga", username: "anaxdruga");

        Assert.Empty(await Names(staff, "%%%"));
        Assert.Empty(await Names(staff, @"\\\"));
        Assert.Equal(["Ana Prva"], await Names(staff, "ana_"));

        Factory.AddUser("Eva", @"Kosa\Crta");
        Assert.Equal([@"Eva Kosa\Crta"], await Names(staff, @"sa\cr"));
        Assert.Empty(await Names(staff, @"ana\")); // ne sme da ponisti znak iza sebe
    }

    [IntegrationFact]
    public async Task Search_text_must_have_3_to_100_characters_and_at_most_20_students_are_returned()
    {
        var staff = Factory.AddUser("Marko", "Profesor", Roles.Professor);
        for (var i = 0; i < 21; i++) Factory.AddUser("Ana", $"Broj{i:00}");

        foreach (var bad in new[] { "", "an", "  an  ", new string('a', 101) })
        {
            var response = await Search(staff, bad);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("INVALID_SEARCH", await Error(response));
        }
        var missing = await Factory.ClientFor(staff).GetAsync("/auth/users/search");
        Assert.Equal("INVALID_SEARCH", await Error(missing));

        Assert.Equal(20, (await Names(staff, "ana")).Count);
    }
}
