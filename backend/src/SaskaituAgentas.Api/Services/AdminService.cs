using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class AdminService(IUserRepository users, IHouseholdRepository households, ILogger<AdminService> logger) : IAdminService
{
    public async Task<AdminUserListResponse> ListUsersAsync(string? search, int skip, int take, CancellationToken ct = default)
    {
        var (items, total) = await users.SearchAsync(search, Math.Max(0, skip), Math.Clamp(take, 1, 100), ct);
        return new AdminUserListResponse(items.Select(AdminUserResponse.From).ToList(), total);
    }

    public async Task<ServiceResult<AdminUserResponse>> SetRoleAsync(
        Guid actorId, Guid userId, UpdateUserRoleRequest request, CancellationToken ct = default)
    {
        if (actorId == userId && request.Role != UserRole.Admin)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.Validation, "Negalite atimti administratoriaus teisių patys sau.");

        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        if (user.Role != request.Role)
        {
            user.Role = request.Role;
            await users.SaveChangesAsync(ct);
            logger.LogInformation("Administratorius {ActorId} pakeitė vartotojo {UserId} vaidmenį į {Role}", actorId, userId, request.Role);
        }

        user.Household = await households.GetByIdAsync(user.HouseholdId, ct);
        return ServiceResult<AdminUserResponse>.Ok(AdminUserResponse.From(user));
    }
}
