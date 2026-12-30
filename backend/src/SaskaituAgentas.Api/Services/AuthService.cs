using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Legal;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class AuthService(
    IUserRepository users,
    IHouseholdRepository households,
    ITokenService tokens,
    ISessionIssuer sessions,
    MfaProtection mfa,
    IPasswordHasher<User> hasher,
    IEmailSender email,
    IOptions<PasswordResetSettings> resetOptions,
    IOptions<AdminSettings> adminOptions,
    IOptions<SessionCookieSettings> cookieOptions,
    IOptions<MfaSettings> mfaOptions,
    IOptions<LockoutSettings> lockoutOptions,
    IHouseholdMembersService members,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Neteisingas el. paštas arba slaptažodis.";
    private const string InvalidMfaCode = "Neteisingas patvirtinimo kodas.";
    private const string MfaChallengeExpired = "Patvirtinimo laikas baigėsi. Prisijunkite iš naujo.";
    private const string InvalidRefreshToken = "Sesija nebegalioja. Prisijunkite iš naujo.";
    private const string EmailTaken = "Vartotojas su šiuo el. paštu jau egzistuoja.";

    // Naudojamas, kai vartotojas nerastas, kad atsakymo laikas neišduotų, ar el. paštas registruotas.
    private static readonly Lazy<string> DummyHash =
        new(() => new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString()));

    public async Task<ServiceResult<AuthSession>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (!request.AcceptTerms)
            return ServiceResult<AuthSession>.Fail(ServiceError.Validation,
                "Norint registruotis reikia sutikti su paslaugų sąlygomis ir privatumo politika.");

        var normalizedEmail = Normalize(request.Email);
        if (await users.EmailExistsAsync(normalizedEmail, ct))
            return ServiceResult<AuthSession>.Fail(ServiceError.Conflict, EmailTaken);

        var fullName = request.FullName.Trim();
        HouseholdInvitation? invitation = null;
        if (!string.IsNullOrWhiteSpace(request.InvitationToken))
        {
            var found = await members.GetForRegistrationAsync(request.InvitationToken, normalizedEmail, ct);
            if (!found.IsSuccess) return ServiceResult<AuthSession>.Fail(found.Error, found.Message!);
            invitation = found.Value!;
        }

        var household = invitation is not null ? null : new Household
        {
            Id = Guid.CreateVersion7(),
            Name = string.IsNullOrWhiteSpace(request.HouseholdName) ? $"{fullName} namų ūkis" : request.HouseholdName.Trim(),
        };
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = normalizedEmail,
            FullName = fullName,
            PasswordHash = "",
            HouseholdId = invitation?.HouseholdId ?? household!.Id,
            HouseholdRole = invitation?.Role ?? HouseholdRole.Owner,
            Role = adminOptions.Value.IsAdminEmail(normalizedEmail) ? UserRole.Admin : UserRole.Customer,
            LastLoginAt = clock.GetUtcNow(),
            TermsAcceptedAt = clock.GetUtcNow(),
            TermsVersion = LegalDocuments.Version,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);

        if (household is not null) await households.AddAsync(household, ct);
        if (invitation is not null)
        {
            // Kvietimas tame pačiame kontekste (scoped DbContext) – pažymimas kartu su vartotojo sukūrimu.
            invitation.AcceptedAt = clock.GetUtcNow();
            invitation.AcceptedByUserId = user.Id;
        }
        await users.AddAsync(user, ct);
        var response = await sessions.IssueAsync(user, mfaAuthenticated: false, ct);

        try
        {
            await users.SaveChangesAsync(ct); // namų ūkis, vartotojas ir žetonas – viena transakcija
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceResult<AuthSession>.Fail(ServiceError.Conflict, EmailTaken);
        }

        // CreatedAt nustatomas išsaugant, todėl vartotojo duomenis perskaitome po SaveChanges.
        return ServiceResult<AuthSession>.Ok(response with { User = response.User with { CreatedAt = user.CreatedAt } });
    }

    public async Task<ServiceResult<LoginOutcome>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByEmailAsync(Normalize(request.Email), ct);
        if (user is null)
        {
            hasher.VerifyHashedPassword(null!, DummyHash.Value, request.Password);
            return ServiceResult<LoginOutcome>.Fail(ServiceError.Unauthorized, InvalidCredentials);
        }
        if (IsLockedOut(user, now) is { } locked)
            return ServiceResult<LoginOutcome>.Fail(ServiceError.TooManyRequests, locked);

        var verification = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            await RegisterFailureAsync(user, now, ct);
            return ServiceResult<LoginOutcome>.Fail(ServiceError.Unauthorized, InvalidCredentials);
        }
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        if (user.Role != UserRole.Admin && adminOptions.Value.IsAdminEmail(user.Email))
        {
            logger.LogInformation("Vartotojui {UserId} suteiktas Admin vaidmuo (Admin:Emails)", user.Id);
            user.Role = UserRole.Admin;
        }

        if (user.MfaEnabled)
        {
            // Slaptažodis teisingas, bet sesija išduodama tik po MFA kodo. Klaidų skaitiklio dar nenuliname.
            await users.SaveChangesAsync(ct);
            return ServiceResult<LoginOutcome>.Ok(new LoginOutcome(null, user.Id));
        }

        user.FailedLoginCount = 0;
        user.LockoutEndsAt = null;
        user.LastLoginAt = now;
        var response = await sessions.IssueAsync(user, mfaAuthenticated: false, ct);
        await users.SaveChangesAsync(ct);
        return ServiceResult<LoginOutcome>.Ok(new LoginOutcome(response, null));
    }

    public async Task<ServiceResult<AuthSession>> VerifyMfaLoginAsync(Guid userId, string code, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || !user.MfaEnabled)
            return ServiceResult<AuthSession>.Fail(ServiceError.Unauthorized, MfaChallengeExpired);
        if (IsLockedOut(user, now) is { } locked)
            return ServiceResult<AuthSession>.Fail(ServiceError.TooManyRequests, locked);

        if (!TryConsumeMfaCode(user, code, now))
        {
            await RegisterFailureAsync(user, now, ct);
            return ServiceResult<AuthSession>.Fail(ServiceError.Validation, InvalidMfaCode);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndsAt = null;
        user.LastLoginAt = now;
        var response = await sessions.IssueAsync(user, mfaAuthenticated: true, ct);
        await users.SaveChangesAsync(ct);
        return ServiceResult<AuthSession>.Ok(response);
    }

    public async Task<ServiceResult<MfaStatusResponse>> GetMfaStatusAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return ServiceResult<MfaStatusResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        return ServiceResult<MfaStatusResponse>.Ok(new MfaStatusResponse(
            user.MfaEnabled, user.MfaEnabledAt, user.MfaRecoveryCodeHashes.Count,
            user.Role == UserRole.Admin && mfaOptions.Value.RequiredForAdmins));
    }

    public async Task<ServiceResult<MfaSetupResponse>> BeginMfaSetupAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return ServiceResult<MfaSetupResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        if (user.MfaEnabled)
            return ServiceResult<MfaSetupResponse>.Fail(ServiceError.Conflict, "Dviejų veiksnių autentifikacija jau įjungta.");

        var secret = Totp.NewSecret();
        user.MfaPendingSecret = mfa.ProtectSecret(secret);
        await users.SaveChangesAsync(ct);
        return ServiceResult<MfaSetupResponse>.Ok(new MfaSetupResponse(
            Totp.ToBase32(secret), Totp.ProvisioningUri(mfaOptions.Value.Issuer, user.Email, secret)));
    }

    public async Task<ServiceResult<MfaEnableResult>> EnableMfaAsync(Guid userId, string code, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return ServiceResult<MfaEnableResult>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        if (user.MfaEnabled)
            return ServiceResult<MfaEnableResult>.Fail(ServiceError.Conflict, "Dviejų veiksnių autentifikacija jau įjungta.");
        if (user.MfaPendingSecret is null)
            return ServiceResult<MfaEnableResult>.Fail(ServiceError.Validation, "Pirmiausia pradėkite nustatymą.");

        var secret = mfa.UnprotectSecret(user.MfaPendingSecret);
        if (Totp.Verify(secret, code, now) is not { } step)
            return ServiceResult<MfaEnableResult>.Fail(ServiceError.Validation, InvalidMfaCode);

        user.MfaSecret = user.MfaPendingSecret;
        user.MfaPendingSecret = null;
        user.MfaEnabledAt = now;
        user.MfaLastUsedStep = step;
        var codes = NewRecoveryCodes(user);

        // Visos kitos (be MFA) sesijos baigiamos; šiai išduodama nauja, jau patvirtinta antruoju veiksniu.
        await users.RevokeAllRefreshTokensAsync(user.Id, now, ct);
        var session = await sessions.IssueAsync(user, mfaAuthenticated: true, ct);
        await users.SaveChangesAsync(ct);
        logger.LogInformation("Vartotojas {UserId} įjungė MFA", user.Id);
        return ServiceResult<MfaEnableResult>.Ok(new MfaEnableResult(codes, session));
    }

    public async Task<ServiceResult<AuthSession>> DisableMfaAsync(Guid userId, MfaDisableRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return ServiceResult<AuthSession>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        if (!user.MfaEnabled)
            return ServiceResult<AuthSession>.Fail(ServiceError.Validation, "Dviejų veiksnių autentifikacija neįjungta.");
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed
            || !TryConsumeMfaCode(user, request.Code, now))
        {
            await RegisterFailureAsync(user, now, ct);
            return ServiceResult<AuthSession>.Fail(ServiceError.Validation, "Neteisingas slaptažodis arba patvirtinimo kodas.");
        }

        ClearMfa(user);
        await users.RevokeAllRefreshTokensAsync(user.Id, now, ct);
        var session = await sessions.IssueAsync(user, mfaAuthenticated: false, ct);
        await users.SaveChangesAsync(ct);
        logger.LogInformation("Vartotojas {UserId} išjungė MFA", user.Id);
        return ServiceResult<AuthSession>.Ok(session);
    }

    public async Task<ServiceResult<MfaRecoveryCodesResponse>> RegenerateRecoveryCodesAsync(Guid userId, string code, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return ServiceResult<MfaRecoveryCodesResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        if (!user.MfaEnabled)
            return ServiceResult<MfaRecoveryCodesResponse>.Fail(ServiceError.Validation, "Dviejų veiksnių autentifikacija neįjungta.");
        if (!TryConsumeMfaCode(user, code, now, allowRecoveryCode: false))
        {
            await RegisterFailureAsync(user, now, ct);
            return ServiceResult<MfaRecoveryCodesResponse>.Fail(ServiceError.Validation, InvalidMfaCode);
        }

        var codes = NewRecoveryCodes(user);
        await users.SaveChangesAsync(ct);
        return ServiceResult<MfaRecoveryCodesResponse>.Ok(new MfaRecoveryCodesResponse(codes, null));
    }

    /// <summary>Išjungia MFA (pvz. administratorius, kai vartotojas prarado telefoną ir atsarginius kodus).</summary>
    internal static void ClearMfa(User user)
    {
        user.MfaSecret = null;
        user.MfaPendingSecret = null;
        user.MfaEnabledAt = null;
        user.MfaLastUsedStep = null;
        user.MfaRecoveryCodeHashes = [];
    }

    private List<string> NewRecoveryCodes(User user)
    {
        var codes = Enumerable.Range(0, mfaOptions.Value.RecoveryCodeCount).Select(_ => MfaProtection.NewRecoveryCode()).ToList();
        user.MfaRecoveryCodeHashes = codes.Select(MfaProtection.HashRecoveryCode).ToList();
        return codes;
    }

    /// <summary>TOTP kodas (vienkartinis – tas pats laiko žingsnis antrą kartą nepriimamas) arba atsarginis kodas.</summary>
    private bool TryConsumeMfaCode(User user, string code, DateTimeOffset now, bool allowRecoveryCode = true)
    {
        if (user.MfaSecret is null) return false;

        if (Totp.Verify(mfa.UnprotectSecret(user.MfaSecret), code, now) is { } step)
        {
            if (user.MfaLastUsedStep is { } last && step <= last) return false;
            user.MfaLastUsedStep = step;
            return true;
        }

        if (!allowRecoveryCode || !MfaProtection.LooksLikeRecoveryCode(code)) return false;
        var hash = MfaProtection.HashRecoveryCode(code);
        if (!user.MfaRecoveryCodeHashes.Contains(hash)) return false;
        user.MfaRecoveryCodeHashes = user.MfaRecoveryCodeHashes.Where(h => h != hash).ToList();
        logger.LogWarning("Vartotojas {UserId} prisijungė atsarginiu MFA kodu; liko {Left}", user.Id, user.MfaRecoveryCodeHashes.Count);
        return true;
    }

    private string? IsLockedOut(User user, DateTimeOffset now)
    {
        if (user.LockoutEndsAt is not { } until || until <= now) return null;
        var minutes = (int)Math.Ceiling((until - now).TotalMinutes);
        return $"Per daug nesėkmingų bandymų. Paskyra laikinai užrakinta – bandykite po {minutes} min.";
    }

    private async Task RegisterFailureAsync(User user, DateTimeOffset now, CancellationToken ct)
    {
        var settings = lockoutOptions.Value;
        user.FailedLoginCount++;
        if (user.FailedLoginCount >= settings.MaxFailedAttempts)
        {
            user.LockoutEndsAt = now.AddMinutes(settings.LockoutMinutes);
            user.FailedLoginCount = 0;
            logger.LogWarning("Paskyra {UserId} užrakinta {Minutes} min. po nesėkmingų bandymų", user.Id, settings.LockoutMinutes);
        }
        await users.SaveChangesAsync(ct);
    }

    public async Task<ServiceResult<AuthSession>> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var stored = await users.GetRefreshTokenAsync(tokens.Hash(refreshToken), ct);
        if (stored?.User is null)
            return ServiceResult<AuthSession>.Fail(ServiceError.Unauthorized, InvalidRefreshToken);

        if (stored.RevokedAt is { } revokedAt)
        {
            // Ką tik rotuotas žetonas – greičiausiai lygiagreti užklausa (kelios kortelės dalijasi slapuku).
            // Naujas slapukas jau nustatytas kitu atsakymu, todėl tik atmetame, sesijų neatšaukdami.
            if (now - revokedAt <= TimeSpan.FromSeconds(cookieOptions.Value.RefreshReuseGraceSeconds))
                return ServiceResult<AuthSession>.Fail(ServiceError.Unauthorized, InvalidRefreshToken);

            // Jau panaudotas (rotuotas) žetonas pateiktas dar kartą – galimai pavogtas. Uždarome visas sesijas.
            logger.LogWarning("Pakartotinai panaudotas atšauktas atnaujinimo žetonas, vartotojas {UserId}", stored.UserId);
            await users.RevokeAllRefreshTokensAsync(stored.UserId, now, ct);
            return ServiceResult<AuthSession>.Fail(ServiceError.Unauthorized, InvalidRefreshToken);
        }
        if (!stored.IsActive(now))
            return ServiceResult<AuthSession>.Fail(ServiceError.Unauthorized, InvalidRefreshToken);

        stored.RevokedAt = now;
        var response = await sessions.IssueAsync(stored.User, stored.MfaAuthenticated && stored.User.MfaEnabled, ct);
        await users.SaveChangesAsync(ct);
        return ServiceResult<AuthSession>.Ok(response);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var stored = await users.GetRefreshTokenAsync(tokens.Hash(refreshToken), ct);
        if (stored is null || stored.RevokedAt is not null) return;

        stored.RevokedAt = clock.GetUtcNow();
        await users.SaveChangesAsync(ct);
    }

    public async Task ForgotPasswordAsync(string emailAddress, CancellationToken ct = default)
    {
        var user = await users.GetByEmailAsync(Normalize(emailAddress), ct);
        if (user is null) return;

        var now = clock.GetUtcNow();
        var settings = resetOptions.Value;
        await users.InvalidatePasswordResetTokensAsync(user.Id, now, ct); // galioja tik naujausia nuoroda

        var (token, hash) = tokens.CreateOpaqueToken();
        await users.AddPasswordResetTokenAsync(new PasswordResetToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAt = now.AddMinutes(settings.TokenMinutes),
        }, ct);
        await users.SaveChangesAsync(ct);

        var link = $"{settings.ResetUrl}?token={Uri.EscapeDataString(token)}";
        await email.SendAsync(
            user.Email,
            "Slaptažodžio atkūrimas – SąskaitųAgentas.lt",
            $"""
            Sveiki, {user.FullName},

            gavome prašymą atkurti jūsų slaptažodį. Naują slaptažodį galite nustatyti čia:
            {link}

            Nuoroda galioja {settings.TokenMinutes} min. Jei to neprašėte, šį laišką tiesiog ignoruokite.
            """,
            ct);
    }

    public async Task<ServiceResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var stored = await users.GetPasswordResetTokenAsync(tokens.Hash(request.Token), ct);
        if (stored?.User is null || !stored.IsUsable(now))
            return ServiceResult<bool>.Fail(ServiceError.Validation, "Atkūrimo nuoroda neteisinga arba nebegalioja.");

        stored.UsedAt = now;
        stored.User.PasswordHash = hasher.HashPassword(stored.User, request.NewPassword);
        await users.SaveChangesAsync(ct);
        await users.RevokeAllRefreshTokensAsync(stored.UserId, now, ct); // atsijungti visuose įrenginiuose
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<UserResponse?> GetUserAsync(Guid userId, bool mfaAuthenticated, CancellationToken ct = default) =>
        await users.GetByIdAsync(userId, ct) is { } u
            ? UserResponse.From(u).ForSession(mfaAuthenticated, mfaOptions.Value.RequiredForAdmins)
            : null;

    public async Task<ServiceResult<UserResponse>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        var normalizedEmail = Normalize(request.Email);
        if (normalizedEmail != user.Email && await users.EmailExistsAsync(normalizedEmail, ct))
            return ServiceResult<UserResponse>.Fail(ServiceError.Conflict, EmailTaken);

        user.Email = normalizedEmail;
        user.FullName = request.FullName.Trim();
        try
        {
            await users.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceResult<UserResponse>.Fail(ServiceError.Conflict, EmailTaken);
        }

        return ServiceResult<UserResponse>.Ok(UserResponse.From(user));
    }

    public async Task<ServiceResult<AuthSession>> ChangePasswordAsync(
        Guid userId, bool mfaAuthenticated, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<AuthSession>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            return ServiceResult<AuthSession>.Fail(ServiceError.Validation, "Neteisingas dabartinis slaptažodis.");

        var now = clock.GetUtcNow();
        user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
        await users.RevokeAllRefreshTokensAsync(user.Id, now, ct); // kiti įrenginiai atjungiami
        var response = await sessions.IssueAsync(user, mfaAuthenticated && user.MfaEnabled, ct); // šis lieka prisijungęs
        await users.SaveChangesAsync(ct);
        return ServiceResult<AuthSession>.Ok(response);
    }

    private static string Normalize(string emailAddress) => emailAddress.Trim().ToLowerInvariant();
}
