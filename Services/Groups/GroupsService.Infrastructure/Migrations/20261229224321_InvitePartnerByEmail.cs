using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroupsService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvitePartnerByEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_partner_invitations_inviter_enrollment_id_invitee_user_id",
                table: "partner_invitations");

            migrationBuilder.AlterColumn<Guid>(
                name: "invitee_user_id",
                table: "partner_invitations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "invitee_email",
                table: "partner_invitations",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_partner_invitations_inviter_enrollment_id_invitee_email",
                table: "partner_invitations",
                columns: new[] { "inviter_enrollment_id", "invitee_email" });

            // Stari pozivi na cekanju nemaju mejl, pa na njih vise niko ne moze da odgovori.
            migrationBuilder.Sql("UPDATE partner_invitations SET status = 'Expired' WHERE status = 'Pending';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_partner_invitations_inviter_enrollment_id_invitee_email",
                table: "partner_invitations");

            migrationBuilder.DropColumn(
                name: "invitee_email",
                table: "partner_invitations");

            migrationBuilder.AlterColumn<Guid>(
                name: "invitee_user_id",
                table: "partner_invitations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_partner_invitations_inviter_enrollment_id_invitee_user_id",
                table: "partner_invitations",
                columns: new[] { "inviter_enrollment_id", "invitee_user_id" });
        }
    }
}
