using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace SaskaituAgentas.Api.Storage;

/// <summary>
/// Failų sistemos saugykla už žiniatinklio šaknies ribų. Katalogai kuriami tik savininkui (0700 Unix sistemose),
/// failai rašomi per laikiną failą, kad nebūtų pusiau įrašytų dokumentų.
/// </summary>
public partial class LocalDocumentStorage : IDocumentStorage
{
    private const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private readonly string root;

    public LocalDocumentStorage(IOptions<DocumentSettings> settings, IHostEnvironment env)
    {
        root = Path.GetFullPath(Path.Combine(env.ContentRootPath, settings.Value.StoragePath));
        CreatePrivateDirectory(root);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct = default)
    {
        var path = Resolve(key);
        CreatePrivateDirectory(Path.GetDirectoryName(path)!);

        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var file = new FileStream(temp, options))
            {
                await content.CopyToAsync(file, ct);
            }
            File.Move(temp, path, overwrite: false);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task DeletePrefixAsync(string prefix, CancellationToken ct = default)
    {
        var path = Resolve(prefix);
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        return Task.CompletedTask;
    }

    /// <summary>Paverčia raktą keliu ir užtikrina, kad jis lieka saugyklos šaknyje.</summary>
    private string Resolve(string key)
    {
        if (!KeyPattern().IsMatch(key))
            throw new ArgumentException($"Netinkamas saugyklos raktas: {key}", nameof(key));

        var path = Path.GetFullPath(Path.Combine(root, key));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException($"Raktas išeina už saugyklos ribų: {key}", nameof(key));
        return path;
    }

    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, PrivateDirectory);
    }

    [GeneratedRegex("^[a-z0-9]+(/[a-z0-9]+)*$")]
    private static partial Regex KeyPattern();
}
