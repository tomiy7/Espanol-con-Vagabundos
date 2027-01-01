using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GroupsService.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GroupsService.Integration.Tests.Flows;

// Poziv za par ide na mejl adresu: pozvani ne mora da ima nalog, a odgovara samo onaj
// ko je prijavljen tim (potvrdjenim) mejlom.
public class EmailInvitationTests(ApiFactory factory) : ApiTestBase(factory)
{
    private Task<HttpResponseMessage> Invite(TestUser inviter, string email, Guid? courseId = null) =>
        Post(inviter, "/enrollments/invite-partner", new { courseId = courseId ?? CourseId, inviteeEmail = email });

    private string TokenFor(string email) =>
        Factory.WithDb(db => db.PartnerInvitations.Single(i => i.InviteeEmail == email).Token);

    private async Task<List<JsonElement>> Mine(TestUser user)
    {
        var response = await Get(user, "/invitations/mine");
        await AssertStatus(HttpStatusCode.OK, response);
        return (await Json(response)).EnumerateArray().ToList();
    }

    [IntegrationFact]
    public async Task Someone_without_an_account_is_invited_and_accepts_after_registering()
    {
        var inviter = TestUser.Student();
        var later = TestUser.Student(); // nalog nastaje tek posle poziva

        await AssertStatus(HttpStatusCode.Created, await Invite(inviter, $"  {later.Email.ToUpperInvariant()} "));
        var token = TokenFor(later.Email);
        Assert.Null(Factory.WithDb(db => db.PartnerInvitations.Single().InviteeUserId));

        await AssertStatus(HttpStatusCode.OK, await Post(later, $"/invitations/{token}/accept"));

        Assert.Equal(later.Id, Factory.WithDb(db => db.PartnerInvitations.Single().InviteeUserId));
    }

    [IntegrationTheory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("nije-mejl")]
    [InlineData("Ana <ana@test.local>")]
    [InlineData("ana@test.local, iva@test.local")]
    [InlineData("ana@test.local\r\nBcc: x@test.local")]
    public async Task Invalid_email_is_rejected(string? email)
    {
        var response = await Post(TestUser.Student(), "/enrollments/invite-partner", new { courseId = CourseId, inviteeEmail = email });

        await AssertProblem(HttpStatusCode.BadRequest, "INVALID_INVITATION", response);
        Assert.Equal(0, Factory.WithDb(db => db.Enrollments.Count()));
    }

    [IntegrationFact]
    public async Task Email_longer_than_254_characters_is_rejected()
    {
        await AssertProblem(HttpStatusCode.BadRequest, "INVALID_INVITATION",
            await Invite(TestUser.Student(), new string('a', 250) + "@test.local"));
    }

    [IntegrationFact]
    public async Task Own_email_is_rejected_regardless_of_case()
    {
        var inviter = TestUser.Student();
        await AssertProblem(HttpStatusCode.BadRequest, "INVALID_INVITATION", await Invite(inviter, inviter.Email.ToUpperInvariant()));
    }

    [IntegrationFact]
    public async Task A_token_without_an_email_never_matches_an_invitation()
    {
        var invitee = TestUser.Student();
        await Invite(TestUser.Student(), invitee.Email);
        var token = TokenFor(invitee.Email);
        // stari poziv, napravljen pre uvodjenja mejla
        Factory.WithDb(db => db.Database.ExecuteSqlRaw("UPDATE partner_invitations SET invitee_email = NULL"));
        var client = ClientWithoutEmailClaim(invitee);

        await AssertProblem(HttpStatusCode.NotFound, "INVITATION_NOT_FOUND",
            await client.PostAsJsonAsync($"/invitations/{token}/accept", new { }));
        await AssertProblem(HttpStatusCode.NotFound, "INVITATION_NOT_FOUND",
            await client.PostAsJsonAsync($"/invitations/{token}/decline", new { }));
        Assert.Equal("[]", await client.GetStringAsync("/invitations/mine"));
    }

    [IntegrationFact]
    public async Task Mine_lists_only_open_invitations_for_my_email()
    {
        var me = TestUser.Student();
        var inviter = TestUser.Student();
        Factory.Users.Add(inviter.Id, "Marko Test");
        await Invite(inviter, me.Email);
        await Invite(TestUser.Student(), TestUser.Student().Email); // tudji poziv

        // istekao, odbijen, i poziv osobe koja vise ne trazi partnera
        var (expired, declined, taken) = (TestUser.Student(), TestUser.Student(), TestUser.Student());
        foreach (var other in new[] { expired, declined, taken }) await Invite(other, me.Email);
        string TokenOf(TestUser from) => Factory.WithDb(db =>
            db.PartnerInvitations.Single(i => i.InviterUserId == from.Id && i.InviteeEmail == me.Email).Token);
        Factory.WithDb(db => db.Database.ExecuteSqlRaw(
            "UPDATE partner_invitations SET expires_at = now() - interval '1 hour' WHERE inviter_user_id = {0}", expired.Id));
        await AssertStatus(HttpStatusCode.NoContent, await Post(me, $"/invitations/{TokenOf(declined)}/decline"));
        var enrollment = (await MyEnrollments(taken))[0].GetProperty("id").GetGuid();
        await AssertStatus(HttpStatusCode.NoContent, await Post(taken, $"/enrollments/{enrollment}/cancel"));

        var open = Assert.Single(await Mine(me));

        Assert.Equal(TokenOf(inviter), open.GetProperty("token").GetString());
        Assert.Equal(CourseId, open.GetProperty("courseId").GetGuid());
        Assert.Equal("Spanish A1", open.GetProperty("courseName").GetString());
        Assert.Equal("Marko Test", open.GetProperty("inviterName").GetString());
        Assert.True(open.GetProperty("expiresAt").GetDateTime() > DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(null, "/invitations/mine")).StatusCode);
    }

    [IntegrationFact]
    public async Task At_most_ten_invitations_in_24_hours_even_after_cancelling()
    {
        var inviter = TestUser.Student();
        for (var i = 0; i < 9; i++)
            await AssertStatus(HttpStatusCode.Created, await Invite(inviter, TestUser.Student().Email));
        var enrollment = (await MyEnrollments(inviter))[0].GetProperty("id").GetGuid();
        await AssertStatus(HttpStatusCode.NoContent, await Post(inviter, $"/enrollments/{enrollment}/cancel"));
        await AssertStatus(HttpStatusCode.Created, await Invite(inviter, TestUser.Student().Email));

        var eleventh = await Invite(inviter, TestUser.Student().Email);

        await AssertProblem(HttpStatusCode.BadRequest, "INVALID_INVITATION", eleventh);
        Assert.Contains("24 hours", await ErrorDetail(eleventh));
        Factory.WithDb(db => db.Database.ExecuteSqlRaw("UPDATE partner_invitations SET created_at = created_at - interval '25 hours'"));
        await AssertStatus(HttpStatusCode.Created, await Invite(inviter, TestUser.Student().Email));
    }

    [IntegrationFact]
    public async Task Parallel_invitations_do_not_get_around_the_limit()
    {
        var inviter = TestUser.Student();

        await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => Invite(inviter, TestUser.Student().Email, Guid.NewGuid())));

        Assert.Equal(10, Factory.WithDb(db => db.PartnerInvitations.Count()));
    }
}
