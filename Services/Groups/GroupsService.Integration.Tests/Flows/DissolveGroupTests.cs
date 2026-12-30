using System.Net;
using GroupsService.Domain.Exceptions;
using GroupsService.Infrastructure.Data;
using GroupsService.Infrastructure.Repository;
using GroupsService.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace GroupsService.Integration.Tests.Flows;

// Zatvaranje prazne grupe (npr. posle spajanja 2 + 4 u jednu): oslobadja termine profesora.
public class DissolveGroupTests(ApiFactory factory) : ApiTestBase(factory)
{
    private readonly TestUser _professor = TestUser.Professor();

    private Task<HttpResponseMessage> Dissolve(Guid groupId, TestUser? user = null) =>
        Post(user ?? _professor, $"/groups/{groupId}/dissolve");

    [IntegrationFact]
    public async Task Empty_group_is_closed_audited_and_frees_the_slots()
    {
        var groupId = await CreateGroup(_professor, hour: 18);
        Assert.False((await Post(_professor, "/groups", new { courseId = CourseId, slots = Slots(_professor.Id, 18) })).IsSuccessStatusCode);

        await AssertStatus(HttpStatusCode.NoContent, await Dissolve(groupId));

        Assert.Equal("Dissolved", (await GetGroup(_professor, groupId)).GetProperty("status").GetString());
        await AssertStatus(HttpStatusCode.Created, await Post(_professor, "/groups", new { courseId = CourseId, slots = Slots(_professor.Id, 18) }));
        Assert.Contains("DissolveGroup", (await Json(await Get(TestUser.Admin(), $"/audit?entityId={groupId}"))).ToString());
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_DISSOLVE", await Dissolve(groupId));
    }

    [IntegrationFact]
    public async Task Group_with_members_a_started_one_and_other_types_are_not_closed()
    {
        var withMember = await CreateGroup(_professor, hour: 9);
        await AddMember(_professor, withMember, TestUser.Student());
        var started = await CreateGroup(_professor, hour: 10);
        for (var i = 0; i < 3; i++) await AddMember(_professor, started, TestUser.Student());
        await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/groups/{started}/start"));
        var individual = (await Json(await Post(TestUser.Student(), "/enrollments/individual",
            new { courseId = CourseId, professorId = _professor.Id }))).GetProperty("groupId").GetGuid();

        foreach (var id in new[] { withMember, started, individual })
            await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_DISSOLVE", await Dissolve(id));
        await AssertProblem(HttpStatusCode.NotFound, "GROUP_NOT_FOUND", await Dissolve(Guid.NewGuid()));
    }

    [IntegrationFact]
    public async Task Only_staff_can_close_a_group()
    {
        var groupId = await CreateGroup(_professor);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(null, $"/groups/{groupId}/dissolve")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Dissolve(groupId, TestUser.Student())).StatusCode);
        await AssertStatus(HttpStatusCode.NoContent, await Dissolve(groupId, TestUser.Admin()));
    }

    [IntegrationFact]
    public async Task Entering_a_group_while_it_is_being_closed_is_a_conflict()
    {
        var groupId = await CreateGroup(_professor);
        using var scope = Factory.Services.CreateScope();
        var repository = new GroupRepository(scope.ServiceProvider.GetRequiredService<GroupDbContext>());
        var stale = (await repository.GetByIdAsync(groupId))!;
        await AssertStatus(HttpStatusCode.NoContent, await Dissolve(groupId));

        stale.AddMember(Guid.NewGuid(), Guid.NewGuid());
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repository.SaveChangesAsync());
    }
}
