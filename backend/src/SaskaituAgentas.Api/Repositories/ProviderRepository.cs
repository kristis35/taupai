using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public class ProviderRepository(AppDbContext db) : IProviderRepository
{
    public async Task<IReadOnlyList<Provider>> GetActiveAsync(ContractCategory? category, CancellationToken ct = default)
    {
        var query = db.Providers.AsNoTracking().Where(p => p.IsActive);
        if (category is { } c)
            query = query.Where(p => p.Categories.Contains(c));
        return await query.OrderBy(p => p.Name).ToListAsync(ct);
    }

    public Task<Provider?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Providers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
}
