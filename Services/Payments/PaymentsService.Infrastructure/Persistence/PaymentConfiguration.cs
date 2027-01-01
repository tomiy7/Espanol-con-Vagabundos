using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentsService.Domain.Entities;

namespace PaymentsService.Infrastructure.Persistence;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(p => p.CourseId).HasColumnName("course_id");
        
        builder.Property(p => p.ProductType)
            .HasColumnName("product_type")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(p => p.ReferenceNumber)
            .HasColumnName("reference_number")
            .HasMaxLength(50)
            .IsRequired();

        builder.HasIndex(p => p.ReferenceNumber).IsUnique();

        builder.Property(p => p.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(p => p.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(p => p.ConfirmedByUserId).HasColumnName("confirmed_by_user_id");

        // Rate kursa (null za e-knjigu i stare redove).
        builder.Property(p => p.PlanId).HasColumnName("plan_id");
        builder.Property(p => p.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(p => p.InstallmentNumber).HasColumnName("installment_number");
        builder.Property(p => p.DueAt).HasColumnName("due_at");
        builder.Property(p => p.DueAtFixed).HasColumnName("due_at_fixed").HasDefaultValue(false).IsRequired();
        builder.Property(p => p.SlipSentAt).HasColumnName("slip_sent_at");
        builder.Property(p => p.OverdueReminderSentAt).HasColumnName("overdue_reminder_sent_at");
        builder.HasIndex(p => p.PlanId);
        builder.HasIndex(p => p.UserId);
        // Najvise jedna neplacena uplata za istu e-knjigu po korisniku (i kod istovremenih zahteva).
        builder.HasIndex(p => new { p.UserId, p.CourseId })
            .IsUnique()
            .HasFilter("product_type = 'Ebook' AND status = 'Pending'")
            .HasDatabaseName("ux_payments_pending_ebook");
        builder.HasOne<PaymentsService.Domain.Plans.PaymentPlan>().WithMany().HasForeignKey(p => p.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property<uint>(ConcurrencyTokens.RowVersion).IsRowVersion();
        
        builder.OwnsOne(p => p.Amount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("amount")
                .HasColumnType("decimal(10,2)")
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.Navigation(p => p.Amount).IsRequired();
    }
}