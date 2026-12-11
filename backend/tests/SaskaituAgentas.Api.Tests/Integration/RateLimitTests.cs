using System.Net;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>Atskira API kopija su mažais užklausų limitais.</summary>
public class LowLimitApiFactory : ApiFactory
{
    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["RateLimiting:AuthStrictPermitsPerMinute"] = "3",
        ["RateLimiting:UploadsPer10Minutes"] = "2",
    };
}

/// <summary>REL-01: užklausų ribojimas.</summary>
public class RateLimitTests(LowLimitApiFactory api) : IClassFixture<LowLimitApiFactory>
{
    [Fact]
    public async Task Login_attempts_are_limited_per_ip_with_retry_after()
    {
        var client = api.NewClient();
        typeof(ApiClient).GetProperty(nameof(ApiClient.Email))!.SetValue(client, "nera@test.lt");
        for (var i = 0; i < 3; i++)
            await ApiClient.Expect(await client.LoginAsync(), HttpStatusCode.Unauthorized);

        var limited = await client.LoginAsync();
        await ApiClient.Expect(limited, HttpStatusCode.TooManyRequests);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Contains("Per daug užklausų", await limited.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Uploads_are_limited_per_user_not_shared_between_users()
    {
        var first = await api.NewClient().RegisterAsync();
        for (var i = 0; i < 2; i++)
            await ApiClient.Expect(await first.UploadAsync(TestFiles.Pdf(), "a.pdf"), HttpStatusCode.Created);
        await ApiClient.Expect(await first.UploadAsync(TestFiles.Pdf(), "a.pdf"), HttpStatusCode.TooManyRequests);

        var second = await api.NewClient().RegisterAsync();
        await ApiClient.Expect(await second.UploadAsync(TestFiles.Pdf(), "b.pdf"), HttpStatusCode.Created);
    }
}
