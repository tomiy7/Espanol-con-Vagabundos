using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentsService.Domain.Promotions;

namespace PaymentsService.Infrastructure.Persistence;

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(Promotion.MaxNameLength).IsRequired();
        builder.Property(p => p.Percent).HasColumnName("percent").IsRequired();
        builder.Property(p => p.CourseId).HasColumnName("course_id");
        builder.Property(p => p.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.StartsAt).HasColumnName("starts_at").IsRequired();
        builder.Property(p => p.EndsAt).HasColumnName("ends_at").IsRequired();
        builder.Property(p => p.EndedAt).HasColumnName("ended_at");
        builder.Property(p => p.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
    }
}
