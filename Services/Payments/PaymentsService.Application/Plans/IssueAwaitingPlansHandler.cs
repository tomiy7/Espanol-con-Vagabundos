using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Plans;
using PaymentsService.Domain.Promotions;
using PaymentsService.Domain.ValueObjects;

namespace PaymentsService.Application.Plans;

public sealed record IssueResult(int Issued, int StillAwaitingPrice, bool PricingUnavailable, int Failed = 0);

// Izdaje uplate planovima koji cekaju cenu. Poziva ga pozadinski servis (odmah posle novog
// plana i periodicno). Cena nije uneta -> plan ceka dalje (vidi ga osoblje); Courses ne
// odgovara -> staje se do sledeceg pokusaja. Svaki plan se ucitava i snima posebno, pa
// greska jednog plana ne zaustavlja ostale, a svi planovi dolaze na red u svakom krugu.
// shortcut: jedan upit po planu u krugu; dovoljno do par hiljada planova koji cekaju cenu.
public sealed class IssueAwaitingPlansHandler
{
    private readonly IPaymentPlanRepository _plans;
    private readonly IGroupScheduleRepository _schedules;
    private readonly IPaymentRepository _payments;
    private readonly ICoursePricing _pricing;
    private readonly IPromotionRepository _promotions;
    private readonly ScheduleRules _rules;
    private readonly ILogger<IssueAwaitingPlansHandler> _logger;

    public IssueAwaitingPlansHandler(
        IPaymentPlanRepository plans,
        IGroupScheduleRepository schedules,
        IPaymentRepository payments,
        ICoursePricing pricing,
        IPromotionRepository promotions,
        IOptions<ScheduleRules> rules,
        ILogger<IssueAwaitingPlansHandler> logger)
    {
        _plans = plans;
        _schedules = schedules;
        _payments = payments;
        _pricing = pricing;
        _promotions = promotions;
        _rules = rules.Value;
        _logger = logger;
    }

    public async Task<IssueResult> Handle(CancellationToken cancellationToken)
    {
        var ids = await _plans.GetAwaitingPriceIdsAsync(cancellationToken);
        if (ids.Count == 0)
            return new IssueResult(0, 0, PricingUnavailable: false);

        var promotions = await _promotions.GetAllAsync(cancellationToken);
        var prices = new Dictionary<Guid, CoursePrices?>();
        var waitingReasons = new Dictionary<string, int>();
        var issued = 0;
        var failed = 0;

        foreach (var id in ids)
        {
            var plan = await _plans.GetByIdAsync(id);
            if (plan is not { Status: PlanStatus.AwaitingPrice })
                continue; // u medjuvremenu izdat ili otkazan

            if (!prices.TryGetValue(plan.CourseId, out var coursePrices))
            {
                try
                {
                    coursePrices = await _pricing.GetAsync(plan.CourseId, cancellationToken);
                }
                catch (CoursePricingUnavailableException e)
                {
                    _logger.LogWarning(e, "Courses pricing is unavailable; {Count} plan(s) keep waiting", ids.Count - issued);
                    return new IssueResult(issued, ids.Count - issued, PricingUnavailable: true, failed);
                }
                prices[plan.CourseId] = coursePrices;
            }

            var type = Enum.Parse<PriceType>(plan.EnrollmentType);
            var price = coursePrices?.For(type);
            var schedule = await _schedules.GetAsync(plan.GroupId, cancellationToken);
            var reason = schedule is null ? "no first lesson date"
                : price is not > 0 ? "course price is not set"
                : coursePrices!.Currency != Money.Rsd ? $"course currency {coursePrices.Currency} is not {Money.Rsd}"
                : null;
            if (reason is not null)
            {
                waitingReasons[reason] = waitingReasons.GetValueOrDefault(reason) + 1;
                continue;
            }

            try
            {
                // Akcija iz trenutka upisa: kasna potvrda grupe ili kasna cena ne oduzimaju popust.
                var final = DiscountedPrice.Calculate(price!.Value, plan.CourseId, type, promotions, plan.PromotionAt);
                foreach (var payment in plan.Issue(final.ListPrice, coursePrices!.Currency, schedule!.FirstLessonAt, _rules,
                             DateTime.UtcNow, final.Discount))
                    await _payments.AddAsync(payment);

                await _plans.SaveChangesAsync();
                issued++;
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                // Plan ostaje AwaitingPrice i pokusava se u sledecem krugu; ostali idu dalje.
                _plans.DiscardChanges();
                failed++;
                _logger.LogError(e, "Issuing plan {PlanId} failed; it will be retried", plan.Id);
            }
        }

        var waiting = waitingReasons.Values.Sum();
        if (issued > 0)
            _logger.LogInformation("Issued payments for {Count} plan(s)", issued);
        if (waiting > 0)
            _logger.LogInformation("{Count} plan(s) keep waiting: {Reasons}", waiting,
                string.Join(", ", waitingReasons.Select(r => $"{r.Value} x {r.Key}")));

        return new IssueResult(issued, waiting, PricingUnavailable: false, failed);
    }
}
