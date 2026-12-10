namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Signalas fono darbuotojams, kad atsirado nauja užduotis. Pačios užduotys saugomos DB
/// (<c>document_extractions</c>), todėl signalas neprivalomas: be jo užduotis paimama per
/// <see cref="AiSettings.PollInterval"/>, o paleidus API iš naujo niekas neprarandama.
/// </summary>
public interface IExtractionQueue
{
    /// <summary>Pažadina laukiantį darbuotoją (to paties proceso).</summary>
    void Notify();

    /// <summary>Laukia signalo arba <paramref name="timeout"/>.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken ct);
}

public sealed class ExtractionQueue : IExtractionQueue, IDisposable
{
    // Ribojama, kad daug signalų iš eilės nepažadintų darbuotojų be reikalo.
    private const int MaxPendingSignals = 16;
    private readonly SemaphoreSlim _signal = new(0, MaxPendingSignals);

    public void Notify()
    {
        try
        {
            _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // Darbuotojai ir taip bus pažadinti.
        }
    }

    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);

    public void Dispose() => _signal.Dispose();
}
