using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthService.API.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeEmailCase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nalozi koji se razlikuju samo po velikim/malim slovima ne mogu se automatski spojiti:
            // migracija staje sa spiskom, pa ih treba rucno razresiti (obrisati ili preimenovati jedan).
            migrationBuilder.Sql("""
                DO $$
                DECLARE duplicates text;
                BEGIN
                    SELECT string_agg(e, ', ') INTO duplicates
                    FROM (SELECT lower(trim(email)) AS e FROM users GROUP BY 1 HAVING count(*) > 1) d;
                    IF duplicates IS NOT NULL THEN
                        RAISE EXCEPTION 'Emails that differ only by case: %', duplicates;
                    END IF;

                    SELECT string_agg(u, ', ') INTO duplicates
                    FROM (SELECT lower(username) AS u FROM users GROUP BY 1 HAVING count(*) > 1) d;
                    IF duplicates IS NOT NULL THEN
                        RAISE EXCEPTION 'Usernames that differ only by case: %', duplicates;
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("UPDATE users SET email = lower(trim(email)) WHERE email <> lower(trim(email));");

            // Prijava trazi lower(username); indeks i sprecava "Ana" i "ana" kao dva naloga.
            migrationBuilder.Sql("CREATE UNIQUE INDEX \"IX_users_username_lower\" ON users (lower(username));");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_EmailLowercase",
                table: "users",
                sql: "email = lower(email)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Mejlovi ostaju malim slovima (originalna slova se ne cuvaju).
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_users_username_lower\";");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_EmailLowercase",
                table: "users");
        }
    }
}
