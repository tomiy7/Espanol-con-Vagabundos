using PaymentsService.Domain.Exceptions;

namespace PaymentsService.Domain.Promotions;

// Cena na koju se akcija odnosi: tip upisa ili e-knjiga.
public enum PriceType
{
    Individual,
    Pair,
    Group,
    Ebook
}

public enum PromotionStatus
{
    Scheduled,
    Active,
    Ended
}

// Akcija: procenat popusta u periodu, za jedan ili sve kurseve i za jednu ili sve vrste cena.
// Ne menja se posle unosa, samo se prekida: tako se uvek zna po kojoj je akciji izdata uplatnica.
public class Promotion
{
    public const int MaxNameLength = 100;
    public const int MaxPercent = 90;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public int Percent { get; private set; }

    // null = svi kursevi / sve vrste cena
    public Guid? CourseId { get; private set; }
    public PriceType? Type { get; private set; }

    public DateTime StartsAt { get; private set; }
    public DateTime EndsAt { get; private set; } // nije ukljucen
    public DateTime? EndedAt { get; private set; } // prekinuta pre kraja

    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Promotion() { }

    public static Promotion Create(
        string name, int percent, Guid? courseId, PriceType? type, DateTime startsAt, DateTime endsAt, Guid createdBy, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
            throw new PaymentsDomainException($"Promotion name is required and can have at most {MaxNameLength} characters.");

        if (percent is < 1 or > MaxPercent)
            throw new PaymentsDomainException($"Discount must be between 1 and {MaxPercent} percent.");

        if (courseId == Guid.Empty || (type is { } t && !Enum.IsDefined(t)))
            throw new PaymentsDomainException("Course or price type is not valid.");

        if (endsAt <= startsAt || endsAt <= now)
            throw new PaymentsDomainException("The end of the promotion must be in the future and after its start.");

        return new Promotion
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Percent = percent,
            CourseId = courseId,
            Type = type,
            StartsAt = startsAt,
            EndsAt = endsAt,
            CreatedByUserId = createdBy,
            CreatedAt = now
        };
    }

    public void End(DateTime now)
    {
        if (StatusAt(now) == PromotionStatus.Ended)
            throw new PaymentsDomainException("The promotion has already ended.");

        EndedAt = now;
    }

    // Pogresno uneta akcija: kao da nikad nije vazila, ni za one koji su se vec upisali. Moze i posle prekida.
    public void Void(DateTime now)
    {
        if (EndedAt <= StartsAt)
            throw new PaymentsDomainException("The promotion is already void.");

        EndedAt = now < StartsAt ? now : StartsAt;
    }

    public PromotionStatus StatusAt(DateTime at) =>
        at >= EndsAt || at >= EndedAt ? PromotionStatus.Ended
        : at < StartsAt ? PromotionStatus.Scheduled
        : PromotionStatus.Active;

    public bool AppliesTo(Guid courseId, PriceType type, DateTime at) =>
        StatusAt(at) == PromotionStatus.Active
        && (CourseId is null || CourseId == courseId)
        && (Type is null || Type == type);
}

// Cena sa popustom, u celim dinarima. Jedini obracun: isti za sajt, uplatnicu za kurs i e-knjigu.
public sealed record DiscountedPrice(decimal ListPrice, decimal Discount, Promotion? Promotion)
{
    public decimal Total => ListPrice - Discount;

    // Vazi najveci popust; akcije se ne sabiraju.
    public static DiscountedPrice Calculate(
        decimal price, Guid courseId, PriceType type, IEnumerable<Promotion> promotions, DateTime at)
    {
        var list = decimal.Round(price, 0, MidpointRounding.AwayFromZero);
        var best = promotions.Where(p => p.AppliesTo(courseId, type, at)).MaxBy(p => p.Percent);
        if (best is null)
            return new DiscountedPrice(list, 0, null);

        var discount = decimal.Round(list * best.Percent / 100m, 0, MidpointRounding.AwayFromZero);
        return new DiscountedPrice(list, Math.Clamp(discount, 0, Math.Max(0, list - 1)), best); // uvek ostaje bar 1 dinar
    }
}
