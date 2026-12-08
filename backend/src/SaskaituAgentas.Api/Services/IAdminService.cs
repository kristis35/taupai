using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

/// <summary>Administravimo veiksmai (tik <c>Admin</c> vaidmeniui).</summary>
public interface IAdminService
{
    Task<AdminUserListResponse> ListUsersAsync(string? search, int skip, int take, CancellationToken ct = default);

    /// <summary>Pakeičia vartotojo sistemos vaidmenį. Administratorius negali atimti teisių pats sau.</summary>
    Task<ServiceResult<AdminUserResponse>> SetRoleAsync(Guid actorId, Guid userId, UpdateUserRoleRequest request, CancellationToken ct = default);
}
