using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using SaskaituAgentas.Api.Auth;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>REL-01: administratoriaus MFA, sesijų sutikrinimas su DB, paskyros užrakinimas, sąlygų sutikimas.</summary>
public class AuthSecurityTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Registration_requires_accepting_terms_and_records_version()
    {
        var client = api.NewClient();
        var refused = await client.Http.PostAsJsonAsync("/api/auth/register",
            new { email = $"x-{Guid.NewGuid():N}@test.lt", password = ApiClient.Password, fullName = "X" });
        await ApiClient.Expect(refused, HttpStatusCode.BadRequest);

        await client.RegisterAsync();
        var me = await client.GetJsonAsync("/api/auth/me");
        Assert.True(me["termsAccepted"]!.GetValue<bool>());
        Assert.Equal(Legal.LegalDocuments.Version, me["termsVersion"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_routes_require_mfa_and_work_after_enabling_it()
    {
        var admin = await api.NewClient().RegisterAsync(ApiFactory.AdminEmail, "Administratorius");

        // Administratorius be MFA: admin maršrutai uždrausti, /me rodo, kad reikia MFA.
        await ApiClient.Expect(await admin.GetAsync("/api/admin/dashboard"), HttpStatusCode.Forbidden);
        var me = await admin.GetJsonAsync("/api/auth/me");
        Assert.True(me["mfaRequired"]!.GetValue<bool>());

        var secret = await EnableMfaAsync(admin);
        await ApiClient.Expect(await admin.GetAsync("/api/admin/dashboard"), HttpStatusCode.OK);

        // Naujas prisijungimas: po slaptažodžio – 202, sesijos dar nėra; po kodo – admin maršrutai leidžiami.
        var fresh = api.NewClient();
        typeof(ApiClient).GetProperty(nameof(ApiClient.Email))!.SetValue(fresh, ApiFactory.AdminEmail);
        var login = await fresh.LoginAsync();
        await ApiClient.Expect(login, HttpStatusCode.Accepted);
        Assert.True((await login.Content.ReadFromJsonAsync<JsonObject>())!["mfaRequired"]!.GetValue<bool>());
        await ApiClient.Expect(await fresh.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized);

        await ApiClient.Expect(await fresh.PostAsync("/api/auth/mfa/verify", new { code = "000000" }), HttpStatusCode.BadRequest);
        var code = Totp.Compute(secret, Totp.StepAt(DateTimeOffset.UtcNow) + 1); // dabartinis žingsnis jau panaudotas
        await ApiClient.Expect(await fresh.PostAsync("/api/auth/mfa/verify", new { code }), HttpStatusCode.OK);
        await ApiClient.Expect(await fresh.GetAsync("/api/admin/dashboard"), HttpStatusCode.OK);

        // Tas pats kodas antrą kartą nepriimamas (replay).
        var third = api.NewClient();
        typeof(ApiClient).GetProperty(nameof(ApiClient.Email))!.SetValue(third, ApiFactory.AdminEmail);
        await ApiClient.Expect(await third.LoginAsync(), HttpStatusCode.Accepted);
        await ApiClient.Expect(await third.PostAsync("/api/auth/mfa/verify", new { code }), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Recovery_code_works_once()
    {
        var user = await api.NewClient().RegisterAsync();
        await user.PostAsync("/api/auth/mfa/setup");
        var setup = await user.PostAsync("/api/auth/mfa/setup");
        await ApiClient.Expect(setup, HttpStatusCode.OK);
        var secret = Totp.FromBase32((await setup.Content.ReadFromJsonAsync<JsonObject>())!["secret"]!.GetValue<string>());
        var enable = await user.PostAsync("/api/auth/mfa/enable", new { code = Totp.Compute(secret, Totp.StepAt(DateTimeOffset.UtcNow)) });
        await ApiClient.Expect(enable, HttpStatusCode.OK);
        var codes = (await enable.Content.ReadFromJsonAsync<JsonObject>())!["recoveryCodes"]!.AsArray().Select(c => c!.GetValue<string>()).ToList();
        Assert.Equal(10, codes.Count);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var c = api.NewClient();
            typeof(ApiClient).GetProperty(nameof(ApiClient.Email))!.SetValue(c, user.Email);
            await ApiClient.Expect(await c.LoginAsync(), HttpStatusCode.Accepted);
            var verify = await c.PostAsync("/api/auth/mfa/verify", new { code = codes[0].ToUpperInvariant() });
            await ApiClient.Expect(verify, attempt == 0 ? HttpStatusCode.OK : HttpStatusCode.BadRequest);
        }
        var status = await user.GetJsonAsync("/api/auth/mfa");
        Assert.Equal(9, status["recoveryCodesLeft"]!.GetValue<int>());
    }

    [Fact]
    public async Task Mfa_secret_is_stored_encrypted()
    {
        var user = await api.NewClient().RegisterAsync();
        var setup = await (await user.PostAsync("/api/auth/mfa/setup")).Content.ReadFromJsonAsync<JsonObject>();
        var plain = setup!["secret"]!.GetValue<string>();

        await using var conn = new Npgsql.NpgsqlConnection(api.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand("SELECT mfa_pending_secret FROM users WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("id", user.UserId);
        var stored = (string)(await cmd.ExecuteScalarAsync())!;
        Assert.DoesNotContain(plain, stored);
        Assert.DoesNotContain(Convert.ToBase64String(Totp.FromBase32(plain)), stored);
        var protector = api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("SaskaituAgentas.Mfa.Secret.v1");
        Assert.Equal(Convert.ToBase64String(Totp.FromBase32(plain)), protector.Unprotect(stored));
    }

    [Fact]
    public async Task Account_is_locked_after_repeated_wrong_passwords()
    {
        var user = await api.NewClient().RegisterAsync();
        for (var i = 0; i < 10; i++)
            await ApiClient.Expect(await user.LoginAsync("neteisingas-slaptazodis"), HttpStatusCode.Unauthorized);

        // Užrakinta – net teisingas slaptažodis atmetamas.
        var locked = await user.LoginAsync();
        await ApiClient.Expect(locked, HttpStatusCode.TooManyRequests);
        Assert.Contains("užrakinta", await locked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Demoted_admin_loses_admin_access_immediately()
    {
        var root = await AdminWithMfaAsync();
        var user = await api.NewClient().RegisterAsync();

        await ApiClient.Expect(await root.PutAsync($"/api/admin/users/{user.UserId}/role", new { role = "Admin" }), HttpStatusCode.OK);
        await ApiClient.Expect(await user.PostAsync("/api/auth/refresh"), HttpStatusCode.OK);
        Assert.Equal("Admin", (await user.GetJsonAsync("/api/auth/me"))["role"]!.GetValue<string>());

        await ApiClient.Expect(await root.PutAsync($"/api/admin/users/{user.UserId}/role", new { role = "Customer" }), HttpStatusCode.OK);

        // Senas žetonas (su Admin teiginiu) nebegalioja iš karto, ne po 15 min.; atnaujinus – jau Customer.
        await ApiClient.Expect(await user.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized);
        await ApiClient.Expect(await user.PostAsync("/api/auth/refresh"), HttpStatusCode.OK);
        Assert.Equal("Customer", (await user.GetJsonAsync("/api/auth/me"))["role"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_can_reset_lost_mfa_and_all_sessions_end()
    {
        var root = await AdminWithMfaAsync();
        var user = await api.NewClient().RegisterAsync();
        await EnableMfaAsync(user);

        var reset = await root.PostAsync($"/api/admin/users/{user.UserId}/mfa/reset");
        await ApiClient.Expect(reset, HttpStatusCode.OK);
        Assert.False((await reset.Content.ReadFromJsonAsync<JsonObject>())!["mfaEnabled"]!.GetValue<bool>());

        await ApiClient.Expect(await user.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized);
        await ApiClient.Expect(await user.PostAsync("/api/auth/refresh"), HttpStatusCode.Unauthorized);
        await ApiClient.Expect(await user.LoginAsync(), HttpStatusCode.OK); // be MFA
    }

    /// <summary>Paprastą vartotoją paverčia administratoriumi tiesiai DB ir įjungia jam MFA.</summary>
    internal static async Task<ApiClient> CreateAdminAsync(ApiFactory api)
    {
        var client = await api.NewClient().RegisterAsync($"admin-{Guid.NewGuid():N}@test.lt", "Vadybininkas");
        await using (var conn = new Npgsql.NpgsqlConnection(api.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand("UPDATE users SET role = 'Admin' WHERE id = @id", conn);
            cmd.Parameters.AddWithValue("id", client.UserId);
            await cmd.ExecuteNonQueryAsync();
        }
        await ApiClient.Expect(await client.PostAsync("/api/auth/refresh"), HttpStatusCode.OK);
        await EnableMfaAsync(client);
        return client;
    }

    private ApiClient? cachedAdmin;

    private async Task<ApiClient> AdminWithMfaAsync() => cachedAdmin ??= await CreateAdminAsync(api);

    internal static async Task<byte[]> EnableMfaAsync(ApiClient client)
    {
        var setup = await client.PostAsync("/api/auth/mfa/setup");
        await ApiClient.Expect(setup, HttpStatusCode.OK);
        var body = (await setup.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.StartsWith("otpauth://totp/", body["otpauthUri"]!.GetValue<string>());
        var secret = Totp.FromBase32(body["secret"]!.GetValue<string>());
        var enable = await client.PostAsync("/api/auth/mfa/enable", new { code = Totp.Compute(secret, Totp.StepAt(DateTimeOffset.UtcNow)) });
        await ApiClient.Expect(enable, HttpStatusCode.OK);
        return secret;
    }
}
