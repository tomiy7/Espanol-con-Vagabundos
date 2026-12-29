using GroupsService.Infrastructure.Data;
using GroupsService.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GroupsService.Integration.Tests.Persistence;

public class InvitationMigrationTests(ApiFactory factory) : ApiTestBase(factory)
{
    // Stari poziv je isao po korisniku i nema mejl, pa na njega vise niko ne moze da odgovori:
    // migracija ga zatvara (pozivalac salje novi), a odgovoreni pozivi ostaju kakvi jesu.
    [IntegrationFact]
    public async Task Pending_invitations_without_an_email_expire_and_answered_ones_stay()
    {
        const string database = "groups_migration_test";
        var options = new DbContextOptionsBuilder<GroupDbContext>()
            .UseNpgsql(await Factory.CreateDatabaseAsync(database)).Options;
        try
        {
            await using var db = new GroupDbContext(options);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AddPaymentPlan");
            foreach (var status in new[] { "Pending", "Accepted", "Declined" })
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO partner_invitations (id, inviter_enrollment_id, inviter_user_id, course_id, invitee_user_id, " +
                    "status, attempt_number, token, expires_at, created_at) VALUES (gen_random_uuid(), gen_random_uuid(), " +
                    "gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), {0}, 1, {0}, now() + interval '3 days', now())", status);

            await migrator.MigrateAsync();

            var statuses = await db.PartnerInvitations.OrderBy(i => i.Token)
                .Select(i => i.Token + "=" + i.Status).ToListAsync();
            Assert.Equal(["Accepted=Accepted", "Declined=Declined", "Pending=Expired"], statuses);
        }
        finally
        {
            await Factory.DropDatabaseAsync(database);
        }
    }
}
