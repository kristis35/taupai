using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContractDiscountAndTermination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "discount_end_date",
                table: "contracts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "monthly_cost_after_discount",
                table: "contracts",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "termination_fee",
                table: "contracts",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "termination_terms",
                table: "contracts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "discount_end_date",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "monthly_cost_after_discount",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "termination_fee",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "termination_terms",
                table: "contracts");
        }
    }
}
