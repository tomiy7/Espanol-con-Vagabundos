using System.Net;
using System.Text.Json;
using CoursesService.API.Entities;
using CoursesService.Tests.Infrastructure;

namespace CoursesService.Tests.Api;

// Napredak po sekcijama (po upisu iz Groups-a) i automatski zavrsetak kursa.
[Collection(CoursesCollection.Name)]
public class ProgressTests(CoursesFactory factory) : IAsyncLifetime
{
    private const int Weeks = 12; // Seed.Course

    private readonly TestUser _student = TestUser.Student();
    private Course _course = null!;
    private List<Lesson> _lessons = null!;
    private List<Section> _sections = null!;

    // Tri lekcije: 2 sekcije, 1 sekcija, bez sekcija.
    public async Task InitializeAsync()
    {
        await factory.ResetAsync();
        if (!CoursesFactory.IsConfigured) return;
        _course = Seed.Course();
        _lessons = [Seed.Lesson(_course, 1), Seed.Lesson(_course, 2), Seed.Lesson(_course, 3)];
        _sections = [Seed.Section(_lessons[0], 1, null), Seed.Section(_lessons[0], 2, null), Seed.Section(_lessons[1], 1, null)];
        await factory.SeedAsync([_course, .. _lessons, .. _sections]);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> Mark(int section, TestUser? user = null) =>
        (user ?? _student).Client(factory).PostAsync($"/progress/sections/{_sections[section].Id}/complete", null);

    private Task<HttpResponseMessage> Unmark(int section) =>
        _student.Client(factory).DeleteAsync($"/progress/sections/{_sections[section].Id}/complete");

    private async Task<JsonElement> Progress(TestUser? user = null)
    {
        var response = await (user ?? _student).Client(factory).GetAsync($"/progress/courses/{_course.Id}");
        return await Body(HttpStatusCode.OK, response);
    }

    private static async Task<JsonElement> Body(HttpStatusCode expected, HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {expected} but got {response.StatusCode}: {text}");
        using var doc = JsonDocument.Parse(text.Length == 0 ? "null" : text);
        return doc.RootElement.Clone();
    }

    private static async Task AssertProblem(HttpStatusCode expected, string code, HttpResponseMessage response) =>
        Assert.Equal(code, (await Body(expected, response)).GetProperty("code").GetString());

    private static int Int(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    [IntegrationFact]
    public async Task New_student_sees_every_lesson_with_nothing_done()
    {
        factory.Groups.Grant(_course.Id, 3);

        var progress = await Progress();

        Assert.Equal((3, 0, 0), (Int(progress, "totalSections"), Int(progress, "completedSections"), Int(progress, "percentage")));
        Assert.Equal([(_lessons[0].Id, 2), (_lessons[1].Id, 1), (_lessons[2].Id, 0)],
            progress.GetProperty("lessons").EnumerateArray().Select(l => (l.GetProperty("lessonId").GetGuid(), Int(l, "totalSections"))));
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("completedAt").ValueKind);
    }

    [IntegrationFact]
    public async Task Marking_and_unmarking_can_be_repeated()
    {
        factory.Groups.Grant(_course.Id, 3);
        await Body(HttpStatusCode.NoContent, await Mark(0));
        await Body(HttpStatusCode.NoContent, await Mark(0));
        await Body(HttpStatusCode.NoContent, await Mark(1));

        var progress = await Progress();
        Assert.Equal((2, 67), (Int(progress, "completedSections"), Int(progress, "percentage")));
        Assert.Equal(new[] { _sections[0].Id, _sections[1].Id }.Order(),
            progress.GetProperty("completedSectionIds").EnumerateArray().Select(i => i.GetGuid()).Order());
        Assert.Equal([2, 0, 0], progress.GetProperty("lessons").EnumerateArray().Select(l => Int(l, "completedSections")));

        await Body(HttpStatusCode.NoContent, await Unmark(0));
        await Body(HttpStatusCode.NoContent, await Unmark(0));
        Assert.Equal(1, Int(await Progress(), "completedSections"));
    }

    [IntegrationFact]
    public async Task Parallel_marks_of_one_section_are_all_accepted()
    {
        factory.Groups.Grant(_course.Id, 3);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Mark(0)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(1, Int(await Progress(), "completedSections"));
    }

    [IntegrationFact]
    public async Task Progress_belongs_to_the_enrollment()
    {
        factory.Groups.Grant(_course.Id, 3);
        await Mark(0);

        factory.Groups.Grant(_course.Id, 3); // otkazan pa ponovo upisan: nov upis

        Assert.Equal(0, Int(await Progress(), "completedSections"));
    }

    [IntegrationFact]
    public async Task Section_that_is_no_longer_shown_does_not_count()
    {
        factory.Groups.Grant(_course.Id, 3);
        await Mark(2);
        await factory.ExecuteSqlAsync($"UPDATE lessons SET is_visible = false WHERE id = '{_lessons[1].Id}'");

        var progress = await Progress();

        Assert.Equal((2, 0), (Int(progress, "totalSections"), Int(progress, "completedSections")));
        Assert.Empty(progress.GetProperty("completedSectionIds").EnumerateArray());
        await AssertProblem(HttpStatusCode.NotFound, "SECTION_NOT_FOUND", await Mark(2));
    }

    [IntegrationFact]
    public async Task Rights_are_checked()
    {
        await AssertProblem(HttpStatusCode.Forbidden, "NO_COURSE_ACCESS", await Mark(0));
        await AssertProblem(HttpStatusCode.Forbidden, "NO_COURSE_ACCESS", await _student.Client(factory).GetAsync($"/progress/courses/{_course.Id}"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/progress/courses/{_course.Id}")).StatusCode);

        factory.Groups.Grant(_course.Id, 1);
        await AssertProblem(HttpStatusCode.Forbidden, "LESSON_LOCKED", await Mark(2));
        await AssertProblem(HttpStatusCode.NotFound, "SECTION_NOT_FOUND",
            await _student.Client(factory).PostAsync($"/progress/sections/{Guid.NewGuid()}/complete", null));
        await AssertProblem(HttpStatusCode.NotFound, "COURSE_NOT_FOUND",
            await _student.Client(factory).GetAsync($"/progress/courses/{Guid.NewGuid()}"));

        factory.Groups.Unavailable = true;
        await AssertProblem(HttpStatusCode.ServiceUnavailable, "ACCESS_CHECK_UNAVAILABLE", await Mark(0));
    }

    [IntegrationFact]
    public async Task Staff_sees_an_empty_progress_and_cannot_mark()
    {
        Assert.Equal((3, 0), (Int(await Progress(TestUser.Professor()), "totalSections"), Int(await Progress(TestUser.Admin()), "completedSections")));
        await AssertProblem(HttpStatusCode.Forbidden, "NO_COURSE_ACCESS", await Mark(0, TestUser.Professor()));
    }

    // ---------- zavrsetak kursa ----------

    private async Task MarkAll()
    {
        for (var i = 0; i < _sections.Count; i++) await Body(HttpStatusCode.NoContent, await Mark(i));
    }

    [IntegrationFact]
    public async Task Finishing_everything_after_the_last_week_completes_the_course_once()
    {
        var enrollment = factory.Groups.Grant(_course.Id, 36, courseWeek: Weeks + 1);
        await MarkAll();
        await Mark(0);
        var progress = await Progress();

        var message = Assert.Single(factory.Outbox());
        Assert.Equal("CourseCompleted", message.Type);
        using var payload = JsonDocument.Parse(message.Payload);
        Assert.Equal((enrollment, _student.Id, _course.Id), (payload.RootElement.GetProperty("enrollmentId").GetGuid(),
            payload.RootElement.GetProperty("userId").GetGuid(), payload.RootElement.GetProperty("courseId").GetGuid()));
        Assert.Equal(100, Int(progress, "percentage"));
        Assert.Equal(JsonValueKind.String, progress.GetProperty("completedAt").ValueKind);

        // Skinuta oznaka ne vraca zavrsen kurs, a nova ne salje drugu poruku.
        await Unmark(0);
        await Mark(0);
        Assert.Single(factory.Outbox());
    }

    // Sadrzaj se cesto dodaje usput: prve tri objavljene lekcije nisu ceo kurs.
    [IntegrationFact]
    public async Task Finishing_early_waits_until_the_last_week_is_over()
    {
        var enrollment = factory.Groups.Grant(_course.Id, 33, courseWeek: Weeks);
        await MarkAll();
        Assert.Equal(100, Int(await Progress(), "percentage"));
        Assert.Empty(factory.Outbox());

        factory.Groups.Grant(_course.Id, 36, courseWeek: Weeks + 1, enrollmentId: enrollment);
        await Progress();

        Assert.Single(factory.Outbox());
    }

    [IntegrationTheory]
    [InlineData("Frozen")]
    [InlineData("Completed")]
    [InlineData(null)] // starija verzija Groups-a
    public async Task Only_an_active_enrollment_is_completed(string? status)
    {
        factory.Groups.Grant(_course.Id, 36, status!, Weeks + 1);
        await MarkAll();

        Assert.Empty(factory.Outbox());
    }

    [IntegrationFact]
    public async Task Course_without_a_duration_or_sections_never_completes_by_itself()
    {
        factory.Groups.Grant(_course.Id, 36, courseWeek: 50);
        await factory.ExecuteSqlAsync("UPDATE courses SET duration_weeks = 0");
        await MarkAll();
        Assert.Empty(factory.Outbox());

        await factory.ExecuteSqlAsync("UPDATE courses SET duration_weeks = 12; DELETE FROM sections");
        Assert.Equal(0, Int(await Progress(), "percentage"));
        Assert.Empty(factory.Outbox());
    }

    [IntegrationFact]
    public async Task Parallel_last_marks_complete_the_course_once()
    {
        factory.Groups.Grant(_course.Id, 36, courseWeek: Weeks + 1);

        await Task.WhenAll(Enumerable.Range(0, 9).Select(i => Mark(i % 3)));
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Progress()));

        Assert.Single(factory.Outbox());
    }
}
