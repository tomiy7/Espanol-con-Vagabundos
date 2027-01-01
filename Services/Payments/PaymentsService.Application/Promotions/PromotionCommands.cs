using PaymentsService.Application.Interfaces;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.Application.Promotions;

// StartsAt prazno = odmah.
public sealed record CreatePromotionCommand(
    string Name, int Percent, Guid? CourseId, PriceType? Type, DateTime? StartsAt, DateTime EndsAt, Guid StaffUserId);

public sealed record EndPromotionCommand(Guid PromotionId, Guid StaffUserId);

public sealed record VoidPromotionCommand(Guid PromotionId, Guid StaffUserId);

public sealed record PromotionDto(
    Guid Id, string Name, int Percent, Guid? CourseId, PriceType? Type, DateTime StartsAt, DateTime EndsAt,
    DateTime? EndedAt, PromotionStatus Status, Guid CreatedByUserId, DateTime CreatedAt)
{
    public static PromotionDto From(Promotion p, DateTime now) => new(
        p.Id, p.Name, p.Percent, p.CourseId, p.Type, p.StartsAt, p.EndsAt, p.EndedAt, p.StatusAt(now), p.CreatedByUserId, p.CreatedAt);
}

// Osoblje unosi, prekida i ponistava akcije. Izdate uplatnice se ne menjaju.
public sealed class PromotionCommands(IPromotionRepository promotions, ICoursePricing pricing, IAuditTrail audit)
{
    public async Task<PromotionDto> Handle(CreatePromotionCommand command, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var promotion = Promotion.Create(
            command.Name, command.Percent, command.CourseId, command.Type,
            UtcDates.AsUtc(command.StartsAt) ?? now, UtcDates.AsUtc(command.EndsAt), command.StaffUserId, now);

        // Pogresan kurs bi znacio akciju koja nikad ne vazi.
        if (command.CourseId is { } courseId && await pricing.GetAsync(courseId, cancellationToken) is null)
            throw NotFoundException.Course();

        promotions.Add(promotion);
        audit.Add(command.StaffUserId, "CreatePromotion", "Promotion", promotion.Id,
            $"percent={promotion.Percent}, from={promotion.StartsAt:O}, to={promotion.EndsAt:O}, " +
            $"course={promotion.CourseId?.ToString() ?? "all"}, type={promotion.Type?.ToString() ?? "all"}");
        await promotions.SaveChangesAsync(cancellationToken);
        return PromotionDto.From(promotion, now);
    }

    public async Task Handle(EndPromotionCommand command, CancellationToken cancellationToken)
    {
        var promotion = await promotions.GetByIdAsync(command.PromotionId, cancellationToken) ?? throw NotFoundException.Promotion();
        promotion.End(DateTime.UtcNow);
        audit.Add(command.StaffUserId, "EndPromotion", "Promotion", promotion.Id);
        await promotions.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(VoidPromotionCommand command, CancellationToken cancellationToken)
    {
        var promotion = await promotions.GetByIdAsync(command.PromotionId, cancellationToken) ?? throw NotFoundException.Promotion();
        promotion.Void(DateTime.UtcNow);
        audit.Add(command.StaffUserId, "VoidPromotion", "Promotion", promotion.Id);
        await promotions.SaveChangesAsync(cancellationToken);
    }
}
