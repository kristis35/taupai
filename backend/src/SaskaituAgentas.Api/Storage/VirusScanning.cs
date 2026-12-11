using System.Buffers.Binary;
using System.ComponentModel.DataAnnotations;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace SaskaituAgentas.Api.Storage;

public enum AntivirusMode
{
    /// <summary>Netikrinama (tik vietiniam darbui ir testams).</summary>
    Disabled,

    /// <summary>ClamAV <c>clamd</c> per TCP (INSTREAM).</summary>
    ClamAv,
}

public class AntivirusSettings
{
    public const string Section = "Antivirus";

    public AntivirusMode Mode { get; set; } = AntivirusMode.Disabled;

    [Required] public string Host { get; set; } = "localhost";
    [Range(1, 65535)] public int Port { get; set; } = 3310;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Leisti paleisti produkcijoje be antivirusinio tikrinimo (nerekomenduojama).</summary>
    public bool AllowDisabledInProduction { get; set; }
}

public enum ScanVerdict { Clean, Infected, Unavailable }

public record ScanResult(ScanVerdict Verdict, string? Signature = null, string? Error = null)
{
    public static readonly ScanResult Clean = new(ScanVerdict.Clean);
}

/// <summary>Įkeliamų failų antivirusinis tikrinimas. Failas saugomas tik gavus <see cref="ScanVerdict.Clean"/>.</summary>
public interface IVirusScanner
{
    bool Enabled { get; }
    Task<ScanResult> ScanAsync(Stream content, CancellationToken ct = default);
}

public class DisabledVirusScanner : IVirusScanner
{
    public bool Enabled => false;
    public Task<ScanResult> ScanAsync(Stream content, CancellationToken ct = default) => Task.FromResult(ScanResult.Clean);
}

/// <summary>
/// ClamAV <c>clamd</c> klientas (INSTREAM protokolas). Nepasiekiamas clamd → <see cref="ScanVerdict.Unavailable"/>:
/// įkėlimas atmetamas (fail closed), o ne praleidžiamas netikrintas.
/// </summary>
public class ClamAvScanner(IOptions<AntivirusSettings> options, ILogger<ClamAvScanner> logger) : IVirusScanner
{
    private const int ChunkSize = 64 * 1024;
    private readonly AntivirusSettings settings = options.Value;

    public bool Enabled => true;

    public async Task<ScanResult> ScanAsync(Stream content, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(settings.Timeout);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(settings.Host, settings.Port, timeout.Token);
            await using var stream = client.GetStream();

            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), timeout.Token);
            var buffer = new byte[ChunkSize + 4];
            int read;
            while ((read = await content.ReadAsync(buffer.AsMemory(4, ChunkSize), timeout.Token)) > 0)
            {
                BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)read);
                await stream.WriteAsync(buffer.AsMemory(0, read + 4), timeout.Token);
            }
            await stream.WriteAsync(new byte[4], timeout.Token); // pabaiga: nulinio ilgio blokas

            var reply = await ReadReplyAsync(stream, timeout.Token);
            return Parse(reply);
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(e, "ClamAV ({Host}:{Port}) nepasiekiamas", settings.Host, settings.Port);
            return new ScanResult(ScanVerdict.Unavailable, Error: e.Message);
        }
    }

    /// <summary><c>stream: OK</c>, <c>stream: {parašas} FOUND</c> arba <c>... ERROR</c>.</summary>
    internal static ScanResult Parse(string reply)
    {
        reply = reply.TrimEnd('\0', '\n', ' ');
        if (reply.EndsWith(": OK", StringComparison.Ordinal)) return ScanResult.Clean;
        if (reply.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            var start = reply.IndexOf(": ", StringComparison.Ordinal);
            var signature = reply[(start + 2)..^" FOUND".Length];
            return new ScanResult(ScanVerdict.Infected, signature);
        }
        return new ScanResult(ScanVerdict.Unavailable, Error: reply);
    }

    public async Task<bool> PingAsync(CancellationToken ct)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(settings.Host, settings.Port, ct);
        await using var stream = client.GetStream();
        await stream.WriteAsync("zPING\0"u8.ToArray(), ct);
        return (await ReadReplyAsync(stream, ct)).TrimEnd('\0', '\n') == "PONG";
    }

    private static async Task<string> ReadReplyAsync(NetworkStream stream, CancellationToken ct)
    {
        var reply = new MemoryStream();
        var buffer = new byte[1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            reply.Write(buffer, 0, read);
            if (buffer[read - 1] == 0) break;
        }
        return Encoding.UTF8.GetString(reply.ToArray());
    }
}

/// <summary>clamd pasiekiamumas: nepasiekiamas – <c>Degraded</c> (API veikia, bet įkėlimai atmetami).</summary>
public class ClamAvHealthCheck(IVirusScanner scanner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (scanner is not ClamAvScanner clam) return HealthCheckResult.Healthy("Antivirusinis tikrinimas išjungtas.");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            return await clam.PingAsync(timeout.Token)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded("clamd neatsako PONG.");
        }
        catch (Exception e)
        {
            return HealthCheckResult.Degraded("clamd nepasiekiamas – dokumentų įkėlimas neveiks.", e);
        }
    }
}
