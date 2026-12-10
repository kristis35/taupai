using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExtractionReviewAndJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_document_extractions_status",
                table: "document_extractions");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "applied_to_contract_at",
                table: "document_extractions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "confidence",
                table: "document_extractions",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "corrected_fields",
                table: "document_extractions",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "error_code",
                table: "document_extractions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "locked_until",
                table: "document_extractions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "next_attempt_at",
                table: "document_extractions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "uncertain_fields",
                table: "document_extractions",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "verification_status",
                table: "document_extractions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unverified");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "verified_at",
                table: "document_extractions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "verified_by_user_id",
                table: "document_extractions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "verified_result_json",
                table: "document_extractions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_document_extractions_status_next_attempt_at",
                table: "document_extractions",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ix_document_extractions_verification_status",
                table: "document_extractions",
                column: "verification_status");

            migrationBuilder.CreateIndex(
                name: "ix_document_extractions_verified_by_user_id",
                table: "document_extractions",
                column: "verified_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_document_extractions_users_verified_by_user_id",
                table: "document_extractions",
                column: "verified_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Jau ištraukti duomenys: patikimumas iš rezultato JSON.
            migrationBuilder.Sql("""
                UPDATE document_extractions
                SET confidence = initcap(result_json ->> 'confidence')
                WHERE result_json ->> 'confidence' IN ('high', 'medium', 'low');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_document_extractions_users_verified_by_user_id",
                table: "document_extractions");

            migrationBuilder.DropIndex(
                name: "ix_document_extractions_status_next_attempt_at",
                table: "document_extractions");

            migrationBuilder.DropIndex(
                name: "ix_document_extractions_verification_status",
                table: "document_extractions");

            migrationBuilder.DropIndex(
                name: "ix_document_extractions_verified_by_user_id",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "applied_to_contract_at",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "confidence",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "corrected_fields",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "error_code",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "locked_until",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "next_attempt_at",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "uncertain_fields",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "verification_status",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "verified_at",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "verified_by_user_id",
                table: "document_extractions");

            migrationBuilder.DropColumn(
                name: "verified_result_json",
                table: "document_extractions");

            migrationBuilder.CreateIndex(
                name: "ix_document_extractions_status",
                table: "document_extractions",
                column: "status");
        }
    }
}
