using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>Fone apdoroja ištraukimų eilę (ne daugiau kaip <see cref="AiSettings.MaxConcurrency"/> vienu metu).</summary>
public class ExtractionWorker(
    IExtractionQueue queue,
    IServiceScopeFactory scopes,
    IOptions<AiSettings> settings,
    ILogger<ExtractionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnfinishedAsync(stoppingToken);

        await Parallel.ForEachAsync(
            queue.ReadAllAsync(stoppingToken),
            new ParallelOptions { MaxDegreeOfParallelism = settings.Value.MaxConcurrency, CancellationToken = stoppingToken },
            async (id, ct) =>
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<ExtractionProcessor>().ProcessAsync(id, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // Stabdoma – ištraukimas liks Processing ir bus pakartotas kito paleidimo metu.
                }
                catch (Exception e)
                {
                    logger.LogError(e, "Netikėta klaida apdorojant ištraukimą {ExtractionId}", id);
                }
            });
    }

    /// <summary>Po API paleidimo iš naujo – į eilę grąžinami nebaigti ištraukimai.</summary>
    private async Task RequeueUnfinishedAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ids = await db.DocumentExtractions
                .Where(e => e.Status == ExtractionStatus.Pending || e.Status == ExtractionStatus.Processing)
                .OrderBy(e => e.UpdatedAt)
                .Select(e => e.Id)
                .ToListAsync(ct);
            foreach (var id in ids) queue.Enqueue(id);
            if (ids.Count > 0)
                logger.LogInformation("Į eilę grąžinta nebaigtų ištraukimų: {Count}", ids.Count);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Pvz. DB dar nepasiekiama – nauji ištraukimai vis tiek bus apdorojami.
            logger.LogWarning(e, "Nepavyko įkelti nebaigtų ištraukimų");
        }
    }
}
