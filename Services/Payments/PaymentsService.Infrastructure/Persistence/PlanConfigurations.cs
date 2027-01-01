using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentsService.Domain.Plans;

namespace PaymentsService.Infrastructure.Persistence;

public static class ConcurrencyTokens
{
    // Shadow property koje Npgsql mapira na sistemsku kolonu xmin (optimisticka konkurentnost).
    public const string RowVersion = "RowVersion";
}

public class PaymentPlanConfiguration : IEntityTypeConfiguration<PaymentPlan>
{
    public void Configure(EntityTypeBuilder<PaymentPlan> builder)
    {
        builder.ToTable("payment_plans");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");

        // Polja za audit iz zajednicke osnove se ne koriste za planove.
        builder.Ignore(p => p.CreatedBy);
        builder.Ignore(p => p.CreatedDate);
        builder.Ignore(p => p.LastModifiedBy);
        builder.Ignore(p => p.LastModifiedDate);

        builder.Property(p => p.EnrollmentId).HasColumnName("enrollment_id").IsRequired();
        builder.Property(p => p.GroupId).HasColumnName("group_id").IsRequired();
        builder.Property(p => p.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(p => p.CourseId).HasColumnName("course_id").IsRequired();
        builder.Property(p => p.EnrollmentType).HasColumnName("enrollment_type").HasMaxLength(20).IsRequired();
        builder.Property(p => p.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Currency).HasColumnName("currency").HasMaxLength(3);
        builder.Property(p => p.ListPrice).HasColumnName("list_price").HasColumnType("decimal(10,2)");
        builder.Property(p => p.Discount).HasColumnName("discount").HasColumnType("decimal(10,2)").IsRequired();
        builder.Property(p => p.Total).HasColumnName("total").HasColumnType("decimal(10,2)");
        builder.Property(p => p.NeedsReview).HasColumnName("needs_review").IsRequired();
        builder.Property(p => p.ReviewReason).HasColumnName("review_reason").HasMaxLength(200);
        builder.Property(p => p.ReviewResolvedByUserId).HasColumnName("review_resolved_by_user_id");
        builder.Property(p => p.ReviewResolution).HasColumnName("review_resolution").HasMaxLength(1000);
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(p => p.EnrolledAt).HasColumnName("enrolled_at");
        builder.Ignore(p => p.PromotionAt);
        builder.Property(p => p.IssuedAt).HasColumnName("issued_at");
        builder.Property(p => p.CancelledAt).HasColumnName("cancelled_at");

        // Jedan plan po (upis, grupa): ponovljena poruka ne pravi drugi set uplatnica.
        builder.HasIndex(p => new { p.EnrollmentId, p.GroupId }).IsUnique();
        builder.HasIndex(p => p.GroupId);
        builder.HasIndex(p => new { p.Status, p.CreatedAt });
        builder.HasIndex(p => p.UserId);

        builder.Property<uint>(ConcurrencyTokens.RowVersion).IsRowVersion();
    }
}

public class GroupScheduleConfiguration : IEntityTypeConfiguration<GroupSchedule>
{
    public void Configure(EntityTypeBuilder<GroupSchedule> builder)
    {
        builder.ToTable("group_schedules");
        builder.HasKey(s => s.GroupId);
        builder.Property(s => s.GroupId).HasColumnName("group_id").ValueGeneratedNever();
        builder.Property(s => s.CourseId).HasColumnName("course_id").IsRequired();
        builder.Property(s => s.FirstLessonAt).HasColumnName("first_lesson_at").IsRequired();
        builder.Property(s => s.AsOf).HasColumnName("as_of").IsRequired();

        builder.Property<uint>(ConcurrencyTokens.RowVersion).IsRowVersion();
    }
}
