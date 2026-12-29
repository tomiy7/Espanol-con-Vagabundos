using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthService.API.Migrations
{
    /// <inheritdoc />
    public partial class HashRefreshTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refresh tokeni se cuvaju kao SHA-256 heš (hex, kao RefreshToken.HashOf). Postojeci se
            // hešuju ovde, pa prijavljeni korisnici ostaju prijavljeni. Heš ima tacno 64 znaka,
            // a stari tokeni (base64 od 64 bajta) 88, pa se nista ne hešuje dvaput.
            migrationBuilder.Sql(
                "UPDATE refresh_tokens SET token = encode(sha256(convert_to(trim(token), 'UTF8')), 'hex') " +
                "WHERE length(token) <> 64;");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Heš se ne moze vratiti u token: posle Down svi moraju ponovo da se prijave.
            migrationBuilder.Sql("UPDATE refresh_tokens SET revoked_at = now() WHERE revoked_at IS NULL;");

        }
    }
}
