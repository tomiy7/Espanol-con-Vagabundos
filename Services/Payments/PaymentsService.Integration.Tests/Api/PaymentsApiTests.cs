using System.Net;
using System.Text.Json;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Prava pristupa i pravila API-ja: ucenik vidi i menja samo svoje, osoblje potvrdjuje,
// iznos uvek dolazi sa servera.
public class PaymentsApiTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private async Task<(TestUser Student, Guid PlanId, List<Guid> PaymentIds, Guid CourseId)> IssuedPlan(string plan = "Installments")
    {
        var course = Factory.Pricing.AddCourse();
        var student = TestUser.Student();
        await Publish(Confirmed(course, "Group", FirstLesson, Member(student.Id, plan)));
        await Eventually(() => Plans().Any(p => p.UserId == student.Id && p.Status == PlanStatus.Issued), "the plan is issued");
        return (student, Plans().Single(p => p.UserId == student.Id).Id,
            PaymentsOf(student.Id).Select(p => p.Id).ToList(), course);
    }

    // ---------- citanje ----------

    [IntegrationFact]
    public async Task Students_see_only_their_own_payments_and_plans()
    {
        var (student, planId, ids, _) = await IssuedPlan();
        var other = TestUser.Student();

        var mine = await Json(await Get(student, "/payments/my"));
        Assert.Equal(2, mine.GetArrayLength());
        Assert.All(mine.EnumerateArray(), p =>
        {
            Assert.Equal(planId, p.GetProperty("planId").GetGuid());
            Assert.False(p.GetProperty("isOverdue").GetBoolean());
            Assert.NotEqual(JsonValueKind.Null, p.GetProperty("dueAt").ValueKind);
        });
        Assert.Equal(0, (await Json(await Get(other, "/payments/my"))).GetArrayLength());

        var plans = await Json(await Get(student, "/payments/plans/mine"));
        Assert.Equal("Installments", Assert.Single(plans.EnumerateArray()).GetProperty("kind").GetString());

        await AssertStatus(HttpStatusCode.OK, await Get(student, $"/payments/{ids[0]}"));
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Get(other, $"/payments/{ids[0]}"));
        await AssertStatus(HttpStatusCode.OK, await Get(TestUser.Professor(), $"/payments/{ids[0]}"));
    }

    [IntegrationFact]
    public async Task Anonymous_requests_are_rejected_with_a_code()
    {
        await AssertProblem(HttpStatusCode.Unauthorized, "UNAUTHORIZED", await Get(null, "/payments/my"));
    }

    [IntegrationFact]
    public async Task Staff_plan_list_supports_filters_and_students_are_forbidden()
    {
        var (student, planId, _, courseId) = await IssuedPlan();

        await AssertStatus(HttpStatusCode.Forbidden, await Get(student, "/payments/plans"));

        var byCourse = await Json(await Get(TestUser.Professor(), $"/payments/plans?courseId={courseId}"));
        Assert.Equal(planId, Assert.Single(byCourse.EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(0, (await Json(await Get(TestUser.Admin(), $"/payments/plans?courseId={courseId}&needsReview=true"))).GetArrayLength());
        Assert.Equal(0, (await Json(await Get(TestUser.Admin(), $"/payments/plans?courseId={courseId}&overdue=true"))).GetArrayLength());
    }

    // ---------- potvrda i ponistavanje ----------

    [IntegrationFact]
    public async Task Professors_and_admins_confirm_payments_students_cannot()
    {
        var (student, _, ids, _) = await IssuedPlan();

        await AssertStatus(HttpStatusCode.Forbidden, await Post(student, $"/payments/{ids[0]}/confirm"));
        await AssertStatus(HttpStatusCode.NoContent, await Post(TestUser.Professor(), $"/payments/{ids[0]}/confirm"));
        await AssertStatus(HttpStatusCode.NoContent, await Post(TestUser.Admin(), $"/payments/{ids[1]}/confirm"));
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_CONFIRM", await Post(TestUser.Admin(), $"/payments/{ids[0]}/confirm"));
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Post(TestUser.Admin(), $"/payments/{Guid.NewGuid()}/confirm"));

        Assert.All(PaymentsOf(student.Id), p => Assert.Equal(PaymentStatus.Completed, p.Status));
    }

    [IntegrationFact]
    public async Task Students_cannot_cancel_course_slips_or_other_peoples_payments()
    {
        var (student, _, ids, _) = await IssuedPlan();

        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_CANCEL", await Post(student, $"/payments/{ids[0]}/cancel"));
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Post(TestUser.Student(), $"/payments/{ids[0]}/cancel"));
        await AssertStatus(HttpStatusCode.NoContent, await Post(TestUser.Professor(), $"/payments/{ids[0]}/cancel"));
    }

    // ---------- promena izbora ----------

    [IntegrationFact]
    public async Task Student_switches_to_full_payment_while_nothing_is_paid()
    {
        var (student, planId, oldIds, _) = await IssuedPlan("Installments");

        await AssertStatus(HttpStatusCode.NoContent, await Put(student, $"/payments/plans/{planId}/kind", new { kind = "Full" }));

        var payments = PaymentsOf(student.Id);
        Assert.All(payments.Where(p => oldIds.Contains(p.Id)), p => Assert.Equal(PaymentStatus.Cancelled, p.Status));
        var active = Assert.Single(payments, p => p.Status == PaymentStatus.Pending);
        Assert.Equal(8000m, active.Amount.Amount);
    }

    [IntegrationFact]
    public async Task Plan_cannot_change_after_a_payment_and_others_cannot_change_it()
    {
        var (student, planId, ids, _) = await IssuedPlan("Installments");

        await AssertProblem(HttpStatusCode.NotFound, "PLAN_NOT_FOUND",
            await Put(TestUser.Student(), $"/payments/plans/{planId}/kind", new { kind = "Full" }));

        await Post(TestUser.Admin(), $"/payments/{ids[0]}/confirm");
        await AssertProblem(HttpStatusCode.Conflict, "PLAN_HAS_PAYMENTS",
            await Put(student, $"/payments/plans/{planId}/kind", new { kind = "Full" }));
        await AssertStatus(HttpStatusCode.BadRequest, await Put(student, $"/payments/plans/{planId}/kind", new { kind = "Weekly" }));
    }

    // ---------- pregled (povracaj ili prenos odlucuju profesori) ----------

    [IntegrationFact]
    public async Task Professor_records_the_decision_for_a_flagged_plan()
    {
        var (student, planId, ids, courseId) = await IssuedPlan();
        await Post(TestUser.Admin(), $"/payments/{ids[0]}/confirm");
        var enrollmentId = Plans().Single(p => p.Id == planId).EnrollmentId;
        await Publish(new Messaging.Contracts.EnrollmentCancelled(enrollmentId, student.Id, courseId));
        await Eventually(() => Plans().Single(p => p.Id == planId).NeedsReview, "the plan is flagged");

        var flagged = await Json(await Get(TestUser.Professor(), $"/payments/plans?needsReview=true&courseId={courseId}"));
        Assert.Equal("Enrollment cancelled", Assert.Single(flagged.EnumerateArray()).GetProperty("reviewReason").GetString());

        await AssertStatus(HttpStatusCode.Forbidden, await Post(student, $"/payments/plans/{planId}/resolve-review", new { resolution = "x" }));
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_RESOLVE_REVIEW",
            await Post(TestUser.Professor(), $"/payments/plans/{planId}/resolve-review", new { resolution = " " }));
        await AssertStatus(HttpStatusCode.NoContent,
            await Post(TestUser.Professor(), $"/payments/plans/{planId}/resolve-review", new { resolution = "Prebaceno u grupu B" }));

        var plan = Plans().Single(p => p.Id == planId);
        Assert.False(plan.NeedsReview);
        Assert.Equal("Prebaceno u grupu B", plan.ReviewResolution);
    }

    // ---------- e-knjiga ----------

    [IntegrationFact]
    public async Task Ebook_price_comes_from_the_server_and_a_pending_slip_is_reused()
    {
        var course = Factory.Pricing.AddCourse(ebook: 1500);
        var student = TestUser.Student();

        var first = await Post(student, "/payments", new { courseId = course, productType = "Ebook", payerName = "Ana", amount = 1, currency = "EUR" });
        await AssertStatus(HttpStatusCode.Created, first);
        var body = await Json(first);
        Assert.Equal(1500m, body.GetProperty("amount").GetDecimal());
        Assert.Equal("RSD", body.GetProperty("currency").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("uplatnicaPdfBase64").GetString()));

        var again = await Post(student, "/payments", new { courseId = course, productType = "Ebook", payerName = "Ana" });
        await AssertStatus(HttpStatusCode.OK, again);
        Assert.Equal(body.GetProperty("paymentId").GetGuid(), (await Json(again)).GetProperty("paymentId").GetGuid());
        Assert.Single(PaymentsOf(student.Id));
    }

    [IntegrationFact]
    public async Task Ebook_rules_course_is_automatic_course_owners_already_have_it_and_unknown_courses_404()
    {
        var (student, _, _, courseId) = await IssuedPlan();
        var noEbook = Factory.Pricing.AddCourse(ebook: null);

        await AssertProblem(HttpStatusCode.BadRequest, "COURSE_PAYMENT_IS_AUTOMATIC",
            await Post(student, "/payments", new { courseId, productType = "Course", payerName = "Ana" }));
        await AssertProblem(HttpStatusCode.Conflict, "ALREADY_OWNED",
            await Post(student, "/payments", new { courseId, productType = "Ebook", payerName = "Ana" }));
        await AssertProblem(HttpStatusCode.BadRequest, "INVALID_PAYMENT",
            await Post(TestUser.Student(), "/payments", new { courseId = noEbook, productType = "Ebook", payerName = "Ana" }));
        await AssertProblem(HttpStatusCode.NotFound, "COURSE_NOT_FOUND",
            await Post(TestUser.Student(), "/payments", new { courseId = Guid.NewGuid(), productType = "Ebook", payerName = "Ana" }));
    }

    [IntegrationFact]
    public async Task Health_reports_database_and_broker()
    {
        var response = await Get(null, "/health");

        await AssertStatus(HttpStatusCode.OK, response);
    }
}
