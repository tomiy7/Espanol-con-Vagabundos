using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PaymentsService.Infrastructure.Data;
using PaymentsService.Integration.Tests.Infrastructure;

namespace PaymentsService.Integration.Tests.Flows;

public class MailsMigrationTests(PaymentsFactory factory) : PaymentsTestBase(factory)
{
    // Pri pustanju ne krecu stari mejlovi, ali buduca druga rata mora da dobije svoj kad dodje vreme.
    [IntegrationFact]
    public async Task Old_payments_count_as_sent_but_a_future_second_installment_does_not()
    {
        const string database = "payments_migration_test";
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(await Factory.CreateDatabaseAsync(database)).Options;
        try
        {
            await using var db = new PaymentDbContext(options);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("PendingEbookUnique");
            foreach (var (name, number, days, status) in new[]
                     {
                         ("1-late", 1, -5, "Pending"), ("2-first", 1, 20, "Pending"), ("3-second-soon", 2, 5, "Pending"),
                         ("4-second-later", 2, 30, "Pending"), ("5-paid", 1, -5, "Completed")
                     })
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO payments (id, user_id, course_id, product_type, reference_number, status, created_at, amount, currency, installment_number, due_at, \"CreatedDate\", \"LastModifiedDate\") " +
                    "VALUES (gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'Course', {0}, {1}, now(), 4000, 'RSD', {2}, now() + make_interval(days => {3}), now(), now())",
                    name, status, number, days);

            await migrator.MigrateAsync();

            var marks = await db.Payments.AsNoTracking().OrderBy(p => p.ReferenceNumber).ToListAsync();
            Assert.Equal([(true, true), (true, false), (true, false), (false, false), (false, false)],
                marks.Select(p => (p.SlipSentAt != null, p.OverdueReminderSentAt != null)));
        }
        finally
        {
            await Factory.DropDatabaseAsync(database);
        }
    }
}
