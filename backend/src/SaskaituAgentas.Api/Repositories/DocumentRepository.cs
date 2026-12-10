using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public async Task<IReadOnlyList<Document>> GetByHouseholdAsync(Guid householdId, Guid? contractId = null, CancellationToken ct = default)
    {
        var query = db.Documents.AsNoTracking().Include(d => d.Extraction).Where(d => d.HouseholdId == householdId);
        if (contractId is { } id)
            query = query.Where(d => d.ContractId == id);
        return await query.OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
    }

    public Task<Document?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default) =>
        db.Documents.Include(d => d.Extraction).ThenInclude(e => e!.VerifiedByUser).Include(d => d.Contract).FirstOrDefaultAsync(d => d.HouseholdId == householdId && d.Id == documentId, ct);

    public Task<Document?> GetByIdAsync(Guid documentId, CancellationToken ct = default) =>
        db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct);

    public Task<bool> ContractExistsAsync(Guid householdId, Guid contractId, CancellationToken ct = default) =>
        db.Contracts.AnyAsync(c => c.HouseholdId == householdId && c.Id == contractId, ct);

    public async Task<IReadOnlyList<DocumentExtraction>> GetExtractionsAsync(Guid householdId, CancellationToken ct = default) =>
        await db.DocumentExtractions.AsNoTracking()
            .Include(e => e.Document!).ThenInclude(d => d.Contract)
            .Where(e => e.Document!.HouseholdId == householdId)
            .OrderByDescending(e => e.UpdatedAt)
            .ToListAsync(ct);

    public Task<int> CancelPendingExtractionAsync(Guid extractionId, string error, CancellationToken ct = default) =>
        db.DocumentExtractions
            .Where(e => e.Id == extractionId && e.Status == ExtractionStatus.Pending)
            .ExecuteUpdateAsync(u => u
                .SetProperty(e => e.Status, ExtractionStatus.Failed)
                .SetProperty(e => e.ErrorCode, ExtractionErrorCode.Cancelled)
                .SetProperty(e => e.Error, error)
                .SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null)
                .SetProperty(e => e.CompletedAt, DateTimeOffset.UtcNow)
                .SetProperty(e => e.UpdatedAt, DateTimeOffset.UtcNow), ct);

    public async Task AddExtractionAsync(DocumentExtraction extraction, CancellationToken ct = default) =>
        await db.DocumentExtractions.AddAsync(extraction, ct);

    public async Task AddAsync(Document document, CancellationToken ct = default) =>
        await db.Documents.AddAsync(document, ct);

    public void Remove(Document document) => db.Documents.Remove(document);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
