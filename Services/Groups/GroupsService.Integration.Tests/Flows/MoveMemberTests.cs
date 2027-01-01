using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GroupsService.Domain.Enums;
using GroupsService.Domain.Exceptions;
using GroupsService.Infrastructure.Data;
using GroupsService.Infrastructure.Repository;
using GroupsService.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace GroupsService.Integration.Tests.Flows;

// Premestanje clana izmedju grupa istog kursa (npr. 6 + 2 u 4 + 4). Upis ostaje isti, a
// ucenik ne dobija mejlove o otkazivanju.
public class MoveMemberTests(ApiFactory factory) : ApiTestBase(factory)
{
    private static readonly DateTime FirstLesson = DateTime.UtcNow.Date.AddDays(20).AddHours(17);
    private readonly TestUser _professor = TestUser.Professor();

    private async Task<(Guid GroupId, List<(TestUser User, Guid Enrollment)> Members)> GroupOf(
        int members, int hour, DateTime? firstLesson = null)
    {
        var groupId = await CreateGroup(_professor, hour: hour);
        if (firstLesson is not null) await Schedule(groupId, firstLesson.Value);
        var list = new List<(TestUser, Guid)>();
        for (var i = 0; i < members; i++)
        {
            var student = TestUser.Student();
            list.Add((student, await AddMember(_professor, groupId, student)));
        }
        return (groupId, list);
    }

    private async Task Schedule(Guid groupId, DateTime at) => await AssertStatus(HttpStatusCode.NoContent,
        await ClientFor(_professor).PutAsJsonAsync($"/groups/{groupId}/planned-start", new { plannedStartAt = at }));

    private Task<HttpResponseMessage> Move(Guid from, Guid enrollment, Guid to, TestUser? user = null) =>
        Post(user ?? _professor, $"/groups/{from}/members/{enrollment}/move", new { targetGroupId = to });

    private async Task<int> Count(Guid groupId) => (await GetGroup(_professor, groupId)).GetProperty("members").GetArrayLength();

    private async Task<string> Status(Guid groupId) => (await GetGroup(_professor, groupId)).GetProperty("status").GetString()!;

    private void ClearEvents() => Factory.ExecuteSqlAsync("TRUNCATE TABLE outbox_messages").GetAwaiter().GetResult();

    private List<(string Type, JsonElement Data)> Events() =>
        Factory.WithDb(db => db.OutboxMessages.OrderBy(m => m.OccurredAt).ToList())
            .Select(m => (m.Type, JsonDocument.Parse(m.Payload).RootElement.Clone())).ToList();

    [IntegrationFact]
    public async Task Six_and_two_become_four_and_four()
    {
        var (big, six) = await GroupOf(6, 18);
        var (small, two) = await GroupOf(2, 9);
        Assert.Equal("Searching", await EnrollmentStatus(two[0].User, two[0].Enrollment));
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(big, six[0].Enrollment, small));
        await AssertStatus(HttpStatusCode.NoContent, await Move(big, six[1].Enrollment, small));

        Assert.Equal((4, 4), (await Count(big), await Count(small)));
        Assert.Equal(("Ready", "Ready"), (await Status(big), await Status(small)));
        foreach (var (user, enrollment) in six.Concat(two))
            Assert.Equal("Ready", await EnrollmentStatus(user, enrollment));
        var moved = Assert.Single((await MyEnrollments(six[0].User)).EnumerateArray()); // isti upis, ne novi
        Assert.Equal(small, moved.GetProperty("groupId").GetGuid());

        var types = Events().Select(e => e.Type).ToList();
        Assert.Equal(2, types.Count(t => t == "MemberMoved"));
        Assert.Single(types, "GroupBecameReady");
        Assert.DoesNotContain(types, t => t is "EnrollmentCancelled" or "EnrollmentCreated"
            or "EnrollmentReturnedToSearching" or "MemberJoinedConfirmedGroup");
    }

    [IntegrationFact]
    public async Task Event_describes_the_new_group_and_is_audited()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(3, 9, FirstLesson);
        await ClientFor(members[0].User).PutAsJsonAsync($"/enrollments/{members[0].Enrollment}/payment-plan", new { paymentPlan = "Installments" });
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));

        var data = Assert.Single(Events()).Data;
        Assert.Equal(members[0].Enrollment, data.GetProperty("enrollmentId").GetGuid());
        Assert.Equal(members[0].User.Id, data.GetProperty("userId").GetGuid());
        Assert.Equal(CourseId, data.GetProperty("courseId").GetGuid());
        Assert.Equal(from, data.GetProperty("fromGroupId").GetGuid());
        Assert.Equal(to, data.GetProperty("toGroupId").GetGuid());
        Assert.Equal("Installments", data.GetProperty("paymentPlan").GetString());
        Assert.Equal(FirstLesson, data.GetProperty("firstLessonAt").GetDateTime());
        Assert.Equal(3, data.GetProperty("slots").GetArrayLength());

        var audit = await Json(await Get(TestUser.Admin(), $"/audit?entityId={from}&actorUserId={_professor.Id}"));
        Assert.Contains("MoveMember", audit.ToString());
        Assert.Contains(to.ToString(), audit.ToString());
    }

    [IntegrationFact]
    public async Task The_move_itself_can_confirm_the_target_group()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(2, 9, FirstLesson);
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));

        var events = Events();
        var confirmed = Assert.Single(events, e => e.Type == "GroupConfirmed");
        Assert.Equal(3, confirmed.Data.GetProperty("members").GetArrayLength());
        var moved = Assert.Single(events, e => e.Type == "MemberMoved");
        Assert.Equal(FirstLesson, moved.Data.GetProperty("firstLessonAt").GetDateTime());
        Assert.True(events.IndexOf(confirmed) < events.IndexOf(moved)); // Payments racuna na ovaj redosled
    }

    // Payments po vremenu upisa bira akciju, pa ga premestanje ne sme pomeriti.
    [IntegrationFact]
    public async Task Moved_member_keeps_the_enrollment_time()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, others) = await GroupOf(2, 9, FirstLesson);
        await Factory.ExecuteSqlAsync(
            $"UPDATE group_members SET joined_at = now() - interval '10 days' WHERE enrollment_id = '{members[0].Enrollment}'");
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));

        var (enrolled, now) = (DateTime.UtcNow.AddDays(-10), DateTime.UtcNow);
        var minute = TimeSpan.FromMinutes(1);
        var events = Events();
        Assert.Equal(enrolled, events.Single(e => e.Type == "MemberMoved").Data.GetProperty("enrolledAt").GetDateTime(), minute);
        var confirmed = events.Single(e => e.Type == "GroupConfirmed").Data.GetProperty("members").EnumerateArray()
            .ToDictionary(m => m.GetProperty("enrollmentId").GetGuid(), m => m.GetProperty("enrolledAt").GetDateTime());
        Assert.Equal(enrolled, confirmed[members[0].Enrollment], minute);
        Assert.Equal(now, confirmed[others[0].Enrollment], minute);
    }

    [IntegrationFact]
    public async Task Unconfirmed_source_that_falls_below_the_minimum_returns_only_its_own_members_to_searching()
    {
        var (from, members) = await GroupOf(3, 18);
        var (to, _) = await GroupOf(3, 9);
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));

        Assert.Equal("Forming", await Status(from));
        Assert.Equal("Ready", await EnrollmentStatus(members[0].User, members[0].Enrollment));
        Assert.Equal("Searching", await EnrollmentStatus(members[1].User, members[1].Enrollment));
        var returned = Events().Where(e => e.Type == "EnrollmentReturnedToSearching")
            .Select(e => e.Data.GetProperty("enrollmentId").GetGuid());
        Assert.Equal(new[] { members[1].Enrollment, members[2].Enrollment }.Order(), returned.Order());
    }

    [IntegrationFact]
    public async Task Member_moved_into_a_forming_group_waits_with_it_without_a_mail_about_searching()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(1, 9);
        ClearEvents();

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));

        Assert.Equal("Searching", await EnrollmentStatus(members[0].User, members[0].Enrollment));
        var moved = Assert.Single(Events());
        Assert.Equal("MemberMoved", moved.Type);
        Assert.Equal(JsonValueKind.Null, moved.Data.GetProperty("firstLessonAt").ValueKind);
    }

    [IntegrationFact]
    public async Task Confirmed_group_cannot_fall_from_three_to_two_but_a_smaller_one_can_be_emptied()
    {
        var (from, members) = await GroupOf(3, 18, FirstLesson);
        var (to, _) = await GroupOf(3, 9);

        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_MOVE_MEMBER", await Move(from, members[0].Enrollment, to));
        Assert.Equal((3, 3), (await Count(from), await Count(to)));

        await Post(members[2].User, $"/enrollments/{members[2].Enrollment}/cancel");
        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));
        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[1].Enrollment, to));
        Assert.Equal((0, 5), (await Count(from), await Count(to)));
    }

    [IntegrationFact]
    public async Task Closed_formation_window_does_not_stop_staff()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(3, 9);
        await Factory.ExecuteSqlAsync($"UPDATE groups SET formation_window_ends_at = now() - interval '1 day' WHERE id = '{to}'");

        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to));
    }

    [IntegrationFact]
    public async Task Invalid_targets_are_rejected_and_nothing_changes()
    {
        var (from, members) = await GroupOf(4, 18);
        var enrollment = members[0].Enrollment;
        var (full, _) = await GroupOf(6, 9);
        var (started, _) = await GroupOf(3, 10);
        await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/groups/{started}/start"));
        var otherCourse = await Post(_professor, "/groups", new { courseId = Guid.NewGuid(), slots = Slots(_professor.Id, 11) });
        var otherCourseId = (await Json(otherCourse)).GetProperty("groupId").GetGuid();
        var individual = await Post(TestUser.Student(), "/enrollments/individual", new { courseId = CourseId, professorId = _professor.Id });
        var individualId = (await Json(individual)).GetProperty("groupId").GetGuid();

        foreach (var target in new[] { from, full, started, otherCourseId, individualId })
            await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_MOVE_MEMBER", await Move(from, enrollment, target));

        await AssertProblem(HttpStatusCode.NotFound, "GROUP_NOT_FOUND", await Move(from, enrollment, Guid.NewGuid()));
        await AssertProblem(HttpStatusCode.NotFound, "GROUP_NOT_FOUND", await Move(Guid.NewGuid(), enrollment, full));
        await AssertProblem(HttpStatusCode.NotFound, "ENROLLMENT_NOT_FOUND", await Move(from, Guid.NewGuid(), full));
        await AssertProblem(HttpStatusCode.NotFound, "ENROLLMENT_NOT_FOUND", await Move(full, enrollment, from));
        Assert.Equal(4, await Count(from));
        Assert.DoesNotContain(Events(), e => e.Type == "MemberMoved");
    }

    [IntegrationFact]
    public async Task Members_of_a_started_group_cannot_be_moved()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(3, 9);
        await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/groups/{from}/start"));

        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_MOVE_MEMBER", await Move(from, members[0].Enrollment, to));
    }

    [IntegrationFact]
    public async Task Only_staff_can_move_members()
    {
        var (from, members) = await GroupOf(4, 18);
        var (to, _) = await GroupOf(1, 9);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(null, $"/groups/{from}/members/{members[0].Enrollment}/move", new { targetGroupId = to })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Move(from, members[0].Enrollment, to, members[0].User)).StatusCode);
        await AssertStatus(HttpStatusCode.NoContent, await Move(from, members[0].Enrollment, to, TestUser.Admin()));
    }

    [IntegrationFact]
    public async Task Two_moves_into_the_last_seat_let_only_one_in()
    {
        var (from, members) = await GroupOf(6, 18);
        var (to, _) = await GroupOf(5, 9);

        var responses = await Task.WhenAll(members.Take(4).Select(m => Move(from, m.Enrollment, to)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.NoContent),
            r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));
        Assert.Equal((5, 6), (await Count(from), await Count(to)));
    }

    // Ko udje u grupu dok se ona potvrdjuje (ili pocinje) mora da bude u dogadjaju potvrde,
    // inace ostaje bez uplatnice. Zato ta dva snimanja ne smeju oba da prodju.
    [IntegrationTheory]
    [InlineData("schedule")]
    [InlineData("start")]
    [InlineData("choice")]
    public async Task Entering_a_group_while_it_is_being_confirmed_or_started_is_a_conflict(string change)
    {
        var (groupId, _) = await GroupOf(3, 18);
        using var scope = Factory.Services.CreateScope();
        var repository = new GroupRepository(scope.ServiceProvider.GetRequiredService<GroupDbContext>());
        var stale = (await repository.GetByIdAsync(groupId))!;

        if (change is "schedule" or "choice") await Schedule(groupId, FirstLesson);
        else await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/groups/{groupId}/start"));

        // I izbor placanja: potvrda je vec poslala stari izbor.
        if (change == "choice") stale.ChangeMemberPaymentPlan(stale.Members.First().EnrollmentId, PaymentPlan.Installments);
        else stale.AddMember(Guid.NewGuid(), Guid.NewGuid());
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repository.SaveChangesAsync());
    }
}
