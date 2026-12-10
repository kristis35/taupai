using Microsoft.Extensions.Options;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Fono darbuotojai (<see cref="AiSettings.MaxConcurrency"/>), kurie ima laukiančias dokumentų apdorojimo užduotis
/// iš DB (<see cref="ExtractionProcessor.ClaimNextAsync"/>) ir jas vykdo. Užduotis rezervuojama DB lygiu, todėl
/// galima paleisti kelias API kopijas; nukritusios kopijos užduotis perimama pasibaigus rezervacijai.
/// </summary>
public class ExtractionWorker(
    IExtractionQueue queue,
    IServiceScopeFactory scopes,
    IOptions<AiSettings> settings,
    ILogger<ExtractionWorker> logger) : BackgroundService
{
    private readonly AiSettings _settings = settings.Value;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(Enumerable.Range(0, _settings.MaxConcurrency).Select(_ => RunAsync(stoppingToken)));

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<ExtractionProcessor>();
                if (await processor.ClaimNextAsync(stoppingToken) is { } id)
                    await processor.ProcessAsync(id, stoppingToken);
                else
                    await queue.WaitAsync(_settings.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // Stabdoma – nebaigta užduotis grąžinta į eilę (žr. ExtractionProcessor).
            }
            catch (Exception e)
            {
                // Pvz. DB laikinai nepasiekiama – bandome vėl po pauzės.
                logger.LogWarning(e, "Dokumentų apdorojimo eilės klaida");
                try
                {
                    await Task.Delay(_settings.PollInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
