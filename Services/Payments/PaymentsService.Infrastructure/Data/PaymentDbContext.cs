using Microsoft.EntityFrameworkCore;
using PaymentsService.Domain.Entities;
using PaymentsService.Infrastructure.Persistence;

namespace PaymentsService.Infrastructure.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }
    
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentsService.Domain.Plans.PaymentPlan> PaymentPlans => Set<PaymentsService.Domain.Plans.PaymentPlan>();
    public DbSet<PaymentsService.Domain.Plans.GroupSchedule> GroupSchedules => Set<PaymentsService.Domain.Plans.GroupSchedule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new PaymentConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentPlanConfiguration());
        modelBuilder.ApplyConfiguration(new GroupScheduleConfiguration());
    }
}