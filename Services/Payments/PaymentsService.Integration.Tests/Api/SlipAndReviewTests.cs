using System.Net;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Uplatnica (PDF), potvrda vec ponistene uplate i izdavac koji ne staje zbog jednog plana.
public class SlipAndReviewTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private async Task<(TestUser Student, Guid PlanId, List<Guid> PaymentIds)> IssuedPlan(string plan = "Installments")
    {
        var course = Factory.Pricing.AddCourse();
        var student = TestUser.Student();
        await Publish(Confirmed(course, "Group", FirstLesson, Member(student.Id, plan)));
        await Eventually(() => Plans().Any(p => p.UserId == student.Id && p.Status == PlanStatus.Issued), "the plan is issued");
        return (student, Plans().Single(p => p.UserId == student.Id).Id, PaymentsOf(student.Id).Select(p => p.Id).ToList());
    }

    [IntegrationFact]
    public async Task Owner_and_staff_download_the_slip_others_get_404_and_paid_slips_are_gone()
    {
        var (student, _, ids) = await IssuedPlan();

        var response = await Get(student, $"/payments/{ids[0]}/slip");
        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var pdf = await response.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

        // Primer uplatnice za rucni pregled (samo kad je putanja zadata).
        if (Environment.GetEnvironmentVariable("PAYMENTS_SLIP_SAMPLE") is { Length: > 0 } samplePath)
            await File.WriteAllBytesAsync(samplePath, pdf);

        await AssertStatus(HttpStatusCode.OK, await Get(TestUser.Professor(), $"/payments/{ids[0]}/slip"));
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Get(TestUser.Student(), $"/payments/{ids[0]}/slip"));

        await Post(TestUser.Admin(), $"/payments/{ids[0]}/confirm");
        await AssertProblem(HttpStatusCode.BadRequest, "NO_PAYMENT_SLIP", await Get(student, $"/payments/{ids[0]}/slip"));
    }

    [IntegrationFact]
    public async Task Money_for_a_slip_cancelled_with_the_enrollment_can_still_be_confirmed_and_the_plan_goes_to_review()
    {
        var (student, planId, ids) = await IssuedPlan("Full");
        var enrollmentId = Plans().Single(p => p.Id == planId).EnrollmentId;

        await Publish(new Messaging.Contracts.EnrollmentCancelled(enrollmentId, student.Id, Guid.NewGuid()));
        await Eventually(() => PaymentsOf(student.Id).Single().Status == PaymentStatus.Cancelled, "the slip is cancelled");
        Assert.False(Plans().Single(p => p.Id == planId).NeedsReview);

        // Izvod pokazuje da je uplata ipak stigla.
        await AssertStatus(HttpStatusCode.NoContent, await Post(TestUser.Professor(), $"/payments/{ids[0]}/confirm"));

        Assert.Equal(PaymentStatus.Completed, PaymentsOf(student.Id).Single().Status);
        var plan = Plans().Single(p => p.Id == planId);
        Assert.Equal(PlanStatus.Cancelled, plan.Status);
        Assert.True(plan.NeedsReview);
    }

    [IntegrationFact]
    public async Task One_plan_that_cannot_be_issued_does_not_stop_the_others()
    {
        // Cena 0,4 prolazi proveru (> 0), ali izdavanje baca izuzetak (zaokruzeno je 0 dinara).
        var brokenCourse = Guid.NewGuid();
        Factory.Pricing.Set(brokenCourse, 0.4m, 0.4m, 0.4m, 10);
        var eurCourse = Guid.NewGuid();
        Factory.Pricing.Set(eurCourse, 100, 100, 100, 10, currency: "EUR");
        var rsdCourse = Factory.Pricing.AddCourse(group: 8000);
        var blocked = Member();
        var eur = Member();
        var fine = Member();

        // Neispravni planovi su stariji, pa bi ranije zaustavili ceo krug.
        await Publish(Confirmed(brokenCourse, "Group", FirstLesson, blocked), Confirmed(eurCourse, "Group", FirstLesson, eur));
        await Drain();
        await Publish(Confirmed(rsdCourse, "Group", FirstLesson, fine));

        await Eventually(() => PaymentsOf(fine.UserId).Count == 1, "the RSD plan is issued");
        Assert.Equal(PlanStatus.AwaitingPrice, Plans().Single(p => p.UserId == blocked.UserId).Status);
        Assert.Equal(PlanStatus.AwaitingPrice, Plans().Single(p => p.UserId == eur.UserId).Status);
        Assert.Empty(PaymentsOf(blocked.UserId));
    }

    [IntegrationFact]
    public async Task Parallel_ebook_purchases_leave_one_unpaid_slip()
    {
        var course = Factory.Pricing.AddCourse(ebook: 1500);
        var student = TestUser.Student();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            Post(student, "/payments", new { courseId = course, productType = "Ebook" })));

        Assert.All(responses, r => Assert.Contains(r.StatusCode,
            new[] { HttpStatusCode.Created, HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Single(PaymentsOf(student.Id));
    }

    [IntegrationFact]
    public async Task Payer_name_and_review_note_have_length_limits()
    {
        var course = Factory.Pricing.AddCourse(ebook: 1500);

        await AssertStatus(HttpStatusCode.BadRequest, await Post(TestUser.Student(), "/payments",
            new { courseId = course, productType = "Ebook", payerName = new string('a', 71) }));
        await AssertStatus(HttpStatusCode.BadRequest, await Post(TestUser.Professor(),
            $"/payments/plans/{Guid.NewGuid()}/resolve-review", new { resolution = new string('x', 1001) }));
    }
}
