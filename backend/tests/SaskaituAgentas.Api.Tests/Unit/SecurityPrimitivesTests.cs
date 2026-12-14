using System.Text;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Tests.Unit;

public class TotpTests
{
    // RFC 6238 priedas B: paslaptis "12345678901234567890", SHA1, 8 skaitmenų kodų paskutiniai 6.
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    public void Compute_matches_rfc6238_vectors(long unixTime, string expected) =>
        Assert.Equal(expected, Totp.Compute(RfcSecret, unixTime / Totp.StepSeconds));

    [Fact]
    public void Verify_accepts_adjacent_step_and_rejects_others()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var step = Totp.StepAt(now);

        Assert.Equal(step - 1, Totp.Verify(RfcSecret, Totp.Compute(RfcSecret, step - 1), now));
        Assert.Equal(step, Totp.Verify(RfcSecret, Totp.Compute(RfcSecret, step).Insert(3, " "), now));
        Assert.Null(Totp.Verify(RfcSecret, Totp.Compute(RfcSecret, step + 3), now));
        Assert.Null(Totp.Verify(RfcSecret, "abcdef", now));
        Assert.Null(Totp.Verify(RfcSecret, "12345", now));
    }

    [Fact]
    public void Base32_round_trips()
    {
        var secret = Totp.NewSecret();
        Assert.Equal(secret, Totp.FromBase32(Totp.ToBase32(secret)));
        Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", Totp.ToBase32(RfcSecret));
    }

    [Fact]
    public void Recovery_codes_are_normalized_before_hashing()
    {
        var code = MfaProtection.NewRecoveryCode();
        Assert.Matches("^[a-z2-9]{5}-[a-z2-9]{5}$", code);
        Assert.Equal(MfaProtection.HashRecoveryCode(code), MfaProtection.HashRecoveryCode(code.ToUpperInvariant().Replace("-", " ")));
    }
}

public class ContentInspectorTests
{
    private static byte[] Pdf(string body) => Encoding.ASCII.GetBytes("%PDF-1.4\n" + body + "\n%%EOF");

    [Theory]
    [InlineData("1 0 obj << /Type /Catalog /OpenAction << /S /JavaScript /JS (app.alert(1)) >> >> endobj")]
    [InlineData("1 0 obj << /Launch /F (cmd.exe) >> endobj")]
    [InlineData("1 0 obj << /Names << /EmbeddedFiles 2 0 R >> >> endobj")]
    public void Pdf_with_active_content_is_rejected(string body) =>
        Assert.NotNull(ContentInspector.Inspect(Pdf(body), FileSignature.Pdf));

    [Fact]
    public void Similar_names_are_not_false_positives()
    {
        Assert.False(ContentInspector.ContainsActivePdfName(Encoding.ASCII.GetBytes("<< /JSON 1 /JSX 2 /Launcher 3 >>")));
        Assert.True(ContentInspector.ContainsActivePdfName(Encoding.ASCII.GetBytes("<< /JS(x) >>")));
    }

    [Fact]
    public void Broken_pdf_without_active_content_is_accepted_for_ai_fallback() =>
        Assert.Null(ContentInspector.Inspect(Pdf("garbage"), FileSignature.Pdf));

    [Fact]
    public void Png_without_ihdr_is_rejected_and_huge_png_is_rejected()
    {
        var header = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        Assert.NotNull(ContentInspector.Inspect([.. header, .. new byte[40]], FileSignature.Png));

        byte[] Png(uint w, uint h)
        {
            var b = new byte[45];
            header.CopyTo(b, 0);
            b[11] = 13;
            "IHDR"u8.CopyTo(b.AsSpan(12));
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(16), w);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(20), h);
            return b;
        }
        Assert.Null(ContentInspector.Inspect(Png(1200, 1600), FileSignature.Png));
        Assert.NotNull(ContentInspector.Inspect(Png(50_000, 50_000), FileSignature.Png));
    }

    [Fact]
    public void Jpeg_dimensions_are_read_from_sof()
    {
        byte[] jpeg =
        [
            0xFF, 0xD8,
            0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,                         // APP0 (2 B duomenų)
            0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x02, 0x58, 0x03, 0x20, 0x01, 0x01, 0x11, 0x00, // SOF0 600×800
            0xFF, 0xD9,
        ];
        Assert.Null(ContentInspector.Inspect(jpeg, FileSignature.Jpeg));
        Assert.NotNull(ContentInspector.Inspect([0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08], FileSignature.Jpeg));
    }

    [Theory]
    [InlineData("stream: OK\0", ScanVerdict.Clean, null)]
    [InlineData("stream: Win.Test.EICAR_HDB-1 FOUND\0", ScanVerdict.Infected, "Win.Test.EICAR_HDB-1")]
    [InlineData("INSTREAM size limit exceeded. ERROR\0", ScanVerdict.Unavailable, null)]
    public void ClamAv_replies_are_parsed(string reply, ScanVerdict verdict, string? signature)
    {
        var result = ClamAvScanner.Parse(reply);
        Assert.Equal(verdict, result.Verdict);
        Assert.Equal(signature, result.Signature);
    }
}
