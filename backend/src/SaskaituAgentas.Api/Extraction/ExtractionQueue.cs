using System.Threading.Channels;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>Laukiančių ištraukimų eilė (atmintyje). Paleidus API iš naujo, neapdoroti ištraukimai įkeliami iš DB.</summary>
public interface IExtractionQueue
{
    void Enqueue(Guid extractionId);
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct);
}

public class ExtractionQueue : IExtractionQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(Guid extractionId) => _channel.Writer.TryWrite(extractionId);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
