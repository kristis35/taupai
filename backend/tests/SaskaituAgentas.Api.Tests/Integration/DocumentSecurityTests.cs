using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>REL-02: failų tipo / dydžio / turinio patikra, antivirusinis tikrinimas, šifruota privati saugykla.</summary>
[Collection(nameof(DocumentSecurityTests))] // keičia bendrą netikro skenerio būseną
public class DocumentSecurityTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Wrong_type_by_content_is_rejected_even_with_pdf_name()
    {
        var user = await api.NewClient().RegisterAsync();
        var response = await user.UploadAsync(TestFiles.Executable(), "saskaita.pdf");
        await ApiClient.Expect(response, HttpStatusCode.BadRequest);
        Assert.Contains("PDF, JPG ir PNG", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Empty_and_oversized_files_are_rejected()
    {
        var user = await api.NewClient().RegisterAsync();
        await ApiClient.Expect(await user.UploadAsync([], "tuscias.pdf"), HttpStatusCode.BadRequest);

        var big = new byte[10 * 1024 * 1024 + 1];
        "%PDF-1.4\n"u8.CopyTo(big);
        var response = await user.UploadAsync(big, "didelis.pdf");
        await ApiClient.Expect(response, HttpStatusCode.BadRequest);
        Assert.Contains("per didelis", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pdf_with_javascript_is_rejected()
    {
        var user = await api.NewClient().RegisterAsync();
        var response = await user.UploadAsync(TestFiles.PdfWithJavaScript(), "saskaita.pdf");
        await ApiClient.Expect(response, HttpStatusCode.BadRequest);
        Assert.Contains("vykdomojo turinio", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Infected_file_is_rejected_and_not_stored_scanner_outage_fails_closed()
    {
        var user = await api.NewClient().RegisterAsync();
        try
        {
            api.Scanner.Verdict = ScanVerdict.Infected;
            var infected = await user.UploadAsync(TestFiles.Pdf(), "saskaita.pdf");
            await ApiClient.Expect(infected, HttpStatusCode.BadRequest);
            Assert.Contains("kenkėjiška", await infected.Content.ReadAsStringAsync());

            api.Scanner.Verdict = ScanVerdict.Unavailable;
            await ApiClient.Expect(await user.UploadAsync(TestFiles.Pdf(), "saskaita.pdf"), HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            api.Scanner.Verdict = ScanVerdict.Clean;
        }

        var list = await user.GetAsync($"/api/households/{user.HouseholdId}/documents");
        Assert.Empty((await list.Content.ReadFromJsonAsync<JsonArray>())!);
        Assert.False(Directory.Exists(Path.Combine(api.StoragePath, "documents", user.HouseholdId.ToString("N"))));
    }

    [Fact]
    public async Task Stored_file_is_encrypted_and_served_decrypted_with_safe_headers()
    {
        var user = await api.NewClient().RegisterAsync();
        var pdf = TestFiles.Pdf();
        var upload = await user.UploadAsync(pdf, "../../etc/passwd.pdf");
        await ApiClient.Expect(upload, HttpStatusCode.Created);
        var doc = (await upload.Content.ReadFromJsonAsync<JsonObject>())!;
        var id = Guid.Parse(doc["id"]!.GetValue<string>());
        Assert.Equal("passwd.pdf", doc["fileName"]!.GetValue<string>());

        var path = Path.Combine(api.StoragePath, "documents", user.HouseholdId.ToString("N"), id.ToString("N"));
        var onDisk = await File.ReadAllBytesAsync(path);
        Assert.StartsWith("SAENC01", Encoding.ASCII.GetString(onDisk, 0, 7));
        Assert.DoesNotContain("%PDF", Encoding.ASCII.GetString(onDisk));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));

        var content = await user.GetAsync($"/api/households/{user.HouseholdId}/documents/{id}/content?download=true");
        await ApiClient.Expect(content, HttpStatusCode.OK);
        Assert.Equal(pdf, await content.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", content.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("no-store", content.Headers.CacheControl!.ToString());
        Assert.Equal("attachment", content.Content.Headers.ContentDisposition!.DispositionType);
    }

    [Fact]
    public async Task Deleting_document_removes_file()
    {
        var user = await api.NewClient().RegisterAsync();
        var upload = await user.UploadAsync(TestFiles.Pdf(), "a.pdf");
        var id = Guid.Parse((await upload.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>());
        var path = Path.Combine(api.StoragePath, "documents", user.HouseholdId.ToString("N"), id.ToString("N"));
        Assert.True(File.Exists(path));

        await ApiClient.Expect(await user.DeleteAsync($"/api/households/{user.HouseholdId}/documents/{id}"), HttpStatusCode.NoContent);
        Assert.False(File.Exists(path));
    }
}
