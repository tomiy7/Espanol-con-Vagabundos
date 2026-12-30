using System.Net;
using System.Text.Json;
using Messaging.Contracts;
using PaymentsService.Domain.Enums;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Ponovno izdavanje rate, zapis ko je sta uradio i spisak zakasnelih uplata.
public class ReissueAuditOverdueTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private readonly TestUser _professor = TestUser.Professor();

    private async Task<TestUser> Issued(string plan = "Installments", Guid? course = null)
    {
        var student = TestUser.Student();
        await Publish(Confirmed(course ?? Factory.Pricing.AddCourse(), "Group", FirstLesson, Member(student.Id, plan)));
        await Eventually(() => PaymentsOf(student.Id).Count > 0, "slips are issued");
        return student;
    }

    private Task<HttpResponseMessage> Reissue(Guid id, object? body = null, TestUser? user = null) =>
        Post(user ?? _professor, $"/payments/{id}/reissue", body);

    private static DateTime Truncated(DateTime at) => new(at.Ticks - at.Ticks % 10, DateTimeKind.Utc);

    [IntegrationFact]
    public async Task Pending_installment_is_replaced_with_the_same_amount_and_deadline()
    {
        var student = await Issued();
        var old = PaymentsOf(student.Id)[1];

        var response = await Reissue(old.Id);
        await AssertStatus(HttpStatusCode.Created, response);
        var id = (await Json(response)).GetProperty("id").GetGuid();

        var fresh = PaymentsOf(student.Id).Single(p => p.Id == id);
        Assert.Equal(PaymentStatus.Cancelled, PaymentsOf(student.Id).Single(p => p.Id == old.Id).Status);
        Assert.Equal((old.Amount.Amount, 2, old.DueAt, PaymentStatus.Pending, old.PlanId, old.EnrollmentId),
            (fresh.Amount.Amount, fresh.InstallmentNumber, fresh.DueAt, fresh.Status, fresh.PlanId, fresh.EnrollmentId));
        Assert.NotEqual(old.ReferenceNumber, fresh.ReferenceNumber);
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(old.Id)); // vec ima novu
    }

    [IntegrationFact]
    public async Task Cancelled_installment_can_be_issued_again_and_the_deadline_can_be_chosen()
    {
        var student = await Issued("Full");
        var old = PaymentsOf(student.Id)[0];
        await Post(_professor, $"/payments/{old.Id}/cancel");
        var dueAt = Truncated(DateTime.UtcNow.AddDays(10));

        await AssertStatus(HttpStatusCode.Created, await Reissue(old.Id, new { dueAt }, TestUser.Admin()));

        Assert.Equal(dueAt, PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending).DueAt);
    }

    [IntegrationFact]
    public async Task Deadline_without_a_time_zone_is_read_as_utc()
    {
        var student = await Issued("Full");
        var day = DateTime.UtcNow.Date.AddDays(10);

        await AssertStatus(HttpStatusCode.Created, await Reissue(PaymentsOf(student.Id)[0].Id, new { dueAt = day.ToString("yyyy-MM-dd") }));

        Assert.Equal(day, PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending).DueAt);
    }

    // Ponistena uplata se ne menja pri izdavanju, pa istovremene zahteve mora da zaustavi plan.
    [IntegrationFact]
    public async Task Parallel_requests_issue_only_one_new_slip()
    {
        var student = await Issued("Full");
        var old = PaymentsOf(student.Id)[0].Id;
        await Post(_professor, $"/payments/{old}/cancel");

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Reissue(old)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses, r => Assert.True((int)r.StatusCode < 500));
        Assert.Single(PaymentsOf(student.Id), p => p.Status == PaymentStatus.Pending);
    }

    [IntegrationFact]
    public async Task Overdue_installment_gets_at_least_three_days()
    {
        var student = await Issued("Full");
        await Factory.ExecuteSqlAsync("UPDATE payments SET due_at = now() - interval '5 days'");

        await AssertStatus(HttpStatusCode.Created, await Reissue(PaymentsOf(student.Id)[0].Id));

        Assert.Equal(DateTime.UtcNow.AddDays(3), PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending).DueAt!.Value,
            TimeSpan.FromMinutes(1));
    }

    [IntegrationFact]
    public async Task What_would_charge_the_student_twice_is_rejected()
    {
        var student = await Issued();
        var user = student;
        var (first, second) = (PaymentsOf(student.Id)[0], PaymentsOf(student.Id)[1]);
        var planId = Plans().Single().Id;

        await Post(_professor, $"/payments/{second.Id}/cancel");
        await Put(user, $"/payments/plans/{planId}/kind", new { kind = "Full" });
        // Plan je sada "odjednom": stare rate vise ne postoje.
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(second.Id));
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(first.Id));
        var full = PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending);
        await Post(_professor, $"/payments/{full.Id}/cancel");
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(second.Id));
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(first.Id)); // pola iznosa

        await AssertStatus(HttpStatusCode.Created, await Reissue(full.Id));
        var valid = PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending);
        await Post(_professor, $"/payments/{valid.Id}/confirm");
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(valid.Id));
        Assert.Equal(8000m, PaymentsOf(student.Id).Where(p => p.Status is PaymentStatus.Completed or PaymentStatus.Pending).Sum(p => p.Amount.Amount));
    }

    [IntegrationFact]
    public async Task Cancelled_plan_ebook_bad_deadline_and_students_are_rejected()
    {
        var course = Factory.Pricing.AddCourse();
        var student = await Issued("Full", course);
        var payment = PaymentsOf(student.Id)[0];
        foreach (var dueAt in new[] { DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddDays(400) })
            await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(payment.Id, new { dueAt }));
        Assert.Equal(HttpStatusCode.Forbidden, (await Reissue(payment.Id, user: student)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(null, $"/payments/{payment.Id}/reissue")).StatusCode);
        await AssertProblem(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND", await Reissue(Guid.NewGuid()));

        var buyer = TestUser.Student();
        var ebook = (await Json(await Post(buyer, "/payments", new { courseId = course, productType = "Ebook" }))).GetProperty("paymentId").GetGuid();
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(ebook));

        await Publish(new EnrollmentCancelled(payment.EnrollmentId!.Value, student.Id, course));
        await Eventually(() => PaymentsOf(student.Id)[0].Status == PaymentStatus.Cancelled, "the plan is cancelled");
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_REISSUE", await Reissue(payment.Id));
    }

    private async Task<List<JsonElement>> Audit(string query) =>
        (await Json(await Get(_professor, "/payments/audit?" + query))).EnumerateArray().ToList();

    [IntegrationFact]
    public async Task Every_change_is_recorded_with_the_person_who_made_it()
    {
        var student = await Issued();
        var planId = Plans().Single().Id;
        await Put(student, $"/payments/plans/{planId}/kind", new { kind = "Full" });
        var payment = PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending);
        var reissued = (await Json(await Reissue(payment.Id))).GetProperty("id").GetGuid();
        await Post(_professor, $"/payments/{reissued}/cancel");
        await Post(_professor, $"/payments/{reissued}/confirm"); // novac ipak stigao -> plan na pregled
        await Post(_professor, $"/payments/plans/{planId}/resolve-review", new { resolution = "Prenos" });
        await Post(_professor, $"/payments/{reissued}/confirm"); // odbijeno, bez zapisa

        Assert.Equal(["ResolveReview", "ConfirmPayment", "CancelPayment", "ReissuePayment"],
            (await Audit($"actorUserId={_professor.Id}")).Select(a => a.GetProperty("action").GetString()));
        var change = Assert.Single(await Audit($"actorUserId={student.Id}"));
        Assert.Equal(("ChangePlanKind", planId), (change.GetProperty("action").GetString(), change.GetProperty("entityId").GetGuid()));
        Assert.Equal(["ConfirmPayment", "CancelPayment"],
            (await Audit($"entityId={reissued}")).Select(a => a.GetProperty("action").GetString()));
        Assert.Contains(reissued.ToString(), Assert.Single(await Audit($"entityId={payment.Id}")).ToString());
        Assert.Single(await Audit($"actorUserId={_professor.Id}&take=1"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(student, "/payments/audit")).StatusCode);
    }

    [IntegrationFact]
    public async Task Overdue_list_shows_who_is_late_even_behind_hundreds_of_newer_plans()
    {
        var course = Factory.Pricing.AddCourse();
        var (late, later, onTime) = (await Issued("Full", course), await Issued("Full"), await Issued("Full", course));
        Factory.Users.Add(late.Id, "Ana Anić");
        await Factory.ExecuteSqlAsync($"UPDATE payments SET due_at = now() - interval '9 days 1 hour' WHERE user_id = '{late.Id}'");
        await Factory.ExecuteSqlAsync($"UPDATE payments SET due_at = now() - interval '1 hour' WHERE user_id = '{later.Id}'");
        await Factory.ExecuteSqlAsync($"""
            INSERT INTO payment_plans (id, enrollment_id, group_id, user_id, course_id, enrollment_type, kind, status, discount, needs_review, created_at)
            SELECT gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'Group', 'Full', 'Cancelled', 0, false, now() + interval '1 day'
            FROM generate_series(1, 600)
            """);

        var list = (await Json(await Get(_professor, "/payments/overdue"))).EnumerateArray().ToList();

        Assert.Equal([late.Id, later.Id], list.Select(p => p.GetProperty("userId").GetGuid()));
        Assert.Equal(("Ana Anić", "0641234567", 9, 8000m), (list[0].GetProperty("fullName").GetString(), list[0].GetProperty("phone").GetString(),
            list[0].GetProperty("daysOverdue").GetInt32(), list[0].GetProperty("amount").GetDecimal()));
        Assert.Equal(JsonValueKind.Null, list[1].GetProperty("email").ValueKind);
        var groupId = Plans().Single(p => p.UserId == late.Id).GroupId;
        foreach (var filter in new[] { $"courseId={course}", $"groupId={groupId}" })
            Assert.Equal(late.Id, Assert.Single((await Json(await Get(_professor, "/payments/overdue?" + filter))).EnumerateArray()).GetProperty("userId").GetGuid());
        Assert.Equal(new[] { late.Id, later.Id }.Order(), (await Json(await Get(_professor, "/payments/plans?overdue=true"))).EnumerateArray()
            .Select(p => p.GetProperty("userId").GetGuid()).Order());
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(onTime, "/payments/overdue")).StatusCode);
    }
}
