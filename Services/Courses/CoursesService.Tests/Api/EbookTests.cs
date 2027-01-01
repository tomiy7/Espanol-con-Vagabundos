using System.Net;
using System.Text.Json;
using CoursesService.API.Entities;
using CoursesService.API.Options;
using CoursesService.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoursesService.Tests.Api;

// GET /courses/{id}/ebook: PDF samo za osoblje i one koji su platili (Payments).
[Collection(CoursesCollection.Name)]
public class EbookTests(CoursesFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Course> CourseWithEbook(bool published = true, bool hasFile = true)
    {
        var course = Seed.Course(published);
        course.EbookId = hasFile ? Guid.NewGuid() : null;
        await factory.SeedAsync(course);
        return course;
    }

    private Task<HttpResponseMessage> Download(TestUser user, Guid courseId) =>
        user.Client(factory).GetAsync($"/courses/{courseId}/ebook");

    private static async Task AssertProblem(HttpStatusCode status, string code, HttpResponseMessage response, Course? course = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"Expected {status} but got {response.StatusCode}: {body}");
        using var doc = JsonDocument.Parse(body);
        Assert.Equal(code, doc.RootElement.GetProperty("code").GetString());
        if (course?.EbookId is { } file) Assert.DoesNotContain(file.ToString(), body);
        Assert.DoesNotContain("directus", body, StringComparison.OrdinalIgnoreCase);
    }

    [IntegrationFact]
    public async Task Buyer_downloads_the_file()
    {
        var course = await CourseWithEbook();
        factory.Backend.Paid = true;
        var student = TestUser.Student();
        var token = student.Token();

        var response = await student.Client(factory, token).GetAsync($"/courses/{course.Id}/ebook");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"{course.Slug}.pdf", response.Content.Headers.ContentDisposition.FileName);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(factory.Backend.File, await response.Content.ReadAsByteArrayAsync());
        // Payments dobija korisnikov token, Directus samo svoj.
        Assert.Equal(
        [
            ($"{FakeBackend.PaymentsUrl}/payments/ebook-access?courseId={course.Id}", token),
            ($"{FakeBackend.DirectusUrl}/assets/{course.EbookId}", FakeBackend.DirectusToken)
        ], factory.Backend.Requests);
    }

    [IntegrationFact]
    public async Task Without_a_payment_the_file_is_not_even_requested()
    {
        var course = await CourseWithEbook();

        await AssertProblem(HttpStatusCode.Forbidden, "NO_EBOOK_ACCESS", await Download(TestUser.Student(), course.Id), course);

        Assert.DoesNotContain(factory.Backend.Requests, r => r.Url.StartsWith(FakeBackend.DirectusUrl));
        await AssertProblem(HttpStatusCode.Unauthorized, "UNAUTHORIZED",
            await factory.CreateClient().GetAsync($"/courses/{course.Id}/ebook"));
    }

    [IntegrationFact]
    public async Task Staff_downloads_without_a_payment_check()
    {
        var course = await CourseWithEbook();

        Assert.Equal(HttpStatusCode.OK, (await Download(TestUser.Professor(), course.Id)).StatusCode);

        Assert.DoesNotContain(factory.Backend.Requests, r => r.Url.StartsWith(FakeBackend.PaymentsUrl));
    }

    [IntegrationFact]
    public async Task Buyer_keeps_the_file_when_the_course_is_withdrawn()
    {
        var course = await CourseWithEbook(published: false);
        factory.Backend.Paid = true;

        Assert.Equal(HttpStatusCode.OK, (await Download(TestUser.Student(), course.Id)).StatusCode);
    }

    [IntegrationFact]
    public async Task Missing_course_or_file_is_not_found()
    {
        factory.Backend.Paid = true;
        await AssertProblem(HttpStatusCode.NotFound, "COURSE_NOT_FOUND", await Download(TestUser.Student(), Guid.NewGuid()));
        var course = await CourseWithEbook(hasFile: false);
        await AssertProblem(HttpStatusCode.NotFound, "EBOOK_NOT_FOUND", await Download(TestUser.Student(), course.Id));

        course = await CourseWithEbook();
        factory.Backend.DirectusStatus = HttpStatusCode.NotFound;
        await AssertProblem(HttpStatusCode.NotFound, "EBOOK_NOT_FOUND", await Download(TestUser.Student(), course.Id), course);
    }

    [IntegrationTheory]
    [InlineData(HttpStatusCode.InternalServerError, 503, "ACCESS_CHECK_UNAVAILABLE")]
    [InlineData(HttpStatusCode.Unauthorized, 401, "UNAUTHORIZED")]
    public async Task Failed_payment_check_never_gives_the_file(HttpStatusCode payments, int status, string code)
    {
        var course = await CourseWithEbook();
        (factory.Backend.Paid, factory.Backend.PaymentsStatus) = (true, payments);

        await AssertProblem((HttpStatusCode)status, code, await Download(TestUser.Student(), course.Id), course);
    }

    [IntegrationFact]
    public async Task Unreachable_services_mean_try_again_later()
    {
        var course = await CourseWithEbook();
        factory.Backend.Down = true;
        await AssertProblem(HttpStatusCode.ServiceUnavailable, "ACCESS_CHECK_UNAVAILABLE", await Download(TestUser.Student(), course.Id), course);
        await AssertProblem(HttpStatusCode.ServiceUnavailable, "EBOOK_UNAVAILABLE", await Download(TestUser.Professor(), course.Id), course);
    }

    // Directus na nepoznat fajl bez prava vraca 403: to je greska podesavanja, ne kupca.
    [IntegrationTheory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Directus_errors_are_not_blamed_on_the_buyer(HttpStatusCode directus)
    {
        var course = await CourseWithEbook();
        factory.Backend.DirectusStatus = directus;

        await AssertProblem(HttpStatusCode.ServiceUnavailable, "EBOOK_UNAVAILABLE", await Download(TestUser.Admin(), course.Id), course);
    }

    // Bez tokena bi zahtev isao kao "Public" i radio samo ako je fajl javan.
    [IntegrationFact]
    public async Task Without_a_directus_token_nothing_is_requested()
    {
        var course = await CourseWithEbook();
        var options = factory.Services.GetRequiredService<IOptions<DirectusOptions>>().Value;
        options.Token = "";
        try
        {
            await AssertProblem(HttpStatusCode.ServiceUnavailable, "EBOOK_UNAVAILABLE", await Download(TestUser.Admin(), course.Id), course);
            Assert.Empty(factory.Backend.Requests);
        }
        finally
        {
            options.Token = FakeBackend.DirectusToken;
        }
    }
}
