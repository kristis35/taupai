using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>REL-03: duomenų kopija, paskyros ištrynimas, sąlygų versija, saugojimo terminai.</summary>
public class PrivacyTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Export_contains_own_data_only()
    {
        var user = await api.NewClient().RegisterAsync();
        await user.CreateContractAsync(provider: "Telia");
        await ApiClient.Expect(await user.UploadAsync(TestFiles.Pdf(), "saskaita.pdf"), HttpStatusCode.Created);
        var other = await api.NewClient().RegisterAsync();
        await other.CreateContractAsync(provider: "Kito teikėjas");

        var response = await user.GetAsync("/api/account/export");
        await ApiClient.Expect(response, HttpStatusCode.OK);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        var export = (await response.Content.ReadFromJsonAsync<JsonObject>())!;

        Assert.Equal(user.Email, export["user"]!["email"]!.GetValue<string>());
        Assert.Single(export["contracts"]!.AsArray());
        Assert.Equal("Telia", export["contracts"]![0]!["providerName"]!.GetValue<string>());
        Assert.Single(export["documents"]!.AsArray());
        Assert.DoesNotContain("Kito teikėjas", export.ToJsonString());
        Assert.DoesNotContain("passwordHash", export.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Delete_account_requires_password_and_removes_household_data_and_files()
    {
        var user = await api.NewClient().RegisterAsync();
        await user.CreateContractAsync();
        await ApiClient.Expect(await user.UploadAsync(TestFiles.Pdf(), "saskaita.pdf"), HttpStatusCode.Created);
        var folder = Path.Combine(api.StoragePath, "documents", user.HouseholdId.ToString("N"));
        Assert.True(Directory.Exists(folder));

        await ApiClient.Expect(await user.DeleteAsync("/api/account", new { password = "neteisingas" }), HttpStatusCode.BadRequest);
        await ApiClient.Expect(await user.DeleteAsync("/api/account", new { password = ApiClient.Password }), HttpStatusCode.NoContent);

        Assert.False(Directory.Exists(folder));
        await ApiClient.Expect(await user.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized);
        await ApiClient.Expect(await user.LoginAsync(), HttpStatusCode.Unauthorized);

        await using var conn = new Npgsql.NpgsqlConnection(api.ConnectionString);
        await conn.OpenAsync();
        foreach (var table in new[] { "households", "users", "contracts", "documents" })
        {
            var column = table == "households" ? "id" : "household_id";
            await using var cmd = new Npgsql.NpgsqlCommand($"SELECT count(*) FROM {table} WHERE {column} = @h", conn);
            cmd.Parameters.AddWithValue("h", user.HouseholdId);
            Assert.Equal(0L, (long)(await cmd.ExecuteScalarAsync())!);
        }
    }

    [Fact]
    public async Task Outdated_terms_version_requires_new_acceptance()
    {
        var user = await api.NewClient().RegisterAsync();
        await using (var conn = new Npgsql.NpgsqlConnection(api.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand("UPDATE users SET terms_version = 'senoji' WHERE id = @id", conn);
            cmd.Parameters.AddWithValue("id", user.UserId);
            await cmd.ExecuteNonQueryAsync();
        }
        Assert.False((await user.GetJsonAsync("/api/auth/me"))["termsAccepted"]!.GetValue<bool>());

        await ApiClient.Expect(await user.PostAsync("/api/account/accept-terms"), HttpStatusCode.OK);
        Assert.True((await user.GetJsonAsync("/api/auth/me"))["termsAccepted"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Retention_removes_old_session_tokens()
    {
        var user = await api.NewClient().RegisterAsync();
        await using var conn = new Npgsql.NpgsqlConnection(api.ConnectionString);
        await conn.OpenAsync();
        await using (var cmd = new Npgsql.NpgsqlCommand(
            "UPDATE refresh_tokens SET expires_at = now() - interval '60 days' WHERE user_id = @id", conn))
        {
            cmd.Parameters.AddWithValue("id", user.UserId);
            await cmd.ExecuteNonQueryAsync();
        }

        var report = await api.Services.GetRequiredService<RetentionWorker>().RunOnceAsync(CancellationToken.None);

        Assert.True(report.SessionTokens >= 1);
        await using var count = new Npgsql.NpgsqlCommand("SELECT count(*) FROM refresh_tokens WHERE user_id = @id", conn);
        count.Parameters.AddWithValue("id", user.UserId);
        Assert.Equal(0L, (long)(await count.ExecuteScalarAsync())!);
    }
}
