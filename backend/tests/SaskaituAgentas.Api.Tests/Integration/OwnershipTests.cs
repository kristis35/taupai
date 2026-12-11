using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>
/// REL-01: objektų savininko patikra. Kito namų ūkio objektai nepasiekiami nei per svetimą namų ūkio ID maršrute,
/// nei per savo namų ūkį su svetimu objekto ID, nei per nuorodas užklausos turinyje – visada 404 (neatskleidžiama,
/// kad objektas egzistuoja).
/// </summary>
public class OwnershipTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record Victim(ApiClient Client, Guid ContractId, Guid DocumentId, Guid RecommendationId, Guid PlanId);

    private async Task<Victim> CreateVictimAsync()
    {
        var a = await api.NewClient().RegisterAsync();
        var contract = await a.CreateContractAsync();
        var contractId = Guid.Parse(contract["id"]!.GetValue<string>());

        var upload = await a.UploadAsync(TestFiles.Pdf(), "saskaita.pdf", contractId);
        await ApiClient.Expect(upload, HttpStatusCode.Created);
        var documentId = Guid.Parse((await upload.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>());

        var rec = await a.PostAsync($"/api/households/{a.HouseholdId}/contracts/{contractId}/recommendations", new { });
        await ApiClient.Expect(rec, HttpStatusCode.Created);
        var recBody = (await rec.Content.ReadFromJsonAsync<JsonObject>())!;
        var planId = Guid.Parse(recBody["offers"]!.AsArray()[0]!["planId"]!.GetValue<string>());
        return new Victim(a, contractId, documentId, Guid.Parse(recBody["id"]!.GetValue<string>()), planId);
    }

    [Fact]
    public async Task Other_household_route_is_404_for_every_household_resource()
    {
        var victim = await CreateVictimAsync();
        var attacker = await api.NewClient().RegisterAsync();
        var h = victim.Client.HouseholdId;

        string[] reads =
        [
            $"/api/households/{h}",
            $"/api/households/{h}/members",
            $"/api/households/{h}/contracts",
            $"/api/households/{h}/contracts/summary",
            $"/api/households/{h}/contracts/{victim.ContractId}",
            $"/api/households/{h}/documents",
            $"/api/households/{h}/documents/{victim.DocumentId}",
            $"/api/households/{h}/documents/{victim.DocumentId}/content",
            $"/api/households/{h}/documents/{victim.DocumentId}/extraction",
            $"/api/households/{h}/extractions",
            $"/api/households/{h}/contracts/{victim.ContractId}/recommendations",
            $"/api/households/{h}/contracts/{victim.ContractId}/recommendations/{victim.RecommendationId}",
            $"/api/households/{h}/switch-requests",
        ];
        foreach (var url in reads)
            await ApiClient.Expect(await attacker.GetAsync(url), HttpStatusCode.NotFound);

        await ApiClient.Expect(await attacker.PutAsync($"/api/households/{h}/contracts/{victim.ContractId}",
            new { category = "Mobile", providerName = "Pakeista", monthlyCost = 1 }), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.DeleteAsync($"/api/households/{h}/contracts/{victim.ContractId}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.DeleteAsync($"/api/households/{h}/documents/{victim.DocumentId}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.DeleteAsync($"/api/households/{h}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.PostAsync($"/api/households/{h}/documents/{victim.DocumentId}/extraction", new { }), HttpStatusCode.NotFound);

        // Niekas nepasikeitė
        var contract = await victim.Client.GetJsonAsync($"/api/households/{h}/contracts/{victim.ContractId}");
        Assert.Equal("Telia", contract["contract"]!["providerName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Foreign_object_ids_under_own_household_are_404()
    {
        var victim = await CreateVictimAsync();
        var attacker = await api.NewClient().RegisterAsync();
        var mine = attacker.HouseholdId;

        await ApiClient.Expect(await attacker.GetAsync($"/api/households/{mine}/contracts/{victim.ContractId}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.GetAsync($"/api/households/{mine}/documents/{victim.DocumentId}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.GetAsync($"/api/households/{mine}/documents/{victim.DocumentId}/content"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.GetAsync($"/api/households/{mine}/contracts/{victim.ContractId}/recommendations/{victim.RecommendationId}"), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.PostAsync($"/api/households/{mine}/contracts/{victim.ContractId}/recommendations", new { }), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Foreign_ids_in_request_body_are_rejected()
    {
        var victim = await CreateVictimAsync();
        var attacker = await api.NewClient().RegisterAsync();

        // Dokumentą prie svetimos sutarties susieti negalima.
        await ApiClient.Expect(await attacker.UploadAsync(TestFiles.Pdf(), "x.pdf", victim.ContractId), HttpStatusCode.NotFound);

        // Svetimo palyginimo pagrindu keitimo užklausos pateikti negalima.
        await ApiClient.Expect(await attacker.PostAsync($"/api/households/{attacker.HouseholdId}/switch-requests/preview",
            new { recommendationId = victim.RecommendationId, planId = victim.PlanId }), HttpStatusCode.NotFound);
        await ApiClient.Expect(await attacker.PostAsync($"/api/households/{attacker.HouseholdId}/switch-requests", new
        {
            recommendationId = victim.RecommendationId,
            planId = victim.PlanId,
            summaryConfirmed = true,
            consentVersion = Switching.ConsentTexts.Version,
            consents = Switching.ConsentTexts.Required,
        }), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Customers_cannot_use_admin_routes_and_anonymous_get_401()
    {
        var customer = await api.NewClient().RegisterAsync();
        await ApiClient.Expect(await customer.GetAsync("/api/admin/dashboard"), HttpStatusCode.Forbidden);
        await ApiClient.Expect(await customer.GetAsync("/api/admin/households"), HttpStatusCode.Forbidden);
        await ApiClient.Expect(await customer.PutAsync($"/api/admin/users/{customer.UserId}/role", new { role = "Admin" }), HttpStatusCode.Forbidden);

        var anonymous = api.NewClient();
        await ApiClient.Expect(await anonymous.GetAsync($"/api/households/{customer.HouseholdId}/contracts"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Forged_household_claim_is_rejected()
    {
        // Žetonas pasirašytas teisingu raktu, bet su kito namų ūkio teiginiu (pvz. nutekėjęs raktas būtų kita problema,
        // bet DB sutikrinimas vis tiek neleidžia naudoti neatitinkančių teiginių).
        var victim = await api.NewClient().RegisterAsync();
        var attacker = await api.NewClient().RegisterAsync();
        var settings = new Auth.JwtSettings { SigningKey = "integration-tests-signing-key-0123456789abcdef" };
        var tokens = new Auth.TokenService(Microsoft.Extensions.Options.Options.Create(settings), TimeProvider.System);
        var forged = new Models.User
        {
            Id = attacker.UserId, Email = attacker.Email, FullName = "x", PasswordHash = "x",
            HouseholdId = victim.HouseholdId,
        };
        var (token, _) = tokens.CreateAccessToken(forged, mfaAuthenticated: false);

        var http = api.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        await ApiClient.Expect(await http.GetAsync($"/api/households/{victim.HouseholdId}/contracts"), HttpStatusCode.Unauthorized);
    }
}
