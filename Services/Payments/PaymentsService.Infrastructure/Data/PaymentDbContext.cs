using Microsoft.EntityFrameworkCore;
using PaymentsService.Domain.Entities;
using PaymentsService.Infrastructure.Outbox;
using PaymentsService.Infrastructure.Persistence;

namespace PaymentsService.Infrastructure.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }
    
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentsService.Domain.Plans.PaymentPlan> PaymentPlans => Set<PaymentsService.Domain.Plans.PaymentPlan>();
    public DbSet<PaymentsService.Domain.Plans.GroupSchedule> GroupSchedules => Set<PaymentsService.Domain.Plans.GroupSchedule>();
    public DbSet<PaymentsService.Domain.Promotions.Promotion> Promotions => Set<PaymentsService.Domain.Promotions.Promotion>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new PaymentConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentPlanConfiguration());
        modelBuilder.ApplyConfiguration(new GroupScheduleConfiguration());
        modelBuilder.ApplyConfiguration(new PromotionConfiguration());
        modelBuilder.ApplyConfiguration(new AuditEntryConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}