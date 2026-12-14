using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

/// <summary>Administravimo veiksmai (tik <c>Admin</c> vaidmeniui).</summary>
public interface IAdminService
{
    Task<AdminUserListResponse> ListUsersAsync(string? search, int skip, int take, CancellationToken ct = default);

    /// <summary>Pakeičia vartotojo sistemos vaidmenį. Administratorius negali atimti teisių pats sau.</summary>
    Task<ServiceResult<AdminUserResponse>> SetRoleAsync(Guid actorId, Guid userId, UpdateUserRoleRequest request, CancellationToken ct = default);

    /// <summary>Išjungia kito vartotojo MFA ir baigia jo sesijas.</summary>
    Task<ServiceResult<AdminUserResponse>> ResetMfaAsync(Guid actorId, Guid userId, CancellationToken ct = default);

    /// <summary>Klientų, sutarčių, užklausų ir sutaupymo skaičiai (ADM-01).</summary>
    Task<AdminDashboardResponse> GetDashboardAsync(CancellationToken ct = default);

    /// <summary>Klientų (namų ūkių) sąrašas (ADM-02).</summary>
    Task<AdminHouseholdListResponse> ListHouseholdsAsync(string? search, int skip, int take, CancellationToken ct = default);

    /// <summary>Kliento nariai, sutartys, dokumentai, užklausos ir rekomendacijos (ADM-02).</summary>
    Task<AdminHouseholdDetailResponse?> GetHouseholdAsync(Guid householdId, CancellationToken ct = default);
}
