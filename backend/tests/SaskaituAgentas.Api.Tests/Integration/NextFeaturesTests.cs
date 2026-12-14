using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SaskaituAgentas.Api.Billing;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>NEXT-01..05: šeimos nariai, mokėjimai ir sąskaitos, prenumeratų analizė, kainų šaltiniai, sutaupymų ataskaitos.</summary>
public class NextFeaturesTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly Guid SpotifyId = Guid.Parse("0193a000-0000-7000-8000-00000000000d");
    private static readonly Guid NetflixId = Guid.Parse("0193a000-0000-7000-8000-00000000000c");
    private static readonly Guid TeliaId = Guid.Parse("0193a000-0000-7000-8000-000000000005");

    private ApiClient? admin;
    private async Task<ApiClient> AdminAsync() => admin ??= await AuthSecurityTests.CreateAdminAsync(api);

    // ---------- NEXT-02 ----------

    [Fact]
    public async Task Owner_invites_family_member_who_joins_household_with_chosen_role()
    {
        var owner = await api.NewClient().RegisterAsync(name: "Tėtis Tėvaitis");
        var h = owner.HouseholdId;
        await owner.CreateContractAsync();

        var invite = await owner.PostAsync($"/api/households/{h}/invitations", new { email = "Mama@Test.lt", role = "Viewer" });
        await ApiClient.Expect(invite, HttpStatusCode.Created);
        var link = (await invite.Content.ReadFromJsonAsync<JsonObject>())!["link"]!.GetValue<string>();
        var token = Uri.UnescapeDataString(link[(link.IndexOf("token=", StringComparison.Ordinal) + 6)..]);

        var anonymous = api.NewClient();
        var lookup = await anonymous.PostAsync("/api/invitations/lookup", new { token });
        await ApiClient.Expect(lookup, HttpStatusCode.OK);
        Assert.Equal("mama@test.lt", (await lookup.Content.ReadFromJsonAsync<JsonObject>())!["email"]!.GetValue<string>());

        // Kitu el. paštu registruotis su kvietimu negalima.
        await ApiClient.Expect(await anonymous.Http.PostAsJsonAsync("/api/auth/register",
            new { email = "kitas@test.lt", password = ApiClient.Password, fullName = "Kitas", acceptTerms = true, invitationToken = token }),
            HttpStatusCode.BadRequest);

        var register = await anonymous.Http.PostAsJsonAsync("/api/auth/register",
            new { email = "mama@test.lt", password = ApiClient.Password, fullName = "Mama", acceptTerms = true, invitationToken = token });
        await ApiClient.Expect(register, HttpStatusCode.Created);
        var user = (await register.Content.ReadFromJsonAsync<JsonObject>())!["user"]!;
        Assert.Equal(h.ToString(), user["householdId"]!.GetValue<string>());
        Assert.Equal("Viewer", user["householdRole"]!.GetValue<string>());
        var viewerId = user["id"]!.GetValue<string>();

        // Tik peržiūra: skaityti gali, keisti – ne.
        Assert.Single(await anonymous.GetJsonArrayAsync($"/api/households/{h}/contracts"));
        await ApiClient.Expect(await anonymous.PostAsync($"/api/households/{h}/contracts",
            new { category = "Mobile", providerName = "Bitė", monthlyCost = 10 }), HttpStatusCode.Forbidden);

        // Kvietimas panaudotas – antrą kartą negalioja.
        await ApiClient.Expect(await api.NewClient().PostAsync("/api/invitations/lookup", new { token }), HttpStatusCode.NotFound);

        // Savininkas suteikia nario teises → gali kurti sutartis.
        await ApiClient.Expect(await owner.PutAsync($"/api/households/{h}/members/{viewerId}", new { role = "Member" }), HttpStatusCode.OK);
        await ApiClient.Expect(await anonymous.PostAsync("/api/auth/refresh"), HttpStatusCode.OK); // naujos teisės – naujas žetonas
        await ApiClient.Expect(await anonymous.PostAsync($"/api/households/{h}/contracts",
            new { category = "Mobile", providerName = "Bitė", monthlyCost = 10 }), HttpStatusCode.Created);

        // Vienintelis savininkas negali savęs pažeminti.
        await ApiClient.Expect(await owner.PutAsync($"/api/households/{h}/members/{owner.UserId}", new { role = "Member" }), HttpStatusCode.Conflict);

        // Narys negali šalinti kitų; savininkas pašalina – narys gauna naują tuščią namų ūkį.
        await ApiClient.Expect(await anonymous.DeleteAsync($"/api/households/{h}/members/{owner.UserId}"), HttpStatusCode.Forbidden);
        await ApiClient.Expect(await owner.DeleteAsync($"/api/households/{h}/members/{viewerId}"), HttpStatusCode.NoContent);
        await ApiClient.Expect(await anonymous.PostAsync("/api/auth/refresh"), HttpStatusCode.OK);
        var me = await anonymous.GetJsonAsync("/api/auth/me");
        Assert.NotEqual(h.ToString(), me["householdId"]!.GetValue<string>());
        Assert.Equal("Owner", me["householdRole"]!.GetValue<string>());
        Assert.Single((await owner.GetJsonArrayAsync($"/api/households/{h}/members")));
    }

    [Fact]
    public async Task Existing_user_with_empty_household_accepts_invitation()
    {
        var owner = await api.NewClient().RegisterAsync();
        var other = await api.NewClient().RegisterAsync();
        var invite = await owner.PostAsync($"/api/households/{owner.HouseholdId}/invitations", new { email = other.Email });
        var link = (await invite.Content.ReadFromJsonAsync<JsonObject>())!["link"]!.GetValue<string>();
        var token = Uri.UnescapeDataString(link[(link.IndexOf("token=", StringComparison.Ordinal) + 6)..]);

        var accepted = await other.PostAsync("/api/invitations/accept", new { token });
        await ApiClient.Expect(accepted, HttpStatusCode.OK);
        Assert.Equal(owner.HouseholdId.ToString(), (await accepted.Content.ReadFromJsonAsync<JsonObject>())!["user"]!["householdId"]!.GetValue<string>());
        Assert.Equal(2, (await owner.GetJsonArrayAsync($"/api/households/{owner.HouseholdId}/members")).Count);
    }

    // ---------- NEXT-01 ----------

    [Fact]
    public async Task Savings_fee_invoice_is_ten_percent_of_verified_savings_and_paid_online()
    {
        var adminClient = await AdminAsync();
        await ApiClient.Expect(await adminClient.PutAsync("/api/admin/billing/settings", new
        {
            savingsShareEnabled = true, savingsSharePercent = 10, minimumFee = 1, subscriptionEnabled = false, subscriptionMonthlyPrice = 4.99,
            invoiceSeries = "SA", paymentTermDays = 14, vatRatePercent = 21,
            sellerName = "UAB Sąskaitų agentas", sellerCompanyCode = "300000000", sellerVatCode = (string?)null,
            sellerAddress = "Gedimino pr. 1, Vilnius", sellerBankAccount = "LT00 0000 0000 0000 0000", sellerEmail = "info@test.lt",
        }), HttpStatusCode.OK);

        var customer = await api.NewClient().RegisterAsync(name: "Petras Petraitis");
        var requestId = await CreateCompletedSwitchAsync(customer.HouseholdId, actualSavings: 30m, months: 3); // 120 €/metus

        var preview = await adminClient.GetJsonAsync($"/api/admin/switch-requests/{requestId}/invoice");
        Assert.True(preview["canIssue"]!.GetValue<bool>());
        Assert.Equal(120m, preview["verifiedAnnualSavings"]!.GetValue<decimal>());
        Assert.Equal(12m, preview["fee"]!.GetValue<decimal>());

        var issued = await adminClient.PostAsync($"/api/admin/switch-requests/{requestId}/invoice");
        await ApiClient.Expect(issued, HttpStatusCode.Created);
        var invoice = (await issued.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Sąskaita faktūra", invoice["title"]!.GetValue<string>()); // ne PVM mokėtojas
        Assert.Equal(12m, invoice["total"]!.GetValue<decimal>());
        Assert.Matches("^SA-\\d{6}$", invoice["number"]!.GetValue<string>());
        await ApiClient.Expect(await adminClient.PostAsync($"/api/admin/switch-requests/{requestId}/invoice"), HttpStatusCode.Conflict);

        // Klientas mato sąskaitą ir moka (bandomasis tiekėjas).
        var invoiceId = invoice["id"]!.GetValue<string>();
        var overview = await customer.GetJsonAsync("/api/billing");
        Assert.Equal(12m, overview["outstanding"]!.GetValue<decimal>());
        var pay = await customer.PostAsync($"/api/billing/invoices/{invoiceId}/pay");
        await ApiClient.Expect(pay, HttpStatusCode.OK);
        var checkout = (await pay.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Contains("billing/test-checkout", checkout["redirectUrl"]!.GetValue<string>());
        var paymentId = checkout["paymentId"]!.GetValue<string>();

        // Svetimas namų ūkis mokėjimo nemato.
        var stranger = await api.NewClient().RegisterAsync();
        await ApiClient.Expect(await stranger.PostAsync($"/api/billing/test-checkout/{paymentId}", new { success = true }), HttpStatusCode.NotFound);
        await ApiClient.Expect(await stranger.GetAsync($"/api/billing/invoices/{invoiceId}"), HttpStatusCode.NotFound);

        await ApiClient.Expect(await customer.PostAsync($"/api/billing/test-checkout/{paymentId}", new { success = true }), HttpStatusCode.OK);
        var paid = await customer.GetJsonAsync($"/api/billing/invoices/{invoiceId}");
        Assert.Equal("Paid", paid["status"]!.GetValue<string>());

        var request = await adminClient.GetJsonAsync($"/api/admin/switch-requests/{requestId}");
        Assert.NotNull(request["outcome"]?["serviceFeePaidOn"]);
    }

    [Fact]
    public void Paysera_signature_roundtrip_and_tampering()
    {
        var settings = new PaymentSettings { Provider = PaymentProviderKind.Paysera, Paysera = { ProjectId = 123, Password = "slaptas" } };
        var provider = new PayseraPaymentProvider(Microsoft.Extensions.Options.Options.Create(settings),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PayseraPaymentProvider>.Instance);
        var paymentId = Guid.NewGuid();

        var url = provider.CreateCheckoutUrl(new CheckoutRequest(paymentId, 12.34m, "EUR", "Sąskaita", "a@b.lt", "Ona", null,
            "https://x/ok", "https://x/cancel", "https://x/callback"));
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(url).Query);
        var requestData = PayseraPaymentProvider.Decode(query["data"]!);
        Assert.Equal("1234", requestData["amount"]);
        Assert.Equal(PayseraPaymentProvider.Md5Hex(query["data"] + "slaptas"), query["sign"]);

        var data = PayseraPaymentProvider.Encode(new Dictionary<string, string>
        {
            ["projectid"] = "123", ["orderid"] = paymentId.ToString("N"), ["amount"] = "1234", ["currency"] = "EUR",
            ["status"] = "1", ["requestid"] = "999", ["test"] = "1",
        });
        var ok = provider.ParseNotification(new Dictionary<string, string> { ["data"] = data, ["ss1"] = PayseraPaymentProvider.Md5Hex(data + "slaptas") });
        Assert.NotNull(ok);
        Assert.Equal(PaymentNotificationStatus.Succeeded, ok.Status);
        Assert.Equal(1234, ok.AmountCents);

        Assert.Null(provider.ParseNotification(new Dictionary<string, string> { ["data"] = data, ["ss1"] = PayseraPaymentProvider.Md5Hex(data + "kitas") }));
    }

    [Fact]
    public async Task Paysera_callback_with_bad_signature_is_rejected()
    {
        var response = await api.NewClient().Http.GetAsync("/api/payments/paysera/callback?data=abc&ss1=def");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- NEXT-03 ----------

    [Fact]
    public async Task Subscription_analysis_finds_family_plan_unused_service_and_counts_cancellation_as_saving()
    {
        var c = await api.NewClient().RegisterAsync();
        var h = c.HouseholdId;
        foreach (var _ in Enumerable.Range(0, 2))
            await ApiClient.Expect(await c.PostAsync($"/api/households/{h}/contracts", new
            {
                category = "Subscription", providerId = SpotifyId, planName = "Premium Individual", monthlyCost = 8.99m,
                subscriptionKind = "Music", usage = "Daily",
            }), HttpStatusCode.Created);
        var netflix = await c.PostAsync($"/api/households/{h}/contracts", new
        {
            category = "Subscription", providerId = NetflixId, planName = "Standard", monthlyCost = 10.99m,
            subscriptionKind = "VideoStreaming", usage = "Never",
        });
        await ApiClient.Expect(netflix, HttpStatusCode.Created);
        var netflixId = (await netflix.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();

        var analysis = (await c.GetJsonAsync($"/api/households/{h}/subscriptions/analysis"))["analysis"]!;
        var types = analysis["insights"]!.AsArray().Select(i => i!["type"]!.GetValue<string>()).ToList();
        Assert.Contains("FamilyPlan", types);
        Assert.Contains("Unused", types);
        var family = analysis["insights"]!.AsArray().First(i => i!["type"]!.GetValue<string>() == "FamilyPlan")!;
        Assert.Equal(2 * 8.99m - 11.99m, family["monthlySaving"]!.GetValue<decimal>()); // Duo pigiausias tinkantis
        Assert.Equal(10.99m + (2 * 8.99m - 11.99m), analysis["potentialMonthlySaving"]!.GetValue<decimal>());

        await ApiClient.Expect(await c.PostAsync($"/api/households/{h}/contracts/{netflixId}/cancel", new { reason = "Unused" }), HttpStatusCode.Created);
        var after = await c.GetJsonAsync($"/api/households/{h}/subscriptions/analysis");
        Assert.Single(after["cancelled"]!.AsArray());

        var analytics = await c.GetJsonAsync($"/api/households/{h}/analytics");
        var action = analytics["savings"]!["actions"]!.AsArray().Single()!;
        Assert.Equal("SelfReported", action["confidence"]!.GetValue<string>());
        Assert.Equal(10.99m, action["monthlySaving"]!.GetValue<decimal>());
        Assert.Equal(10.99m * 12, analytics["savings"]!["remaining"]!.GetValue<decimal>()); // taupoma nuo kito mėnesio, 12 mėn.
    }

    // ---------- NEXT-04 ----------

    [Fact]
    public async Task Provider_feed_creates_price_proposal_that_admin_applies_and_robots_txt_is_respected()
    {
        var adminClient = await AdminAsync();
        var planName = "5G Mobilus M";
        api.PriceSourcesHttp.Set("http://feeds.test/robots.txt", "User-agent: *\nDisallow: /private/\n", contentType: "text/plain");
        api.PriceSourcesHttp.Set("http://feeds.test/telia.json", $$"""
            {"plans":[{"name":"{{planName}}","validFrom":"2027-02-01","monthlyFee":18.49},{"name":"Nežinomas planas","monthlyFee":1}]}
            """);

        var create = await adminClient.PostAsync("/api/admin/price-sources", new
        {
            name = "Telia kainoraštis", kind = "JsonFeed", url = "http://feeds.test/telia.json", providerId = TeliaId,
            permission = "ProviderAgreement", permissionNote = "Sutartis su Telia Nr. TEST-1 dėl kainoraščio srauto",
        });
        await ApiClient.Expect(create, HttpStatusCode.Created);
        var sourceId = (await create.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();

        var run = await adminClient.PostAsync($"/api/admin/price-sources/{sourceId}/run");
        await ApiClient.Expect(run, HttpStatusCode.OK);
        var runBody = (await run.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Succeeded", runBody["status"]!.GetValue<string>());
        Assert.Equal(1, runBody["proposalCount"]!.GetValue<int>());
        Assert.Contains(runBody["warnings"]!.AsArray(), w => w!.GetValue<string>().Contains("Nežinomas planas"));

        var proposals = await adminClient.GetJsonArrayAsync("/api/admin/price-sources/proposals?status=Pending");
        var proposal = proposals.First(p => p!["planName"]!.GetValue<string>() == planName)!;
        Assert.Equal(19.89m, proposal["currentMonthlyFee"]!.GetValue<decimal>());
        await ApiClient.Expect(await adminClient.PostAsync($"/api/admin/price-sources/proposals/{proposal["id"]}/apply"), HttpStatusCode.OK);

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var versions = await db.PlanPriceVersions.Where(v => v.ServicePlan!.Name == planName).OrderBy(v => v.ValidFrom).ToListAsync();
            Assert.Equal(new DateOnly(2027, 1, 31), versions[^2].ValidTo);
            Assert.Equal(18.49m, versions[^1].MonthlyFee);
        }

        // Antras nuskaitymas – tas pats turinys, pokyčių nėra.
        var again = await adminClient.PostAsync($"/api/admin/price-sources/{sourceId}/run");
        Assert.Equal("Unchanged", (await again.Content.ReadFromJsonAsync<JsonObject>())!["status"]!.GetValue<string>());

        // robots.txt draudžia → niekas negaunama.
        var blocked = await adminClient.PostAsync("/api/admin/price-sources", new
        {
            name = "Privatus", kind = "CsvFeed", url = "http://feeds.test/private/prices.csv", providerId = TeliaId,
            permission = "ProviderAgreement", permissionNote = "Bandymas su draudžiamu keliu robots.txt",
        });
        var blockedId = (await blocked.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();
        var blockedRun = await adminClient.PostAsync($"/api/admin/price-sources/{blockedId}/run");
        Assert.Equal("BlockedByRobots", (await blockedRun.Content.ReadFromJsonAsync<JsonObject>())!["status"]!.GetValue<string>());
        Assert.DoesNotContain(api.PriceSourcesHttp.Requests, u => u.AbsolutePath == "/private/prices.csv");

        // Leidimo pagrindas privalomas.
        await ApiClient.Expect(await adminClient.PostAsync("/api/admin/price-sources", new
        {
            name = "Be leidimo", kind = "JsonFeed", url = "http://feeds.test/x.json", providerId = TeliaId, permission = "ProviderAgreement", permissionNote = "",
        }), HttpStatusCode.BadRequest);
    }

    // ---------- NEXT-05 ----------

    [Fact]
    public async Task Monthly_report_is_generated_for_previous_month_with_savings()
    {
        var adminClient = await AdminAsync();
        var c = await api.NewClient().RegisterAsync();
        await c.CreateContractAsync(ContractCategory.Internet, 24.99m, "Cgates", "INTERNETAS 500");
        await CreateCompletedSwitchAsync(c.HouseholdId, 24m, 2, completedMonthsAgo: 1);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Households.Where(x => x.Id == c.HouseholdId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CreatedAt, DateTimeOffset.UtcNow.AddMonths(-3)));
        }

        await ApiClient.Expect(await adminClient.PostAsync("/api/admin/analytics/generate-reports"), HttpStatusCode.OK);
        var reports = await c.GetJsonArrayAsync($"/api/households/{c.HouseholdId}/reports");
        var item = Assert.Single(reports);
        var month = item!["month"]!.GetValue<string>()[..7];
        var report = await c.GetJsonAsync($"/api/households/{c.HouseholdId}/reports/{month}");
        Assert.Equal(24.99m, report["monthlySpend"]!.GetValue<decimal>());
        Assert.Equal(12m, report["savings"]!["verified"]!.GetValue<decimal>()); // 24 € / 2 mėn.

        var analytics = await c.GetJsonAsync($"/api/households/{c.HouseholdId}/analytics");
        Assert.Equal(24m, analytics["savings"]!["verifiedToDate"]!.GetValue<decimal>()); // praėjęs ir šis mėnuo
        var adminAnalytics = await adminClient.GetJsonAsync("/api/admin/analytics");
        Assert.True(adminAnalytics["completedSwitches"]!.GetValue<int>() >= 1);
    }

    private async Task<Guid> CreateCompletedSwitchAsync(Guid householdId, decimal actualSavings, int months, int completedMonthsAgo = 0)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var completed = DateTimeOffset.UtcNow.AddMonths(-completedMonthsAgo);
        var request = new SwitchRequest
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            Status = SwitchRequestStatus.Completed,
            Category = ContractCategory.Internet,
            CurrentProviderName = "Telia",
            NewProviderName = "Cgates",
            NewPlanName = "INTERNETAS 500",
            SwitchDate = DateOnly.FromDateTime(completed.UtcDateTime),
            PeriodStart = DateOnly.FromDateTime(completed.UtcDateTime),
            Months = 12,
            CurrentCost = 360,
            NewCost = 216,
            Savings = 144,
            SummaryJson = "{}",
            SummaryConfirmedAt = completed,
            CompletedAt = completed,
            ActualSavings = actualSavings,
            ActualSavingsMonths = months,
            ActualSavingsRecordedAt = completed,
        };
        db.SwitchRequests.Add(request);
        await db.SaveChangesAsync();
        return request.Id;
    }
}

internal static class ApiClientJsonExtensions
{
    public static async Task<JsonArray> GetJsonArrayAsync(this ApiClient client, string url)
    {
        var response = await client.GetAsync(url);
        await ApiClient.Expect(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonArray>())!;
    }
}
