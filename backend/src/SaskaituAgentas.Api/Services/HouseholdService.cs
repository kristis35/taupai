using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Services;

public class HouseholdService(
    IHouseholdRepository households,
    IUserRepository users,
    IDocumentStorage documentStorage,
    ILogger<HouseholdService> logger) : IHouseholdService
{
    public async Task<HouseholdResponse?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await households.GetByIdAsync(id, ct) is { } h ? HouseholdResponse.From(h) : null;

    public async Task<HouseholdResponse?> UpdateAsync(Guid id, UpdateHouseholdRequest request, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(id, ct);
        if (household is null) return null;

        household.Name = request.Name.Trim();
        household.City = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        household.ResidentCount = request.ResidentCount;
        if (request.RenewalReminderDays is { } days) household.RenewalReminderDays = days;
        await households.SaveChangesAsync(ct);
        return HouseholdResponse.From(household);
    }

    public async Task<IReadOnlyList<HouseholdMemberResponse>> GetMembersAsync(Guid id, CancellationToken ct = default) =>
        (await users.ListByHouseholdAsync(id, ct)).Select(HouseholdMemberResponse.From).ToList();

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(id, ct);
        if (household is null) return false;

        households.Remove(household);
        await households.SaveChangesAsync(ct);

        // Dokumentų įrašai ištrinti kaskadiškai – pašaliname ir pačius failus.
        try
        {
            await documentStorage.DeletePrefixAsync($"{id:N}", CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Nepavyko ištrinti namų ūkio {HouseholdId} dokumentų failų", id);
        }
        return true;
    }
}
