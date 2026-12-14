using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Auth;

/// <summary>Išduoda sesiją: prieigos JWT ir atnaujinimo žetoną (DB – tik maiša). Išsaugo kviečiantis kodas.</summary>
public interface ISessionIssuer
{
    Task<AuthSession> IssueAsync(User user, bool mfaAuthenticated, CancellationToken ct = default);
}

public class SessionIssuer(
    IUserRepository users,
    ITokenService tokens,
    IOptions<JwtSettings> jwtOptions,
    IOptions<MfaSettings> mfaOptions,
    TimeProvider clock) : ISessionIssuer
{
    public async Task<AuthSession> IssueAsync(User user, bool mfaAuthenticated, CancellationToken ct = default)
    {
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user, mfaAuthenticated);
        var (refreshToken, refreshHash) = tokens.CreateOpaqueToken();
        var refreshExpires = clock.GetUtcNow().AddDays(jwtOptions.Value.RefreshTokenDays);

        await users.AddRefreshTokenAsync(new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpires,
            MfaAuthenticated = mfaAuthenticated,
        }, ct);

        return new AuthSession(accessToken, accessExpires, refreshToken, refreshExpires,
            UserResponse.From(user).ForSession(mfaAuthenticated, mfaOptions.Value.RequiredForAdmins));
    }
}
