using System.Net;
using GroupsService.Integration.Tests.Infrastructure;

namespace GroupsService.Integration.Tests.Flows;

// Zamrznut ucenik: sta vidi, kako nastavlja kad se grupa zavrsi i kako ga osoblje nalazi.
public class FrozenStudentTests(ApiFactory factory) : ApiTestBase(factory)
{
    // Pokrenuta grupa ciji sat ide vec 15 dana: treca nedelja, 9 otvorenih lekcija.
    private async Task<(Guid GroupId, TestUser Professor, List<TestUser> Students, List<Guid> Ids)> StartedGroup(int hour = 18)
    {
        var group = await ReadyGroup(hour);
        await AssertStatus(HttpStatusCode.NoContent, await Post(group.professor, $"/groups/{group.groupId}/start",
            new { unlockStartsAt = DateTime.UtcNow.AddDays(-15) }));
        return group;
    }

    private async Task Do(TestUser user, string url) => await AssertStatus(HttpStatusCode.NoContent, await Post(user, url));

    [IntegrationFact]
    public async Task Access_tells_the_status_and_the_course_week()
    {
        var (_, _, students, _) = await StartedGroup();

        var access = await Access(students[0]);

        Assert.Equal(("Active", 3, 9), (access.GetProperty("status").GetString(),
            access.GetProperty("courseWeek").GetInt32(), access.GetProperty("unlockedLessons").GetInt32()));
    }

    [IntegrationFact]
    public async Task Frozen_student_keeps_the_lessons_that_were_already_open()
    {
        var (_, professor, students, ids) = await StartedGroup();
        await Do(professor, $"/enrollments/{ids[0]}/freeze");
        await Factory.ExecuteSqlAsync($"UPDATE enrollments SET frozen_at = now() - interval '10 days' WHERE id = '{ids[0]}'");

        var access = await Access(students[0]);

        // Zamrznut 5. dana kursa: ostaje na prvoj nedelji.
        Assert.True(access.GetProperty("hasAccess").GetBoolean());
        Assert.Equal(("Frozen", 1, 3), (access.GetProperty("status").GetString(),
            access.GetProperty("courseWeek").GetInt32(), access.GetProperty("unlockedLessons").GetInt32()));
    }

    [IntegrationFact]
    public async Task Student_unfrozen_after_the_group_ended_continues_alone()
    {
        var (groupId, professor, students, ids) = await StartedGroup();
        await Do(professor, $"/enrollments/{ids[0]}/freeze");
        await Do(professor, $"/groups/{groupId}/complete");

        await Do(professor, $"/enrollments/{ids[0]}/unfreeze");

        var access = await Access(students[0]);
        Assert.Equal(("Active", 9), (access.GetProperty("status").GetString(), access.GetProperty("unlockedLessons").GetInt32()));
    }

    [IntegrationFact]
    public async Task Staff_sees_who_is_frozen_and_for_how_long()
    {
        var (groupId, professor, students, ids) = await StartedGroup();
        Factory.Users.Add(students[0].Id, "Ana Frozen");
        await Do(professor, $"/enrollments/{ids[0]}/freeze");
        await Do(professor, $"/enrollments/{ids[1]}/freeze");
        await Factory.ExecuteSqlAsync($"UPDATE enrollments SET frozen_at = now() - interval '31 days' WHERE id = '{ids[0]}'");
        await Do(professor, $"/groups/{groupId}/complete");

        var response = await Get(TestUser.Admin(), "/enrollments/frozen");
        await AssertStatus(HttpStatusCode.OK, response);
        var list = (await Json(response)).EnumerateArray().ToList();

        // Najduze zamrznut je prvi.
        Assert.Equal([ids[0], ids[1]], list.Select(e => e.GetProperty("enrollmentId").GetGuid()));
        Assert.Equal(("Ana Frozen", 31, true, "Completed"), (list[0].GetProperty("fullName").GetString(),
            list[0].GetProperty("daysFrozen").GetInt32(), list[0].GetProperty("expired").GetBoolean(), list[0].GetProperty("groupStatus").GetString()));
        Assert.Equal((0, false), (list[1].GetProperty("daysFrozen").GetInt32(), list[1].GetProperty("expired").GetBoolean()));
        await AssertStatus(HttpStatusCode.Forbidden, await Get(students[0], "/enrollments/frozen"));
    }
}
