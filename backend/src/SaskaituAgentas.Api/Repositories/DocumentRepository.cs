using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public async Task<IReadOnlyList<Document>> GetByHouseholdAsync(Guid householdId, Guid? contractId = null, CancellationToken ct = default)
    {
        var query = db.Documents.AsNoTracking().Where(d => d.HouseholdId == householdId);
        if (contractId is { } id)
            query = query.Where(d => d.ContractId == id);
        return await query.OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
    }

    public Task<Document?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default) =>
        db.Documents.FirstOrDefaultAsync(d => d.HouseholdId == householdId && d.Id == documentId, ct);

    public Task<Document?> GetByIdAsync(Guid documentId, CancellationToken ct = default) =>
        db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct);

    public Task<bool> ContractExistsAsync(Guid householdId, Guid contractId, CancellationToken ct = default) =>
        db.Contracts.AnyAsync(c => c.HouseholdId == householdId && c.Id == contractId, ct);

    public async Task AddAsync(Document document, CancellationToken ct = default) =>
        await db.Documents.AddAsync(document, ct);

    public void Remove(Document document) => db.Documents.Remove(document);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
