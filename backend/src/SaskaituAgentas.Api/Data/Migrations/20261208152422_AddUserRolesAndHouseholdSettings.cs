using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserRolesAndHouseholdSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Buvęs „role“ (Owner/Member) – tai vaidmuo namų ūkyje; „role“ dabar reiškia sistemos vaidmenį.
            migrationBuilder.RenameColumn(
                name: "role",
                table: "users",
                newName: "household_role");

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Customer");

            migrationBuilder.AddColumn<string>(
                name: "city",
                table: "households",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "renewal_reminder_days",
                table: "households",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "resident_count",
                table: "households",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "role",
                table: "users");

            migrationBuilder.RenameColumn(
                name: "household_role",
                table: "users",
                newName: "role");

            migrationBuilder.DropColumn(
                name: "city",
                table: "households");

            migrationBuilder.DropColumn(
                name: "renewal_reminder_days",
                table: "households");

            migrationBuilder.DropColumn(
                name: "resident_count",
                table: "households");
        }
    }
}
