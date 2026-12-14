using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Next01To05Features : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "billing_cycle",
                table: "service_plans",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Monthly");

            migrationBuilder.AddColumn<decimal>(
                name: "exchange_add_on_per_kwh",
                table: "service_plans",
                type: "numeric(10,5)",
                precision: 10,
                scale: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "external_id",
                table: "service_plans",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_users",
                table: "service_plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subscription_kind",
                table: "service_plans",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "billing_cycle",
                table: "contracts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Monthly");

            migrationBuilder.AddColumn<string>(
                name: "subscription_kind",
                table: "contracts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "usage",
                table: "contracts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.CreateTable(
                name: "billing_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    savings_share_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    savings_share_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    minimum_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    subscription_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    subscription_monthly_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    invoice_series = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    next_invoice_number = table.Column<int>(type: "integer", nullable: false),
                    payment_term_days = table.Column<int>(type: "integer", nullable: false),
                    vat_rate_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    seller_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    seller_company_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    seller_vat_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    seller_address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    seller_bank_account = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    seller_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_billing_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "contract_cancellation",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    subscription_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    plan_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    monthly_cost = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    cancelled_on = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contract_cancellation", x => x.id);
                    table.ForeignKey(
                        name: "fk_contract_cancellation_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "household_invitation",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    invited_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invited_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    accepted_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_household_invitation", x => x.id);
                    table.ForeignKey(
                        name: "fk_household_invitation_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "household_subscription",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    monthly_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    current_period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    current_period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    cancel_at_period_end = table.Column<bool>(type: "boolean", nullable: false),
                    started_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_household_subscription", x => x.id);
                    table.ForeignKey(
                        name: "fk_household_subscription_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "invoice",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: true),
                    series = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    sequence_number = table.Column<int>(type: "integer", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    issue_date = table.Column<DateOnly>(type: "date", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    buyer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    buyer_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    seller_json = table.Column<string>(type: "jsonb", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    vat_rate_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    vat_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    switch_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    period_start = table.Column<DateOnly>(type: "date", nullable: true),
                    period_end = table.Column<DateOnly>(type: "date", nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    paid_via = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reminder_sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    issued_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoice", x => x.id);
                    table.ForeignKey(
                        name: "fk_invoice_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_invoice_switch_requests_switch_request_id",
                        column: x => x.switch_request_id,
                        principalTable: "switch_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "market_price_month",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    area = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    month = table.Column<DateOnly>(type: "date", nullable: false),
                    average_price_eur_mwh = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    point_count = table.Column<int>(type: "integer", nullable: false),
                    is_complete = table.Column<bool>(type: "boolean", nullable: false),
                    price_source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_price_month", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "monthly_report",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: false),
                    month = table.Column<DateOnly>(type: "date", nullable: false),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    emailed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monthly_report", x => x.id);
                    table.ForeignKey(
                        name: "fk_monthly_report_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "price_source",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: true),
                    permission = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    permission_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    auto_apply = table.Column<bool>(type: "boolean", nullable: false),
                    interval_hours = table.Column<int>(type: "integer", nullable: false),
                    last_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    e_tag = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    last_modified = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    last_content_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_source", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_source_providers_provider_id",
                        column: x => x.provider_id,
                        principalTable: "providers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "invoice_line",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoice_line", x => x.id);
                    table.ForeignKey(
                        name: "fk_invoice_line_invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoice",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    provider_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    method = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_test = table.Column<bool>(type: "boolean", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment", x => x.id);
                    table.ForeignKey(
                        name: "fk_payment_invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoice",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "price_change_proposal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: false),
                    valid_to = table.Column<DateOnly>(type: "date", nullable: true),
                    monthly_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    energy_price_per_kwh = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: true),
                    discounted_monthly_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    discount_months = table.Column<int>(type: "integer", nullable: true),
                    one_time_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    current_monthly_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    current_energy_price_per_kwh = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: true),
                    explanation = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    plan_price_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_change_proposal", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_change_proposal_price_source_price_source_id",
                        column: x => x.price_source_id,
                        principalTable: "price_source",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_price_change_proposal_service_plans_service_plan_id",
                        column: x => x.service_plan_id,
                        principalTable: "service_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "price_import_run",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    item_count = table.Column<int>(type: "integer", nullable: false),
                    proposal_count = table.Column<int>(type: "integer", nullable: false),
                    warnings_json = table.Column<string>(type: "jsonb", nullable: true),
                    error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    triggered_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_import_run", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_import_run_price_source_price_source_id",
                        column: x => x.price_source_id,
                        principalTable: "price_source",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "billing_settings",
                columns: new[] { "id", "created_at", "invoice_series", "minimum_fee", "next_invoice_number", "payment_term_days", "savings_share_enabled", "savings_share_percent", "seller_address", "seller_bank_account", "seller_company_code", "seller_email", "seller_name", "seller_vat_code", "subscription_enabled", "subscription_monthly_price", "updated_at", "vat_rate_percent" },
                values: new object[] { 1, new DateTimeOffset(new DateTime(2026, 12, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SA", 1m, 1, 14, true, 10m, "", null, "", null, "", null, false, 4.99m, new DateTimeOffset(new DateTime(2026, 12, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 21m });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000001"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000002"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000003"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000010"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000011"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000012"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000013"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000020"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000021"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000022"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000023"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000030"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000031"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000032"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000033"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000034"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000035"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000036"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000037"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000040"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000041"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000042"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.UpdateData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000043"),
                columns: new[] { "billing_cycle", "exchange_add_on_per_kwh", "external_id", "max_users", "subscription_kind" },
                values: new object[] { "Monthly", null, null, null, null });

            migrationBuilder.InsertData(
                table: "service_plans",
                columns: new[] { "id", "available_from", "available_until", "billing_cycle", "category", "contract_term_months", "created_at", "data_gb", "data_unlimited", "description", "download_mbps", "early_termination_fee", "electricity_pricing", "exchange_add_on_per_kwh", "external_id", "internet_technology", "is_active", "max_annual_consumption_kwh", "max_users", "minutes_unlimited", "name", "new_customers_only", "notes", "price_fixed_months", "provider_id", "regions", "requires_availability_check", "source_url", "subscription_kind", "updated_at" },
                values: new object[,]
                {
                    { new Guid("0193b000-0000-7000-8000-000000000050"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "HD, 1 įrenginys vienu metu", null, 0m, null, null, null, null, true, null, null, false, "Basic", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000c"), "", false, "https://help.netflix.com/en/node/24926/lt", "VideoStreaming", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000051"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "Full HD, 2 įrenginiai vienu metu", null, 0m, null, null, null, null, true, null, null, false, "Standard", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000c"), "", false, "https://help.netflix.com/en/node/24926/lt", "VideoStreaming", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000052"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "4K, 4 įrenginiai vienu metu", null, 0m, null, null, null, null, true, null, null, false, "Premium", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000c"), "", false, "https://help.netflix.com/en/node/24926/lt", "VideoStreaming", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000053"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "1 paskyra", null, 0m, null, null, null, null, true, null, null, false, "Premium Individual", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000d"), "", false, "https://www.spotify.com/lt-en/premium/", "Music", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000054"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "Tik studentams", null, 0m, null, null, null, null, true, null, null, false, "Premium Student", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000d"), "", false, "https://www.spotify.com/lt-en/premium/", "Music", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000055"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "2 paskyros, tas pats adresas", null, 0m, null, null, null, null, true, null, 2, false, "Premium Duo", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000d"), "", false, "https://www.spotify.com/lt-en/premium/", "Music", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000056"), null, null, "Monthly", "Subscription", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "Iki 6 paskyrų, tas pats adresas", null, 0m, null, null, null, null, true, null, 6, false, "Premium Family", false, null, null, new Guid("0193a000-0000-7000-8000-00000000000d"), "", false, "https://www.spotify.com/lt-en/premium/", "Music", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "plan_price_versions",
                columns: new[] { "id", "checked_at", "created_at", "discount_months", "discounted_monthly_fee", "energy_price_per_kwh", "monthly_fee", "notes", "one_time_fee", "service_plan_id", "source_url", "updated_at", "valid_from", "valid_to" },
                values: new object[,]
                {
                    { new Guid("0193b100-0000-7000-8000-000000000050"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 8.99m, null, null, new Guid("0193b000-0000-7000-8000-000000000050"), "https://help.netflix.com/en/node/24926/lt", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000051"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 10.99m, "Papildomas narys – 3,99 € per mėn.", null, new Guid("0193b000-0000-7000-8000-000000000051"), "https://help.netflix.com/en/node/24926/lt", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000052"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 13.99m, "Iki 2 papildomų narių po 3,99 € per mėn.", null, new Guid("0193b000-0000-7000-8000-000000000052"), "https://help.netflix.com/en/node/24926/lt", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000053"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 8.99m, null, null, new Guid("0193b000-0000-7000-8000-000000000053"), "https://www.spotify.com/lt-en/premium/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000054"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 4.99m, null, null, new Guid("0193b000-0000-7000-8000-000000000054"), "https://www.spotify.com/lt-en/premium/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000055"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 11.99m, null, null, new Guid("0193b000-0000-7000-8000-000000000055"), "https://www.spotify.com/lt-en/premium/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null },
                    { new Guid("0193b100-0000-7000-8000-000000000056"), new DateOnly(2026, 12, 14), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 14.99m, null, null, new Guid("0193b000-0000-7000-8000-000000000056"), "https://www.spotify.com/lt-en/premium/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 14), null }
                });

            migrationBuilder.CreateIndex(
                name: "ix_contract_cancellation_household_id_cancelled_on",
                table: "contract_cancellation",
                columns: new[] { "household_id", "cancelled_on" });

            migrationBuilder.CreateIndex(
                name: "ix_household_invitation_household_id",
                table: "household_invitation",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_household_invitation_token_hash",
                table: "household_invitation",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_household_subscription_household_id",
                table: "household_subscription",
                column: "household_id",
                unique: true,
                filter: "status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_household_id_issue_date",
                table: "invoice",
                columns: new[] { "household_id", "issue_date" });

            migrationBuilder.CreateIndex(
                name: "ix_invoice_number",
                table: "invoice",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoice_series_sequence_number",
                table: "invoice",
                columns: new[] { "series", "sequence_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoice_status",
                table: "invoice",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_switch_request_id",
                table: "invoice",
                column: "switch_request_id",
                unique: true,
                filter: "switch_request_id IS NOT NULL AND status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_line_invoice_id",
                table: "invoice_line",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_price_month_area_month",
                table: "market_price_month",
                columns: new[] { "area", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monthly_report_household_id_month",
                table: "monthly_report",
                columns: new[] { "household_id", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payment_invoice_id",
                table: "payment",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_change_proposal_price_source_id",
                table: "price_change_proposal",
                column: "price_source_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_change_proposal_service_plan_id",
                table: "price_change_proposal",
                column: "service_plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_change_proposal_status_created_at",
                table: "price_change_proposal",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_price_import_run_price_source_id_started_at",
                table: "price_import_run",
                columns: new[] { "price_source_id", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_price_source_provider_id",
                table: "price_source",
                column: "provider_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "billing_settings");

            migrationBuilder.DropTable(
                name: "contract_cancellation");

            migrationBuilder.DropTable(
                name: "household_invitation");

            migrationBuilder.DropTable(
                name: "household_subscription");

            migrationBuilder.DropTable(
                name: "invoice_line");

            migrationBuilder.DropTable(
                name: "market_price_month");

            migrationBuilder.DropTable(
                name: "monthly_report");

            migrationBuilder.DropTable(
                name: "payment");

            migrationBuilder.DropTable(
                name: "price_change_proposal");

            migrationBuilder.DropTable(
                name: "price_import_run");

            migrationBuilder.DropTable(
                name: "invoice");

            migrationBuilder.DropTable(
                name: "price_source");

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000050"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000051"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000052"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000053"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000054"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000055"));

            migrationBuilder.DeleteData(
                table: "plan_price_versions",
                keyColumn: "id",
                keyValue: new Guid("0193b100-0000-7000-8000-000000000056"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000050"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000051"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000052"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000053"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000054"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000055"));

            migrationBuilder.DeleteData(
                table: "service_plans",
                keyColumn: "id",
                keyValue: new Guid("0193b000-0000-7000-8000-000000000056"));

            migrationBuilder.DropColumn(
                name: "billing_cycle",
                table: "service_plans");

            migrationBuilder.DropColumn(
                name: "exchange_add_on_per_kwh",
                table: "service_plans");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "service_plans");

            migrationBuilder.DropColumn(
                name: "max_users",
                table: "service_plans");

            migrationBuilder.DropColumn(
                name: "subscription_kind",
                table: "service_plans");

            migrationBuilder.DropColumn(
                name: "billing_cycle",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "subscription_kind",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "usage",
                table: "contracts");
        }
    }
}
