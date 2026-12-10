using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SaskaituAgentas.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOfferCatalogAndRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "recommendations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    household_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    months = table.Column<int>(type: "integer", nullable: false),
                    current_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    best_savings = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    eligible_count = table.Column<int>(type: "integer", nullable: false),
                    criteria_json = table.Column<string>(type: "jsonb", nullable: false),
                    assumptions_json = table.Column<string>(type: "jsonb", nullable: false),
                    result_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recommendations", x => x.id);
                    table.ForeignKey(
                        name: "fk_recommendations_contracts_contract_id",
                        column: x => x.contract_id,
                        principalTable: "contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_recommendations_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "service_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    available_from = table.Column<DateOnly>(type: "date", nullable: true),
                    available_until = table.Column<DateOnly>(type: "date", nullable: true),
                    contract_term_months = table.Column<int>(type: "integer", nullable: true),
                    early_termination_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    new_customers_only = table.Column<bool>(type: "boolean", nullable: false),
                    regions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    requires_availability_check = table.Column<bool>(type: "boolean", nullable: false),
                    electricity_pricing = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    price_fixed_months = table.Column<int>(type: "integer", nullable: true),
                    max_annual_consumption_kwh = table.Column<int>(type: "integer", nullable: true),
                    data_gb = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    data_unlimited = table.Column<bool>(type: "boolean", nullable: false),
                    minutes_unlimited = table.Column<bool>(type: "boolean", nullable: false),
                    download_mbps = table.Column<int>(type: "integer", nullable: true),
                    internet_technology = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_service_plans", x => x.id);
                    table.ForeignKey(
                        name: "fk_service_plans_providers_provider_id",
                        column: x => x.provider_id,
                        principalTable: "providers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plan_price_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: false),
                    valid_to = table.Column<DateOnly>(type: "date", nullable: true),
                    monthly_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    energy_price_per_kwh = table.Column<decimal>(type: "numeric(10,5)", precision: 10, scale: 5, nullable: true),
                    discounted_monthly_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    discount_months = table.Column<int>(type: "integer", nullable: true),
                    one_time_fee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    checked_at = table.Column<DateOnly>(type: "date", nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_price_versions", x => x.id);
                    table.ForeignKey(
                        name: "fk_plan_price_versions_service_plans_service_plan_id",
                        column: x => x.service_plan_id,
                        principalTable: "service_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "service_plans",
                columns: new[] { "id", "available_from", "available_until", "category", "contract_term_months", "created_at", "data_gb", "data_unlimited", "description", "download_mbps", "early_termination_fee", "electricity_pricing", "internet_technology", "is_active", "max_annual_consumption_kwh", "minutes_unlimited", "name", "new_customers_only", "notes", "price_fixed_months", "provider_id", "regions", "requires_availability_check", "source_url", "updated_at" },
                values: new object[,]
                {
                    { new Guid("0193b000-0000-7000-8000-000000000001"), null, null, "Electricity", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "Be mėnesio mokesčio.", null, null, "Regulated", null, true, 1000, false, "Visuomeninis tiekimas – Standartinis (viena laiko zona)", false, "Visuomeninis tiekimas: buitiniai vartotojai, praėjusiais metais suvartoję mažiau nei 1000 kWh, taip pat turėję VT sutartį iki 2025-04-30, kai objektas prijungtas iki 2022-07-01. Kainą tvirtina VERT kas pusmetį.", null, new Guid("0193a000-0000-7000-8000-000000000001"), "", false, "https://ignitis.lt/elektra-namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000002"), null, null, "Electricity", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "3,00 €/mėn. mokestis, mažesnė kWh kaina.", null, null, "Regulated", null, true, 1000, false, "Visuomeninis tiekimas – Namai (viena laiko zona)", false, "Visuomeninis tiekimas: buitiniai vartotojai, praėjusiais metais suvartoję mažiau nei 1000 kWh, taip pat turėję VT sutartį iki 2025-04-30, kai objektas prijungtas iki 2022-07-01. Kainą tvirtina VERT kas pusmetį.", null, new Guid("0193a000-0000-7000-8000-000000000001"), "", false, "https://ignitis.lt/elektra-namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000003"), null, new DateOnly(2026, 12, 14), "Electricity", null, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, "Nepriklausomas tiekimas, „Ignitis“ tiekimo kaina fiksuota 18 mėn.", null, null, "Fixed", null, true, null, false, "Optimalus – speciali kaina naujiems klientams (viena laiko zona)", true, "Pasiūlymas galioja iki 2026-12-14 (imtinai), kaina taikoma nuo 2027-01-01. Fiksuota tik „Ignitis“ dalis (0,1649 €/kWh); persiuntimo ir kitos reguliuojamos dedamosios keičiasi sausio 1 d. ir liepos 1 d. Įsipareigojimo terminas ir nutraukimo mokestis šaltinyje nenurodyti.", 18, new Guid("0193a000-0000-7000-8000-000000000001"), "", false, "https://ignitis.lt/speciali-elektros-kaina-naujiems-klientams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000010"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 5m, false, null, null, null, null, null, true, null, true, "4G Mobilus S", false, "Kaina su 24 mėn. sutartimi. Kaina be įsipareigojimo – 18.90 €/mėn. Neribotos MIN ir SMS Lietuvoje.", null, new Guid("0193a000-0000-7000-8000-000000000005"), "", false, "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000011"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 10m, false, null, null, null, null, null, true, null, true, "5G Mobilus M", false, "Kaina su 24 mėn. sutartimi. Kaina be įsipareigojimo – 23.90 €/mėn. Neribotos MIN ir SMS Lietuvoje.", null, new Guid("0193a000-0000-7000-8000-000000000005"), "", false, "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000012"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 25m, false, null, null, null, null, null, true, null, true, "5G Mobilus L", false, "Kaina su 24 mėn. sutartimi. Kaina be įsipareigojimo – 26.90 €/mėn. Neribotos MIN ir SMS Lietuvoje.", null, new Guid("0193a000-0000-7000-8000-000000000005"), "", false, "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000013"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, null, null, null, null, null, true, null, true, "5G Mobilus XXL", false, "Kaina su 24 mėn. sutartimi. Kaina be įsipareigojimo – 38.90 €/mėn. Neribotos MIN ir SMS Lietuvoje.", null, new Guid("0193a000-0000-7000-8000-000000000005"), "", false, "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000020"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 6m, false, null, null, null, null, null, true, null, true, "6 GB, neriboti pokalbiai ir SMS", false, "Kaina galioja sudarius 24 mėn. sutartį; praėjus 24 mėn. nuolaida nebetaikoma. Palyginamoji (neterminuotos sutarties) kaina – 16.10 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000007"), "", false, "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000021"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 20m, false, null, null, null, null, null, true, null, true, "20 GB, neriboti pokalbiai ir SMS", false, "Kaina galioja sudarius 24 mėn. sutartį; praėjus 24 mėn. nuolaida nebetaikoma. Palyginamoji (neterminuotos sutarties) kaina – 23.70 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000007"), "", false, "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000022"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 50m, false, null, null, null, null, null, true, null, true, "50 GB, neriboti pokalbiai ir SMS", false, "Kaina galioja sudarius 24 mėn. sutartį; praėjus 24 mėn. nuolaida nebetaikoma. Palyginamoji (neterminuotos sutarties) kaina – 27.50 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000007"), "", false, "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000023"), null, null, "Mobile", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, null, null, null, null, null, true, null, true, "Neriboti GB, neriboti pokalbiai ir SMS", false, "Kaina galioja sudarius 24 mėn. sutartį; praėjus 24 mėn. nuolaida nebetaikoma. Palyginamoji (neterminuotos sutarties) kaina – 35.70 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000007"), "", false, "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000030"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 250, null, null, "Fiber", true, null, false, "Šviesolaidis 250 Mbps (24 mėn.)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000031"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 500, null, null, "Fiber", true, null, false, "Šviesolaidis 500 Mbps (24 mėn.)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000032"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 1000, null, null, "Fiber", true, null, false, "Šviesolaidis 1 Gbps (24 mėn.)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000033"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 2000, null, null, "Fiber", true, null, false, "Šviesolaidis 2 Gbps (24 mėn.)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000034"), null, null, "Internet", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 250, null, null, "Fiber", true, null, false, "Šviesolaidis 250 Mbps (be įsipareigojimo)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000035"), null, null, "Internet", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 500, null, null, "Fiber", true, null, false, "Šviesolaidis 500 Mbps (be įsipareigojimo)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000036"), null, null, "Internet", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 1000, null, null, "Fiber", true, null, false, "Šviesolaidis 1 Gbps (be įsipareigojimo)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000037"), null, null, "Internet", 0, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 2000, null, null, "Fiber", true, null, false, "Šviesolaidis 2 Gbps (be įsipareigojimo)", false, null, null, new Guid("0193a000-0000-7000-8000-000000000005"), "", true, "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000040"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 300, null, null, "Fiber", true, null, false, "INTERNETAS 300", true, "Riboto laiko pasiūlymas naujiems privatiems klientams su 24 mėn. sutartimi (įprasta kaina 16.90 €/mėn.). Wi-Fi įranga – papildomai nuo 5 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000009"), "", true, "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000041"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 500, null, null, "Fiber", true, null, false, "INTERNETAS 500", true, "Riboto laiko pasiūlymas naujiems privatiems klientams su 24 mėn. sutartimi (įprasta kaina 18.90 €/mėn.). Wi-Fi įranga – papildomai nuo 5 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000009"), "", true, "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000042"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 1000, null, null, "Fiber", true, null, false, "INTERNETAS 1000", true, "Riboto laiko pasiūlymas naujiems privatiems klientams su 24 mėn. sutartimi (įprasta kaina 23.90 €/mėn.). Wi-Fi įranga – papildomai nuo 5 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000009"), "", true, "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("0193b000-0000-7000-8000-000000000043"), null, null, "Internet", 24, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, 2500, null, null, "Fiber", true, null, false, "INTERNETAS 2500", true, "Riboto laiko pasiūlymas naujiems privatiems klientams su 24 mėn. sutartimi (įprasta kaina 31.90 €/mėn.). Wi-Fi įranga – papildomai nuo 5 €/mėn.", null, new Guid("0193a000-0000-7000-8000-000000000009"), "", true, "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "plan_price_versions",
                columns: new[] { "id", "checked_at", "created_at", "discount_months", "discounted_monthly_fee", "energy_price_per_kwh", "monthly_fee", "notes", "one_time_fee", "service_plan_id", "source_url", "updated_at", "valid_from", "valid_to" },
                values: new object[,]
                {
                    { new Guid("0193b100-0000-7000-8000-000000000001"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, 0.240m, 0m, null, null, new Guid("0193b000-0000-7000-8000-000000000001"), "https://ignitis.lt/ankstesnes-elektros-kainos", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31) },
                    { new Guid("0193b100-0000-7000-8000-000000000002"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, 0.295m, 0m, null, null, new Guid("0193b000-0000-7000-8000-000000000001"), "https://ignitis.lt/elektra-namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30) },
                    { new Guid("0193b100-0000-7000-8000-000000000003"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, 0.224m, 3.00m, null, null, new Guid("0193b000-0000-7000-8000-000000000002"), "https://ignitis.lt/ankstesnes-elektros-kainos", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31) },
                    { new Guid("0193b100-0000-7000-8000-000000000004"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, 0.280m, 3.00m, null, null, new Guid("0193b000-0000-7000-8000-000000000002"), "https://ignitis.lt/elektra-namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30) },
                    { new Guid("0193b100-0000-7000-8000-000000000005"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, 0.266m, 5.00m, "Mėnesio mokestis: „Ignitis“ 2,00 € + ESO plano „Namai“ 3,00 €. kWh kaina – galutinė su persiuntimu ir PVM (nuo 2027-01-01).", null, new Guid("0193b000-0000-7000-8000-000000000003"), "https://ignitis.lt/speciali-elektros-kaina-naujiems-klientams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 1, 1), null },
                    { new Guid("0193b100-0000-7000-8000-000000000010"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 14.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000010"), "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000011"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 19.89m, null, null, new Guid("0193b000-0000-7000-8000-000000000011"), "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000012"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 23.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000012"), "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000013"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 30.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000013"), "https://www.telia.lt/privatiems/mobilusis-rysys/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000020"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 13.50m, null, null, new Guid("0193b000-0000-7000-8000-000000000020"), "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000021"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 19.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000021"), "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000022"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 24.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000022"), "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000023"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 27.90m, null, null, new Guid("0193b000-0000-7000-8000-000000000023"), "https://tele2.lt/privatiems/planai", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000030"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 14.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000030"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000031"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 18.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000031"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000032"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 23.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000032"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000033"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 24.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000033"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000034"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 17.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000034"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000035"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 21.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000035"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000036"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 26.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000036"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000037"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 32.95m, null, null, new Guid("0193b000-0000-7000-8000-000000000037"), "https://www.telia.lt/privatiems/internetas/namams", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000040"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 9.99m, "Aktyvacijos mokestis 19,95 €.", 19.95m, new Guid("0193b000-0000-7000-8000-000000000040"), "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000041"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 16.90m, "Aktyvacijos mokestis 19,95 €.", 19.95m, new Guid("0193b000-0000-7000-8000-000000000041"), "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000042"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 18.90m, "Aktyvacijos mokestis 19,95 €.", 19.95m, new Guid("0193b000-0000-7000-8000-000000000042"), "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null },
                    { new Guid("0193b100-0000-7000-8000-000000000043"), new DateOnly(2026, 12, 10), new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, 29.90m, "Aktyvacijos mokestis 19,95 €.", 19.95m, new Guid("0193b000-0000-7000-8000-000000000043"), "https://www.cgates.lt/internetas/sviesolaidinis-internetas/", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 10), null }
                });

            migrationBuilder.CreateIndex(
                name: "ix_plan_price_versions_service_plan_id_valid_from",
                table: "plan_price_versions",
                columns: new[] { "service_plan_id", "valid_from" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recommendations_contract_id_created_at",
                table: "recommendations",
                columns: new[] { "contract_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_recommendations_household_id",
                table: "recommendations",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_service_plans_category_is_active",
                table: "service_plans",
                columns: new[] { "category", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_service_plans_provider_id_name",
                table: "service_plans",
                columns: new[] { "provider_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plan_price_versions");

            migrationBuilder.DropTable(
                name: "recommendations");

            migrationBuilder.DropTable(
                name: "service_plans");
        }
    }
}
