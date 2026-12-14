using Microsoft.AspNetCore.DataProtection;

namespace SaskaituAgentas.Api.Storage;

/// <summary>
/// Šifruoja dokumentus saugykloje (AES-256-CBC + HMAC per ASP.NET Data Protection; raktai –
/// <c>DataProtection:KeysPath</c>, laikomi atskirai nuo dokumentų). Nutekėjus vien dokumentų katalogui ar jo
/// atsarginei kopijai, failų perskaityti negalima. Anksčiau nešifruotai įrašyti failai skaitomi kaip yra.
/// </summary>
public class EncryptedDocumentStorage(IDocumentStorage inner, IDataProtectionProvider provider) : IDocumentStorage
{
    /// <summary>Šifruoto failo žymė pradžioje (8 B).</summary>
    private static readonly byte[] Marker = "SAENC01\n"u8.ToArray();

    private readonly IDataProtector protector = provider.CreateProtector("SaskaituAgentas.Documents.v1");

    public async Task SaveAsync(string key, Stream content, CancellationToken ct = default)
    {
        using var plain = new MemoryStream();
        await content.CopyToAsync(plain, ct);
        var encrypted = protector.Protect(plain.GetBuffer().AsSpan(0, (int)plain.Length).ToArray());

        using var output = new MemoryStream(Marker.Length + encrypted.Length);
        output.Write(Marker);
        output.Write(encrypted);
        output.Position = 0;
        await inner.SaveAsync(key, output, ct);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        await using var stored = await inner.OpenReadAsync(key, ct);
        if (stored is null) return null;

        using var buffer = new MemoryStream();
        await stored.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        if (!bytes.AsSpan().StartsWith(Marker))
            return new MemoryStream(bytes, writable: false); // senas, nešifruotas failas

        return new MemoryStream(protector.Unprotect(bytes[Marker.Length..]), writable: false);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default) => inner.DeleteAsync(key, ct);

    public Task DeletePrefixAsync(string prefix, CancellationToken ct = default) => inner.DeletePrefixAsync(prefix, ct);
}
