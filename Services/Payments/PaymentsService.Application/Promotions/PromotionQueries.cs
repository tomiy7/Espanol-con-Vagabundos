using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.Application.Promotions;

public sealed record GetQuoteQuery(Guid CourseId, PriceType Type);

// ListPrice i Total su null kad cena nije uneta (kurs ili e-knjiga nisu u prodaji u tom obliku).
public sealed record QuoteDto(
    Guid CourseId, PriceType Type, string Currency, decimal? ListPrice, decimal Discount, decimal? Total, QuotePromotionDto? Promotion);

public sealed record QuotePromotionDto(string Name, int Percent, DateTime EndsAt);

public sealed class PromotionQueries(IPromotionRepository promotions, ICoursePricing pricing)
{
    public async Task<List<PromotionDto>> GetAll(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return (await promotions.GetAllAsync(cancellationToken)).Select(p => PromotionDto.From(p, now)).ToList();
    }

    // Cena koju bi uplatnica imala da se izda sada.
    public async Task<QuoteDto> Quote(GetQuoteQuery query, CancellationToken cancellationToken)
    {
        var prices = await pricing.GetAsync(query.CourseId, cancellationToken) ?? throw NotFoundException.Course();
        if (prices.For(query.Type) is not > 0)
            return new QuoteDto(query.CourseId, query.Type, prices.Currency, null, 0, null, null);

        var price = DiscountedPrice.Calculate(prices.For(query.Type)!.Value, query.CourseId, query.Type,
            await promotions.GetAllAsync(cancellationToken), DateTime.UtcNow);
        return new QuoteDto(query.CourseId, query.Type, prices.Currency, price.ListPrice, price.Discount, price.Total,
            price.Promotion is { } p ? new QuotePromotionDto(p.Name, p.Percent, p.EndsAt) : null);
    }
}
