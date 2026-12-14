using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Switching;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>
/// Pagrindinis scenarijus per API: registracija → sąskaita → AI analizė → patikra → pasiūlymas → patvirtinimas
/// („Sutvarkyk už mane“) → administratorius įvykdo keitimą → klientas mato rezultatą.
/// </summary>
public class CustomerJourneyTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Registration_to_completed_switch()
    {
        // 1. Registracija ir sutartis
        var customer = await api.NewClient().RegisterAsync(name: "Ona Onaitė");
        var h = customer.HouseholdId;
        var contract = await customer.CreateContractAsync(ContractCategory.Mobile, 22m, "Telia", "Senas planas");
        var contractId = Guid.Parse(contract["id"]!.GetValue<string>());

        // 2. Sąskaita
        api.Ai.Override = input => FakeAiExtractor.SampleResult(input.Category, provider: "Telia", monthly: 29.99m);
        var upload = await customer.UploadAsync(TestFiles.Pdf(), "telia-saskaita.pdf", contractId);
        await ApiClient.Expect(upload, HttpStatusCode.Created);
        var documentId = (await upload.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();

        // 3. Analizė (AI – netikras) ir patikra, pritaikant kainą sutarčiai
        var extractionUrl = $"/api/households/{h}/documents/{documentId}/extraction";
        await ApiClient.Expect(await customer.PostAsync(extractionUrl, new { }), HttpStatusCode.Accepted);
        var extraction = await WaitForAsync(customer, extractionUrl, e => e["status"]!.GetValue<string>() is "Completed" or "Failed");
        Assert.Equal("Completed", extraction["status"]!.GetValue<string>());
        Assert.Equal("high", extraction["confidence"]!.GetValue<string>(), ignoreCase: true);

        var result = extraction["result"]!.AsObject();
        result.Remove("confidence");
        result.Remove("uncertainFields");
        var review = await customer.PutAsync(extractionUrl + "/review", new
        {
            action = "Confirm",
            result,
            applyToContract = new[] { "MonthlyCost" },
        });
        await ApiClient.Expect(review, HttpStatusCode.OK);
        var updated = await customer.GetJsonAsync($"/api/households/{h}/contracts/{contractId}");
        Assert.Equal(29.99m, updated["contract"]!["monthlyCost"]!.GetValue<decimal>());

        // 4. Pasiūlymai: pigesni už 29,99 €/mėn.
        var rec = await customer.PostAsync($"/api/households/{h}/contracts/{contractId}/recommendations", new { minDataGb = 5 });
        await ApiClient.Expect(rec, HttpStatusCode.Created);
        var recommendation = (await rec.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.True(recommendation["bestSavings"]!.GetValue<decimal>() > 0);
        var best = recommendation["offers"]!.AsArray()[0]!;
        var current = recommendation["currentCost"]!.GetValue<decimal>();
        Assert.Equal(current - best["cost"]!["total"]!.GetValue<decimal>(), best["savings"]!.GetValue<decimal>());

        // 5. Patvirtinimas: suvestinė ir sutikimai
        var choice = new { recommendationId = recommendation["id"]!.GetValue<string>(), planId = best["planId"]!.GetValue<string>() };
        var preview = await customer.PostAsync($"/api/households/{h}/switch-requests/preview", choice);
        await ApiClient.Expect(preview, HttpStatusCode.OK);

        var missingConsent = await customer.PostAsync($"/api/households/{h}/switch-requests", new
        {
            choice.recommendationId, choice.planId, summaryConfirmed = true,
            consentVersion = ConsentTexts.Version, consents = new[] { "SwitchMandate" },
        });
        await ApiClient.Expect(missingConsent, HttpStatusCode.BadRequest);

        var created = await customer.PostAsync($"/api/households/{h}/switch-requests", new
        {
            choice.recommendationId, choice.planId, summaryConfirmed = true,
            consentVersion = ConsentTexts.Version, consents = ConsentTexts.Required, contactPhone = "+370 600 00000",
        });
        await ApiClient.Expect(created, HttpStatusCode.Created);
        var requestId = (await created.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();

        // Antra užklausa tai pačiai sutarčiai neleidžiama, kol pirmoji atvira.
        await ApiClient.Expect(await customer.PostAsync($"/api/households/{h}/switch-requests", new
        {
            choice.recommendationId, choice.planId, summaryConfirmed = true,
            consentVersion = ConsentTexts.Version, consents = ConsentTexts.Required,
        }), HttpStatusCode.Conflict);

        // 6. Keitimas: administratorius (su MFA) veda užklausą iki pabaigos
        var admin = await AuthSecurityTests.CreateAdminAsync(api);
        foreach (var status in new[] { "Reviewing", "InProgress", "Completed" })
            await ApiClient.Expect(await admin.PostAsync($"/api/admin/switch-requests/{requestId}/status",
                new { status, note = $"Būsena: {status}" }), HttpStatusCode.OK);
        await ApiClient.Expect(await admin.PutAsync($"/api/admin/switch-requests/{requestId}/outcome",
            new { actualSavings = 30m, actualSavingsMonths = 3, serviceFee = 10m }), HttpStatusCode.OK);

        // 7. Klientas mato užbaigtą keitimą ir istoriją; vidinių duomenų (mokesčio) nemato
        var final = await customer.GetJsonAsync($"/api/households/{h}/switch-requests/{requestId}");
        Assert.Equal("Completed", final["status"]!.GetValue<string>());
        Assert.True(final["history"]!.AsArray().Count >= 4);
        Assert.DoesNotContain("serviceFee", final.ToJsonString(), StringComparison.OrdinalIgnoreCase);

        var dashboard = await admin.GetJsonAsync("/api/admin/dashboard");
        Assert.True(dashboard["completedSwitches"]!.GetValue<int>() >= 1);
    }

    private static async Task<JsonObject> WaitForAsync(ApiClient client, string url, Func<JsonObject, bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var json = await client.GetJsonAsync(url);
            if (done(json) || DateTime.UtcNow > until) return json;
            await Task.Delay(300);
        }
    }
}
