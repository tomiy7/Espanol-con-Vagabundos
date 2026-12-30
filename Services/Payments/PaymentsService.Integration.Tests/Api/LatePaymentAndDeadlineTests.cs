using System.Net;
using System.Reflection;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Commands;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Enums;
using PaymentsService.Domain.Exceptions;
using PaymentsService.Domain.Plans;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Api;

// Novac stigne po uplatnici koja je vec zamenjena: ucenik nikad ne duguje vise od cene kursa.
// Rok koji je osoblje dogovorilo i rok koji je ucenik vec dobio ostaju kad se pomeri prvi cas.
public class LatePaymentAndDeadlineTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    private readonly TestUser _professor = TestUser.Professor();

    private async Task<(TestUser Student, GroupConfirmed Group)> Issued(string plan)
    {
        var student = TestUser.Student();
        var confirmed = Confirmed(Factory.Pricing.AddCourse(), "Group", FirstLesson, Member(student.Id, plan));
        await Publish(confirmed);
        await Eventually(() => PaymentsOf(student.Id).Count > 0, "slips are issued");
        return (student, confirmed);
    }

    private async Task Confirm(Guid id) => await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/payments/{id}/confirm"));

    private async Task ChangeKind(string kind) =>
        await AssertStatus(HttpStatusCode.NoContent, await Put(_professor, $"/payments/plans/{Plans().Single().Id}/kind", new { kind }));

    private decimal Sum(Guid userId, PaymentStatus status) =>
        PaymentsOf(userId).Where(p => p.Status == status).Sum(p => p.Amount.Amount);

    [IntegrationFact]
    public async Task Paying_the_replaced_slip_cancels_its_replacement()
    {
        var (student, _) = await Issued("Installments");
        var old = PaymentsOf(student.Id)[0].Id;
        await AssertStatus(HttpStatusCode.Created, await Post(_professor, $"/payments/{old}/reissue"));

        await Confirm(old);

        var pending = Assert.Single(PaymentsOf(student.Id), p => p.Status == PaymentStatus.Pending);
        Assert.Equal(2, pending.InstallmentNumber);
        Assert.Equal(Plans().Single().Total, Sum(student.Id, PaymentStatus.Completed) + Sum(student.Id, PaymentStatus.Pending));
        Assert.True(Plans().Single().NeedsReview);
    }

    [IntegrationFact]
    public async Task Paying_the_old_full_slip_cancels_both_installments()
    {
        var (student, _) = await Issued("Full");
        var old = PaymentsOf(student.Id)[0].Id;
        await ChangeKind("Installments");

        await Confirm(old);

        Assert.DoesNotContain(PaymentsOf(student.Id), p => p.Status == PaymentStatus.Pending);
    }

    [IntegrationTheory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Paying_one_old_installment_leaves_a_slip_for_the_rest(int paid)
    {
        var (student, _) = await Issued("Installments");
        var old = PaymentsOf(student.Id)[paid];
        await ChangeKind("Full");
        var total = Plans().Single().Total;

        await Confirm(old.Id);

        var rest = Assert.Single(PaymentsOf(student.Id), p => p.Status == PaymentStatus.Pending);
        Assert.Equal(total - old.Amount.Amount, rest.Amount.Amount);
        Assert.NotEqual(old.InstallmentNumber, rest.InstallmentNumber);

        // Ostatak je obicna rata: moze da se izda ponovo i da se plati.
        var reissued = await Post(_professor, $"/payments/{rest.Id}/reissue");
        await AssertStatus(HttpStatusCode.Created, reissued);
        await Confirm((await Json(reissued)).GetProperty("id").GetGuid());
        Assert.Equal(total, Sum(student.Id, PaymentStatus.Completed));
    }

    // Uplatnica koju je osoblje namerno ponistilo se ne vraca zbog kasne uplate druge rate.
    [IntegrationFact]
    public async Task Late_payment_does_not_bring_back_an_installment_cancelled_by_staff()
    {
        var (student, _) = await Issued("Installments");
        var payments = PaymentsOf(student.Id);
        await Post(_professor, $"/payments/{payments[1].Id}/cancel");
        await Post(_professor, $"/payments/{payments[0].Id}/reissue");

        await Confirm(payments[0].Id);

        Assert.DoesNotContain(PaymentsOf(student.Id), p => p.Status == PaymentStatus.Pending);
    }

    // Plan je vec na pregledu, pa se njegov red bez izricite izmene ne bi ni snimio.
    [IntegrationFact]
    public async Task Confirming_and_reissuing_the_same_cancelled_slip_at_once_never_bills_twice()
    {
        for (var round = 0; round < 8; round++)
        {
            await Factory.ResetAsync();
            var (student, _) = await Issued("Full");
            var old = PaymentsOf(student.Id)[0].Id;
            await Post(_professor, $"/payments/{old}/cancel");
            await Factory.ExecuteSqlAsync(
                "UPDATE payment_plans SET needs_review = true, review_reason = 'A cancelled payment slip was paid'");

            await Task.WhenAll(Post(_professor, $"/payments/{old}/confirm"), Post(_professor, $"/payments/{old}/reissue"));

            Assert.True(Sum(student.Id, PaymentStatus.Completed) + Sum(student.Id, PaymentStatus.Pending) <= Plans().Single().Total,
                $"round {round}: billed twice");
        }
    }

    // Isto, ali sigurno najgorim redosledom: potvrda se zavrsi izmedju dva citanja ponovnog izdavanja.
    [IntegrationFact]
    public async Task Slip_paid_while_it_is_being_reissued_is_not_issued_again()
    {
        var (student, _) = await Issued("Full");
        var old = PaymentsOf(student.Id)[0].Id;
        await AssertStatus(HttpStatusCode.NoContent, await Post(_professor, $"/payments/{old}/cancel"));

        using var scope = Factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var plans = DispatchProxy.Create<IPaymentPlanRepository, BeforePlanIsRead>();
        ((BeforePlanIsRead)(object)plans).Setup(services.GetRequiredService<IPaymentPlanRepository>(), () => Confirm(old));
        var handler = new ReissuePaymentHandler(
            services.GetRequiredService<IPaymentRepository>(), plans, services.GetRequiredService<IPlanPaymentQueries>(),
            services.GetRequiredService<IAuditTrail>(), services.GetRequiredService<IOptions<ScheduleRules>>());

        await Assert.ThrowsAsync<PaymentsDomainException>(() =>
            handler.Handle(new ReissuePaymentCommand(old, _professor.Id, null), CancellationToken.None));

        Assert.Equal(PaymentStatus.Completed, Assert.Single(PaymentsOf(student.Id)).Status);
    }

    public class BeforePlanIsRead : DispatchProxy
    {
        private IPaymentPlanRepository _inner = null!;
        private Func<Task> _before = null!;

        public void Setup(IPaymentPlanRepository inner, Func<Task> before) => (_inner, _before) = (inner, before);

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.Name == nameof(IPaymentPlanRepository.GetByIdAsync) ? Read((Guid)args![0]!) : method.Invoke(_inner, args);

        private async Task<PaymentPlan?> Read(Guid id)
        {
            await _before();
            return await _inner.GetByIdAsync(id);
        }
    }

    [IntegrationTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deadline_chosen_by_staff_survives_a_new_first_lesson_date(bool reissuedAgain)
    {
        var (student, group) = await Issued("Full");
        var dueAt = DateTime.UtcNow.Date.AddDays(60);
        var response = await Post(_professor, $"/payments/{PaymentsOf(student.Id)[0].Id}/reissue", new { dueAt });
        if (reissuedAgain)
            response = await Post(_professor, $"/payments/{(await Json(response)).GetProperty("id").GetGuid()}/reissue");
        await AssertStatus(HttpStatusCode.Created, response);

        await Publish(new FirstLessonRescheduled(group.GroupId, group.CourseId, FirstLesson, FirstLesson.AddDays(3), []));
        await Drain();

        Assert.Equal(dueAt, PaymentsOf(student.Id).Single(p => p.Status == PaymentStatus.Pending).DueAt);
    }

    // Na poslatoj uplatnici pise rok: podsetnik ne sme da stigne pre njega.
    [IntegrationFact]
    public async Task Deadline_on_a_sent_slip_moves_only_later()
    {
        var (student, group) = await Issued("Full");
        await Factory.ExecuteSqlAsync("UPDATE payments SET slip_sent_at = now()");
        var due = PaymentsOf(student.Id)[0].DueAt!.Value;

        await Publish(new FirstLessonRescheduled(group.GroupId, group.CourseId, FirstLesson, FirstLesson.AddDays(-10), []));
        await Drain();
        Assert.Equal(due, PaymentsOf(student.Id)[0].DueAt);

        await Publish(new FirstLessonRescheduled(group.GroupId, group.CourseId, FirstLesson, FirstLesson.AddDays(4), []));
        await Drain();
        Assert.Equal(due.AddDays(4), PaymentsOf(student.Id)[0].DueAt!.Value, TimeSpan.FromSeconds(1));
    }
}
