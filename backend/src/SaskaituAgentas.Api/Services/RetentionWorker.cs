using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Services;

/// <summary>Duomenų saugojimo terminai (žr. <c>docs/duomenu-saugojimas.md</c>).</summary>
public class RetentionSettings
{
    public const string Section = "Retention";

    public bool Enabled { get; set; } = true;
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>Pasibaigę / atšaukti sesijų žetonai ištrinami po tiek dienų.</summary>
    [Range(1, 365)] public int SessionTokenDays { get; set; } = 30;

    /// <summary>Panaudotos / pasibaigusios slaptažodžio atkūrimo nuorodos ištrinamos po tiek dienų.</summary>
    [Range(1, 365)] public int PasswordResetTokenDays { get; set; } = 7;

    /// <summary>
    /// Neaktyvios paskyros (nesijungta tiek mėnesių) ištrinamos kartu su namų ūkiu. 0 – išjungta.
    /// Prieš įjungiant reikia teisininko patvirtinto termino ir įspėjimo laiško (el. laiškų siuntimas dar neprijungtas).
    /// </summary>
    [Range(0, 120)] public int InactiveAccountMonths { get; set; }
}

/// <summary>Periodiškai šalina duomenis, kurių saugojimo terminas baigėsi.</summary>
public class RetentionWorker(
    IServiceScopeFactory scopes,
    IOptions<RetentionSettings> options,
    TimeProvider clock,
    ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled) return;

        // Pirmas paleidimas šiek tiek vėliau – kad netrukdytų startui ir migracijoms.
        try { await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(settings.Interval, clock);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Duomenų saugojimo terminų valymas nepavyko");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    public async Task<RetentionReport> RunOnceAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IDocumentStorage>();

        var tokenCutoff = now.AddDays(-settings.SessionTokenDays);
        var sessions = await db.RefreshTokens
            .Where(t => t.ExpiresAt < tokenCutoff || (t.RevokedAt != null && t.RevokedAt < tokenCutoff))
            .ExecuteDeleteAsync(ct);

        var resetCutoff = now.AddDays(-settings.PasswordResetTokenDays);
        var resets = await db.PasswordResetTokens
            .Where(t => t.ExpiresAt < resetCutoff || (t.UsedAt != null && t.UsedAt < resetCutoff))
            .ExecuteDeleteAsync(ct);

        var households = 0;
        if (settings.InactiveAccountMonths > 0)
        {
            var inactiveCutoff = now.AddMonths(-settings.InactiveAccountMonths);
            // Namų ūkiai, kurių nė vienas narys nesijungė nuo ribos ir kurie neturi vykdomų keitimo užklausų.
            var candidates = await db.Households
                .Where(h => h.Members.All(m => (m.LastLoginAt ?? m.CreatedAt) < inactiveCutoff))
                .Where(h => !db.SwitchRequests.Any(r => r.HouseholdId == h.Id
                    && r.Status != Models.SwitchRequestStatus.Completed && r.Status != Models.SwitchRequestStatus.Cancelled))
                .Where(h => !h.Members.Any(m => m.Role == Models.UserRole.Admin))
                .Select(h => h.Id)
                .Take(100)
                .ToListAsync(ct);
            foreach (var id in candidates)
            {
                await db.Households.Where(h => h.Id == id).ExecuteDeleteAsync(ct);
                await storage.DeletePrefixAsync($"{id:N}", CancellationToken.None);
                households++;
            }
        }

        var report = new RetentionReport(sessions, resets, households);
        if (sessions + resets + households > 0)
            logger.LogInformation("Saugojimo terminai: ištrinta sesijų žetonų {Sessions}, atkūrimo nuorodų {Resets}, neaktyvių namų ūkių {Households}",
                sessions, resets, households);
        return report;
    }
}

public record RetentionReport(int SessionTokens, int PasswordResetTokens, int InactiveHouseholds);
