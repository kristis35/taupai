using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminReviewAndSwitchOutcomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "actual_savings",
                table: "switch_requests",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "actual_savings_months",
                table: "switch_requests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "actual_savings_note",
                table: "switch_requests",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "actual_savings_recorded_at",
                table: "switch_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "actual_savings_recorded_by_user_id",
                table: "switch_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "service_fee",
                table: "switch_requests",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service_fee_note",
                table: "switch_requests",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "service_fee_paid_on",
                table: "switch_requests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "service_fee_recorded_at",
                table: "switch_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "service_fee_recorded_by_user_id",
                table: "switch_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "admin_note",
                table: "recommendations",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<List<Guid>>(
                name: "hidden_plan_ids",
                table: "recommendations",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "recommendations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Customer"); // esami palyginimai – klientų pačių

            migrationBuilder.AddColumn<Guid>(
                name: "recommended_plan_id",
                table: "recommendations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reviewed_by_user_id",
                table: "recommendations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sent_at",
                table: "recommendations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "recommendations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Sent"); // esami palyginimai jau matomi klientui

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "recommendations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");
            migrationBuilder.Sql("UPDATE recommendations SET updated_at = created_at;");

            migrationBuilder.CreateTable(
                name: "switch_request_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    switch_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_switch_request_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_switch_request_notes_switch_requests_switch_request_id",
                        column: x => x.switch_request_id,
                        principalTable: "switch_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recommendations_status_created_at",
                table: "recommendations",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_switch_request_notes_switch_request_id_created_at",
                table: "switch_request_notes",
                columns: new[] { "switch_request_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "switch_request_notes");

            migrationBuilder.DropIndex(
                name: "ix_recommendations_status_created_at",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "actual_savings",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "actual_savings_months",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "actual_savings_note",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "actual_savings_recorded_at",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "actual_savings_recorded_by_user_id",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "service_fee",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "service_fee_note",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "service_fee_paid_on",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "service_fee_recorded_at",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "service_fee_recorded_by_user_id",
                table: "switch_requests");

            migrationBuilder.DropColumn(
                name: "admin_note",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "hidden_plan_ids",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "recommended_plan_id",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "reviewed_by_user_id",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "sent_at",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "status",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "recommendations");
        }
    }
}
