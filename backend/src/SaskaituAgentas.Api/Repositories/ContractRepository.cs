using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public class ContractRepository(AppDbContext db) : IContractRepository
{
    public async Task<IReadOnlyList<ContractWithDocumentCount>> GetByHouseholdAsync(
        Guid householdId, ContractCategory? category = null, string? search = null, CancellationToken ct = default)
    {
        var query = db.Contracts.AsNoTracking().Where(c => c.HouseholdId == householdId);
        if (category is { } cat)
            query = query.Where(c => c.Category == cat);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = LikePattern.Contains(search);
            query = query.Where(c =>
                EF.Functions.ILike(c.ProviderName, pattern)
                || (c.PlanName != null && EF.Functions.ILike(c.PlanName, pattern))
                || (c.ContractNumber != null && EF.Functions.ILike(c.ContractNumber, pattern)));
        }

        return await query
            .OrderBy(c => c.Category).ThenBy(c => c.ProviderName).ThenBy(c => c.CreatedAt)
            .Select(c => new ContractWithDocumentCount(c, c.Documents.Count))
            .ToListAsync(ct);
    }

    public Task<Contract?> GetByIdAsync(Guid householdId, Guid contractId, CancellationToken ct = default) =>
        db.Contracts.FirstOrDefaultAsync(c => c.HouseholdId == householdId && c.Id == contractId, ct);

    public Task<Contract?> GetDetailAsync(Guid householdId, Guid contractId, CancellationToken ct = default) =>
        db.Contracts.AsNoTracking()
            .Include(c => c.Provider)
            .Include(c => c.Documents.OrderByDescending(d => d.CreatedAt)).ThenInclude(d => d.Extraction)
            .FirstOrDefaultAsync(c => c.HouseholdId == householdId && c.Id == contractId, ct);

    public Task<int> CountDocumentsAsync(Guid contractId, CancellationToken ct = default) =>
        db.Documents.CountAsync(d => d.ContractId == contractId, ct);

    public async Task AddAsync(Contract contract, CancellationToken ct = default) =>
        await db.Contracts.AddAsync(contract, ct);

    public void Remove(Contract contract) => db.Contracts.Remove(contract);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
