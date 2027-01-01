using System.Net;
using Messaging.Contracts;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Akcije: unos (osoblje), cena na sajtu, uplatnica za kurs i e-knjiga.
public class PromotionTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private static readonly TestUser Staff = TestUser.Professor();

    private static object Body(int percent = 20, Guid? courseId = null, string? type = null,
        DateTime? startsAt = null, DateTime? endsAt = null, string name = "Januarska akcija") =>
        new { name, percent, courseId, type, startsAt, endsAt = endsAt ?? DateTime.UtcNow.AddDays(5) };

    private async Task<Guid> Promote(int percent = 20, Guid? courseId = null, string? type = null,
        DateTime? startsAt = null, DateTime? endsAt = null)
    {
        var response = await Post(Staff, "/payments/promotions", Body(percent, courseId, type, startsAt, endsAt));
        await AssertStatus(HttpStatusCode.Created, response);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private async Task AssertQuote(Guid courseId, string type, decimal list, decimal discount)
    {
        var response = await Get(null, $"/pricing/quote?courseId={courseId}&type={type}");
        await AssertStatus(HttpStatusCode.OK, response);
        var quote = await Json(response);
        Assert.Equal(list, quote.GetProperty("listPrice").GetDecimal());
        Assert.Equal(discount, quote.GetProperty("discount").GetDecimal());
        Assert.Equal(list - discount, quote.GetProperty("total").GetDecimal());
    }

    private async Task<PaymentPlan> Issued(Guid courseId, string kind = "Full")
    {
        var member = Member(plan: kind);
        await Publish(Confirmed(courseId, "Group", FirstLesson, member));
        await Eventually(() => Plans().Any(p => p.UserId == member.UserId && p.Status == PlanStatus.Issued), "plan is issued");
        return Plans().Single(p => p.UserId == member.UserId);
    }

    [IntegrationFact]
    public async Task Quote_is_public_and_shows_the_old_and_the_new_price()
    {
        var course = Factory.Pricing.AddCourse();
        await AssertQuote(course, "Group", 8000, 0);

        await Promote(percent: 20);

        await AssertQuote(course, "Group", 8000, 1600);
        var promotion = (await Json(await Get(null, $"/pricing/quote?courseId={course}&type=Group"))).GetProperty("promotion");
        Assert.Equal("Januarska akcija", promotion.GetProperty("name").GetString());
        Assert.Equal(20, promotion.GetProperty("percent").GetInt32());
    }

    [IntegrationFact]
    public async Task Promotion_can_be_limited_to_a_course_a_price_type_and_dates()
    {
        var (course, other) = (Factory.Pricing.AddCourse(), Factory.Pricing.AddCourse());
        await Promote(10, course, "Pair");
        await Promote(50, startsAt: DateTime.UtcNow.AddDays(1));

        await AssertQuote(course, "Pair", 11000, 1100);
        await AssertQuote(course, "Group", 8000, 0);
        await AssertQuote(other, "Pair", 11000, 0);
    }

    [IntegrationFact]
    public async Task The_best_promotion_wins_and_they_do_not_add_up()
    {
        var course = Factory.Pricing.AddCourse();
        await Promote(10);
        await Promote(30, course);

        await AssertQuote(course, "Individual", 15000, 4500);
    }

    [IntegrationFact]
    public async Task Quote_tells_when_there_is_no_price_no_course_or_no_answer()
    {
        var course = Factory.Pricing.AddCourse(ebook: null);
        var quote = await Json(await Get(null, $"/pricing/quote?courseId={course}&type=Ebook"));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, quote.GetProperty("listPrice").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, quote.GetProperty("total").ValueKind);

        await AssertProblem(HttpStatusCode.NotFound, "COURSE_NOT_FOUND",
            await Get(null, $"/pricing/quote?courseId={Guid.NewGuid()}&type=Group"));
        await AssertProblem(HttpStatusCode.BadRequest, "VALIDATION_FAILED", await Get(null, $"/pricing/quote?courseId={course}"));
        Factory.Pricing.Unavailable = true;
        await AssertProblem(HttpStatusCode.ServiceUnavailable, "PRICING_UNAVAILABLE",
            await Get(null, $"/pricing/quote?courseId={course}&type=Group"));
    }

    [IntegrationFact]
    public async Task Course_slips_are_issued_with_the_discount_and_stay_locked()
    {
        var course = Factory.Pricing.AddCourse(group: 8001);
        var promotion = await Promote(15);

        var plan = await Issued(course);

        Assert.Equal((8001m, 1200m, 6801m), (plan.ListPrice, plan.Discount, plan.Total));
        Assert.Equal(6801, Assert.Single(PaymentsOf(plan.UserId)).Amount.Amount);

        // akcija je prekinuta, ali izdat iznos se ne menja ni kad se predje na rate
        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/end"));
        await AssertStatus(HttpStatusCode.NoContent, await Put(new TestUser(plan.UserId, "student"),
            $"/payments/plans/{plan.Id}/kind", new { kind = "Installments" }));
        Assert.Equal(6801, PaymentsOf(plan.UserId).Where(p => p.Status == PaymentStatus.Pending).Sum(p => p.Amount.Amount));
    }

    [IntegrationFact]
    public async Task Promotion_that_was_active_when_the_group_was_confirmed_counts_even_if_slips_come_later()
    {
        var course = Factory.Pricing.AddCourse(group: null);
        var promotion = await Promote(50);
        var member = Member();
        await Publish(Confirmed(course, "Group", FirstLesson, member));
        await Eventually(() => Plans().Any(p => p.UserId == member.UserId), "plan waits for the price");
        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/end"));

        Factory.Pricing.Set(course, 15000, 11000, 8000, 1500);

        await Eventually(() => Plans().Single(p => p.UserId == member.UserId).Status == PlanStatus.Issued, "plan is issued");
        Assert.Equal(4000, Plans().Single(p => p.UserId == member.UserId).Total);
    }

    // Pogresno uneta akcija: ko jos nema uplatnicu placa bez nje, a izdate uplatnice se ne menjaju.
    [IntegrationTheory]
    [InlineData(false)]
    [InlineData(true)] // vec prekinuta
    public async Task Voided_promotion_no_longer_counts_for_students_without_a_slip(bool endedFirst)
    {
        var course = Factory.Pricing.AddCourse();
        var waitingCourse = Factory.Pricing.AddCourse(group: null);
        var promotion = await Promote(50, startsAt: DateTime.UtcNow.AddHours(-3));
        var issued = await Issued(course);
        var waiting = Member() with { EnrolledAt = DateTime.UtcNow.AddHours(-1) };
        await Publish(Confirmed(waitingCourse, "Group", FirstLesson, waiting));
        await Eventually(() => Plans().Any(p => p.UserId == waiting.UserId), "plan waits for the price");
        if (endedFirst)
            await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/end"));

        await AssertStatus(HttpStatusCode.Forbidden, await Post(TestUser.Student(), $"/payments/promotions/{promotion}/void"));
        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/void"));

        Factory.Pricing.Set(waitingCourse, 15000, 11000, 8000, 1500);
        await Eventually(() => Plans().Single(p => p.UserId == waiting.UserId).Status == PlanStatus.Issued, "plan is issued");
        Assert.Equal(8000, Plans().Single(p => p.UserId == waiting.UserId).Total);
        Assert.Equal(4000, Plans().Single(p => p.UserId == issued.UserId).Total);
        await AssertQuote(course, "Group", 8000, 0);
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_END_PROMOTION", await Post(Staff, $"/payments/promotions/{promotion}/void"));
        await AssertStatus(HttpStatusCode.NotFound, await Post(Staff, $"/payments/promotions/{Guid.NewGuid()}/void"));
        Assert.Equal("VoidPromotion", (await Json(await Get(Staff, $"/payments/audit?entityId={promotion}")))[0].GetProperty("action").GetString());
    }

    [IntegrationFact]
    public async Task Voided_scheduled_promotion_never_starts()
    {
        var promotion = await Promote(50, startsAt: DateTime.UtcNow.AddDays(1));

        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/void"));

        var all = await Json(await Get(Staff, "/payments/promotions"));
        Assert.Equal("Ended", all.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == promotion).GetProperty("status").GetString());
    }

    // Ucenik placa po akciji koju je video kad se upisao, kad god da je grupa potvrdjena.
    [IntegrationTheory]
    [InlineData(-60, true, 4000)] // upis tokom akcije, a potvrda posle nje
    [InlineData(-240, false, 8000)] // upis pre akcije, a potvrda tokom nje
    public async Task Promotion_follows_the_day_of_enrollment(int enrolledMinutes, bool endedBeforeConfirmation, decimal total)
    {
        var now = DateTime.UtcNow;
        var course = Factory.Pricing.AddCourse();
        var promotion = await Promote(50, startsAt: now.AddHours(-3));
        if (endedBeforeConfirmation)
            await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/end"));

        var member = Member() with { EnrolledAt = now.AddMinutes(enrolledMinutes) };
        var moved = Member() with { EnrolledAt = member.EnrolledAt }; // plan nastaje tek premestanjem u potvrdjenu grupu
        var group = Confirmed(course, "Group", FirstLesson, member);
        await Publish(group, new MemberMoved(moved.EnrollmentId, moved.UserId, course, Guid.NewGuid(), group.GroupId, "Full", FirstLesson, [])
            { EnrolledAt = moved.EnrolledAt });

        await Eventually(() => Plans().Count(p => p.CourseId == course && p.Status == PlanStatus.Issued) == 2, "plans are issued");
        Assert.All(Plans().Where(p => p.CourseId == course), p => Assert.Equal(total, p.Total));
    }

    // Poruka bez vremena upisa (starija verzija Groups-a) racuna se po trenutku potvrde, ne kad je stigla.
    [IntegrationTheory]
    [InlineData(-60, 4000)] // potvrdjena tokom akcije
    [InlineData(-240, 8000)] // potvrdjena pre akcije
    public async Task Late_message_uses_the_moment_of_confirmation(int confirmedMinutes, decimal total)
    {
        var now = DateTime.UtcNow;
        var course = Factory.Pricing.AddCourse();
        var promotion = await Promote(50, startsAt: now.AddHours(-3));
        if (total < 8000)
            await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{promotion}/end"));

        var member = Member();
        await Publish(Confirmed(course, "Group", FirstLesson, member) with { OccurredAt = now.AddMinutes(confirmedMinutes) });

        await Eventually(() => Plans().Any(p => p.UserId == member.UserId && p.Status == PlanStatus.Issued), "plan is issued");
        Assert.Equal(total, Plans().Single(p => p.UserId == member.UserId).Total);
    }

    [IntegrationFact]
    public async Task Ebook_is_sold_with_the_discount()
    {
        var course = Factory.Pricing.AddCourse();
        await Promote(10, type: "Ebook");
        await AssertQuote(course, "Ebook", 1500, 150);

        var response = await Post(TestUser.Student(), "/payments", new { courseId = course, productType = "Ebook", payerName = "Ana" });

        await AssertStatus(HttpStatusCode.Created, response);
        Assert.Equal(1350, (await Json(response)).GetProperty("amount").GetDecimal());
    }

    [IntegrationFact]
    public async Task Ended_promotion_no_longer_counts_and_everything_is_audited()
    {
        var course = Factory.Pricing.AddCourse();
        var id = await Promote();

        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/promotions/{id}/end"));

        await AssertQuote(course, "Group", 8000, 0);
        await AssertProblem(HttpStatusCode.BadRequest, "CANNOT_END_PROMOTION", await Post(Staff, $"/payments/promotions/{id}/end"));
        await AssertProblem(HttpStatusCode.NotFound, "PROMOTION_NOT_FOUND", await Post(Staff, $"/payments/promotions/{Guid.NewGuid()}/end"));
        var row = Assert.Single((await Json(await Get(Staff, "/payments/promotions"))).EnumerateArray());
        Assert.Equal("Ended", row.GetProperty("status").GetString());
        var actions = (await Json(await Get(Staff, $"/payments/audit?entityId={id}"))).EnumerateArray()
            .Select(a => a.GetProperty("action").GetString());
        Assert.Equal(["EndPromotion", "CreatePromotion"], actions);
    }

    [IntegrationFact]
    public async Task Only_staff_manages_promotions()
    {
        var student = TestUser.Student();
        await AssertStatus(HttpStatusCode.Forbidden, await Post(student, "/payments/promotions", Body()));
        await AssertStatus(HttpStatusCode.Forbidden, await Get(student, "/payments/promotions"));
        await AssertStatus(HttpStatusCode.Forbidden, await Post(student, $"/payments/promotions/{Guid.NewGuid()}/end"));
        await AssertStatus(HttpStatusCode.Unauthorized, await Post(null, "/payments/promotions", Body()));
    }

    [IntegrationFact]
    public async Task Wrong_promotions_are_rejected()
    {
        var now = DateTime.UtcNow;
        foreach (var body in new[]
                 {
                     Body(percent: 0), Body(percent: 91), Body(name: " "), Body(name: new string('a', 101)),
                     Body(endsAt: now.AddDays(-1)), Body(startsAt: now.AddDays(3), endsAt: now.AddDays(2))
                 })
            await AssertStatus(HttpStatusCode.BadRequest, await Post(Staff, "/payments/promotions", body));

        await AssertStatus(HttpStatusCode.BadRequest, await Post(Staff, "/payments/promotions",
            new { name = "A", percent = 10, type = "Nesto", endsAt = now.AddDays(1) }));
        await AssertStatus(HttpStatusCode.BadRequest, await Post(Staff, "/payments/promotions", new { name = "A", percent = 10 }));
        await AssertProblem(HttpStatusCode.NotFound, "COURSE_NOT_FOUND",
            await Post(Staff, "/payments/promotions", Body(courseId: Guid.NewGuid())));
    }

    // Datum bez vremena i zone (iz polja za datum) je ponoc UTC.
    [IntegrationFact]
    public async Task Plain_dates_are_accepted()
    {
        var end = DateTime.UtcNow.Date.AddDays(4);
        var response = await Post(Staff, "/payments/promotions",
            new { name = "A", percent = 10, startsAt = $"{DateTime.UtcNow:yyyy-MM-dd}", endsAt = $"{end:yyyy-MM-dd}" });

        await AssertStatus(HttpStatusCode.Created, response);
        Assert.Equal(end, (await Json(response)).GetProperty("endsAt").GetDateTime().ToUniversalTime());
    }

    // Ucenik je platio po staroj uplatnici, a u medjuvremenu napravio novu: ne sme da plati dvaput.
    [IntegrationFact]
    public async Task Paying_a_cancelled_ebook_slip_cancels_the_new_one()
    {
        var course = Factory.Pricing.AddCourse();
        var otherCourse = Factory.Pricing.AddCourse();
        var buyer = TestUser.Student();
        var otherBuyer = TestUser.Student();
        async Task<Guid> Buy(TestUser user, Guid courseId) =>
            (await Json(await Post(user, "/payments", new { courseId, productType = "Ebook", payerName = "Ana" })))
            .GetProperty("paymentId").GetGuid();

        var old = await Buy(buyer, course);
        await AssertStatus(HttpStatusCode.NoContent, await Post(buyer, $"/payments/{old}/cancel"));
        var replacement = await Buy(buyer, course);
        var otherBook = await Buy(buyer, otherCourse);
        var otherPerson = await Buy(otherBuyer, course);

        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/{old}/confirm"));

        PaymentStatus Status(TestUser user, Guid id) => PaymentsOf(user.Id).Single(p => p.Id == id).Status;
        Assert.Equal(PaymentStatus.Completed, Status(buyer, old));
        Assert.Equal(PaymentStatus.Cancelled, Status(buyer, replacement));
        Assert.Equal(PaymentStatus.Pending, Status(buyer, otherBook));
        Assert.Equal(PaymentStatus.Pending, Status(otherBuyer, otherPerson));
    }

    [IntegrationFact]
    public async Task Ebook_access_follows_the_payment()
    {
        var course = Factory.Pricing.AddCourse();
        async Task<bool> Access(Guid user) =>
            (await Json(await Get(new TestUser(user, "student"), $"/payments/ebook-access?courseId={course}"))).GetProperty("hasAccess").GetBoolean();

        // kupac e-knjige: tek kad osoblje potvrdi uplatu
        var buyer = TestUser.Student();
        Assert.False(await Access(buyer.Id));
        var payment = (await Json(await Post(buyer, "/payments", new { courseId = course, productType = "Ebook", payerName = "Ana" })))
            .GetProperty("paymentId").GetGuid();
        Assert.False(await Access(buyer.Id));
        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/{payment}/confirm"));
        Assert.True(await Access(buyer.Id));

        // polaznik: posle prve placene rate, dok plan nije otkazan
        var plan = await Issued(course, "Installments");
        Assert.False(await Access(plan.UserId));
        await AssertStatus(HttpStatusCode.NoContent, await Post(Staff, $"/payments/{PaymentsOf(plan.UserId)[0].Id}/confirm"));
        Assert.True(await Access(plan.UserId));
        Assert.False((await Json(await Get(new TestUser(plan.UserId, "student"),
            $"/payments/ebook-access?courseId={Guid.NewGuid()}"))).GetProperty("hasAccess").GetBoolean());

        await Publish(new EnrollmentCancelled(plan.EnrollmentId, plan.UserId, course));
        await Eventually(() => Plans().Single(p => p.Id == plan.Id).Status == PlanStatus.Cancelled, "plan is cancelled");
        Assert.False(await Access(plan.UserId));

        await AssertStatus(HttpStatusCode.Unauthorized, await Get(null, $"/payments/ebook-access?courseId={course}"));
    }
}
