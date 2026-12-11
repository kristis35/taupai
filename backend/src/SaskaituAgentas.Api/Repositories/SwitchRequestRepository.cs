using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

/// <summary>Keitimo užklausos su būsenų eiga ir sutikimais.</summary>
public interface ISwitchRequestRepository
{
    void Add(SwitchRequest request);

    /// <summary>Namų ūkio užklausos (naujausios pirmos), su būsenų eiga; neprivaloma – tik vienos sutarties.</summary>
    Task<IReadOnlyList<SwitchRequest>> ListByHouseholdAsync(Guid householdId, Guid? contractId, CancellationToken ct = default);

    /// <summary>Užklausa su eiga ir sutikimais (sekama pakeitimams).</summary>
    Task<SwitchRequest?> GetAsync(Guid householdId, Guid id, CancellationToken ct = default);

    Task<bool> HasOpenForContractAsync(Guid contractId, CancellationToken ct = default);

    /// <summary>Visų namų ūkių užklausos administratoriui (seniausios atviros pirmos).</summary>
    Task<IReadOnlyList<SwitchRequest>> ListAllAsync(SwitchRequestStatus? status, CancellationToken ct = default);

    /// <summary>Užklausa su namų ūkiu, eiga, sutikimais ir vidinėmis pastabomis (sekama).</summary>
    Task<SwitchRequest?> GetForAdminAsync(Guid id, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}

public class SwitchRequestRepository(AppDbContext db) : ISwitchRequestRepository
{
    public void Add(SwitchRequest request) => db.SwitchRequests.Add(request);

    public async Task<IReadOnlyList<SwitchRequest>> ListByHouseholdAsync(
        Guid householdId, Guid? contractId, CancellationToken ct = default)
    {
        var query = db.SwitchRequests.AsNoTracking().Include(r => r.StatusChanges)
            .Where(r => r.HouseholdId == householdId);
        if (contractId is { } id) query = query.Where(r => r.ContractId == id);
        return await query.OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
    }

    public Task<SwitchRequest?> GetAsync(Guid householdId, Guid id, CancellationToken ct = default) =>
        db.SwitchRequests.Include(r => r.StatusChanges).Include(r => r.Authorizations).AsSplitQuery()
            .FirstOrDefaultAsync(r => r.HouseholdId == householdId && r.Id == id, ct);

    public Task<bool> HasOpenForContractAsync(Guid contractId, CancellationToken ct = default) =>
        db.SwitchRequests.AnyAsync(r => r.ContractId == contractId
            && r.Status != SwitchRequestStatus.Completed && r.Status != SwitchRequestStatus.Cancelled, ct);

    public async Task<IReadOnlyList<SwitchRequest>> ListAllAsync(SwitchRequestStatus? status, CancellationToken ct = default)
    {
        var query = db.SwitchRequests.AsNoTracking().Include(r => r.Household).Include(r => r.StatusChanges).AsSplitQuery();
        if (status is { } s) query = query.Where(r => r.Status == s);
        return await query
            .OrderBy(r => r.Status == SwitchRequestStatus.Completed || r.Status == SwitchRequestStatus.Cancelled)
            .ThenBy(r => r.CreatedAt)
            .Take(500)
            .ToListAsync(ct);
    }

    public Task<SwitchRequest?> GetForAdminAsync(Guid id, CancellationToken ct = default) =>
        db.SwitchRequests.Include(r => r.Household).Include(r => r.StatusChanges).Include(r => r.Authorizations)
            .Include(r => r.Notes)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
