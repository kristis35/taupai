using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Services;

/// <summary>
/// Kelių šeimos narių prieigos vienam namų ūkiui (NEXT-02): kvietimai el. paštu, vaidmenys (savininkas, narys,
/// tik peržiūra) ir narių šalinimas. Pašalintas narys paskyros nepraranda – jam sukuriamas naujas tuščias namų ūkis.
/// </summary>
public interface IHouseholdMembersService
{
    Task<IReadOnlyList<InvitationResponse>> ListInvitationsAsync(Guid householdId, CancellationToken ct = default);
    Task<ServiceResult<InvitationResponse>> InviteAsync(Guid householdId, Guid actorId, CreateInvitationRequest request, CancellationToken ct = default);
    Task<bool> RevokeInvitationAsync(Guid householdId, Guid invitationId, CancellationToken ct = default);
    Task<ServiceResult<InvitationLookupResponse>> LookupAsync(string token, CancellationToken ct = default);

    /// <summary>Patikrina kvietimą registracijai: grąžina jį, jei galioja ir skirtas šiam el. paštui.</summary>
    Task<ServiceResult<HouseholdInvitation>> GetForRegistrationAsync(string token, string normalizedEmail, CancellationToken ct = default);

    /// <summary>Jau registruotas vartotojas priima kvietimą ir pereina į kviečiantį namų ūkį.</summary>
    Task<ServiceResult<User>> AcceptAsync(Guid userId, string token, CancellationToken ct = default);

    Task<ServiceResult<HouseholdMemberResponse>> ChangeRoleAsync(Guid householdId, Guid actorId, Guid memberId, HouseholdRole role, CancellationToken ct = default);

    /// <summary>Pašalina narį (savininkas) arba išeina pats (<paramref name="actorId"/> = <paramref name="memberId"/>).</summary>
    Task<ServiceResult<bool>> RemoveAsync(Guid householdId, Guid actorId, Guid memberId, CancellationToken ct = default);
}

public class HouseholdMembersService(
    AppDbContext db,
    ITokenService tokens,
    IEmailSender email,
    IOptions<AppSettings> app,
    TimeProvider clock,
    ILogger<HouseholdMembersService> logger) : IHouseholdMembersService
{
    /// <summary>Daugiausia narių (kartu su laukiančiais kvietimais) viename namų ūkyje.</summary>
    public const int MaxMembers = 10;

    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private const string InvalidInvitation = "Kvietimas negalioja: jis atšauktas, jau panaudotas arba baigėsi jo galiojimas.";

    public async Task<IReadOnlyList<InvitationResponse>> ListInvitationsAsync(Guid householdId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var list = await db.Set<HouseholdInvitation>().AsNoTracking()
            .Where(i => i.HouseholdId == householdId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .OrderBy(i => i.CreatedAt).ToListAsync(ct);
        return list.Select(i => InvitationResponse.From(i)).ToList();
    }

    public async Task<ServiceResult<InvitationResponse>> InviteAsync(
        Guid householdId, Guid actorId, CreateInvitationRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var normalized = request.Email.Trim().ToLowerInvariant();
        var actor = await db.Users.Include(u => u.Household).FirstOrDefaultAsync(u => u.Id == actorId && u.HouseholdId == householdId, ct);
        if (actor?.Household is null) return ServiceResult<InvitationResponse>.Fail(ServiceError.NotFound, "Namų ūkis nerastas.");

        if (await db.Users.AnyAsync(u => u.HouseholdId == householdId && u.Email == normalized, ct))
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict, "Šis asmuo jau yra jūsų namų ūkio narys.");

        var pending = await db.Set<HouseholdInvitation>()
            .Where(i => i.HouseholdId == householdId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .ToListAsync(ct);
        var members = await db.Users.CountAsync(u => u.HouseholdId == householdId, ct);
        // Pakartotinis kvietimas tam pačiam el. paštui pakeičia ankstesnį (sena nuoroda nebegalioja).
        foreach (var old in pending.Where(i => i.Email == normalized)) old.RevokedAt = now;
        if (members + pending.Count(i => i.Email != normalized) >= MaxMembers)
            return ServiceResult<InvitationResponse>.Fail(ServiceError.Conflict,
                $"Namų ūkyje gali būti daugiausia {MaxMembers} narių (įskaitant laukiančius kvietimus).");

        var (token, hash) = tokens.CreateOpaqueToken();
        var invitation = new HouseholdInvitation
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            Email = normalized,
            Role = request.Role,
            TokenHash = hash,
            InvitedByUserId = actorId,
            InvitedByName = actor.FullName,
            ExpiresAt = now + InvitationLifetime,
        };
        db.Add(invitation);
        await db.SaveChangesAsync(ct);

        var link = app.Value.Link($"invite?token={Uri.EscapeDataString(token)}");
        try
        {
            await email.SendAsync(normalized, $"{actor.FullName} kviečia prisijungti prie „{actor.Household.Name}“",
                $"""
                Sveiki,

                {actor.FullName} kviečia jus prisijungti prie namų ūkio „{actor.Household.Name}“ paslaugoje SąskaitųAgentas.lt.
                Kartu matysite namų ūkio sutartis, sąskaitas ir sutaupymus.

                Priimti kvietimą: {link}

                Nuoroda galioja iki {invitation.ExpiresAt.ToOffset(TimeSpan.FromHours(2)):yyyy-MM-dd HH:mm}.
                Jei šio asmens nepažįstate, laišką galite ignoruoti.
                """, ct);
        }
        catch (Exception e)
        {
            // Kvietimas sukurtas – savininkas nuorodą gali persiųsti pats.
            logger.LogWarning(e, "Nepavyko išsiųsti kvietimo laiško (kvietimas {InvitationId})", invitation.Id);
        }

        logger.LogInformation("Namų ūkis {HouseholdId}: išsiųstas kvietimas {InvitationId} ({Role})", householdId, invitation.Id, invitation.Role);
        return ServiceResult<InvitationResponse>.Ok(InvitationResponse.From(invitation, link));
    }

    public async Task<bool> RevokeInvitationAsync(Guid householdId, Guid invitationId, CancellationToken ct = default)
    {
        var invitation = await db.Set<HouseholdInvitation>()
            .FirstOrDefaultAsync(i => i.Id == invitationId && i.HouseholdId == householdId, ct);
        if (invitation is null || !invitation.IsPending(clock.GetUtcNow())) return false;
        invitation.RevokedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<ServiceResult<InvitationLookupResponse>> LookupAsync(string token, CancellationToken ct = default)
    {
        var invitation = await FindPendingAsync(token, ct);
        if (invitation?.Household is null) return ServiceResult<InvitationLookupResponse>.Fail(ServiceError.NotFound, InvalidInvitation);
        var exists = await db.Users.AnyAsync(u => u.Email == invitation.Email, ct);
        return ServiceResult<InvitationLookupResponse>.Ok(new InvitationLookupResponse(
            invitation.Household.Name, invitation.InvitedByName, invitation.Email, invitation.Role, invitation.ExpiresAt, exists));
    }

    public async Task<ServiceResult<HouseholdInvitation>> GetForRegistrationAsync(string token, string normalizedEmail, CancellationToken ct = default)
    {
        var invitation = await FindPendingAsync(token, ct);
        if (invitation is null) return ServiceResult<HouseholdInvitation>.Fail(ServiceError.Validation, InvalidInvitation);
        if (invitation.Email != normalizedEmail)
            return ServiceResult<HouseholdInvitation>.Fail(ServiceError.Validation,
                "Kvietimas skirtas kitam el. pašto adresui. Registruokitės tuo adresu, kuriuo gavote kvietimą.");
        return ServiceResult<HouseholdInvitation>.Ok(invitation);
    }

    public async Task<ServiceResult<User>> AcceptAsync(Guid userId, string token, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var invitation = await FindPendingAsync(token, ct);
        if (invitation is null) return ServiceResult<User>.Fail(ServiceError.Validation, InvalidInvitation);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return ServiceResult<User>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        if (user.Email != invitation.Email)
            return ServiceResult<User>.Fail(ServiceError.Forbidden,
                $"Kvietimas skirtas {MaskEmail(invitation.Email)}. Prisijunkite tuo el. pašto adresu.");
        if (user.HouseholdId == invitation.HouseholdId)
            return ServiceResult<User>.Fail(ServiceError.Conflict, "Jūs jau esate šio namų ūkio narys.");

        // Dabartinis namų ūkis: jei vartotojas jame vienas ir jis tuščias – ištrinamas; jei turi duomenų – neleidžiama,
        // kad netyčia nebūtų prarastos sutartys ir dokumentai.
        var oldHouseholdId = user.HouseholdId;
        var othersInOld = await db.Users.CountAsync(u => u.HouseholdId == oldHouseholdId && u.Id != userId, ct);
        var deleteOld = false;
        if (othersInOld == 0)
        {
            var hasData = await db.Contracts.AnyAsync(c => c.HouseholdId == oldHouseholdId, ct)
                || await db.Documents.AnyAsync(d => d.HouseholdId == oldHouseholdId, ct)
                || await db.SwitchRequests.AnyAsync(r => r.HouseholdId == oldHouseholdId, ct)
                || await db.Set<Invoice>().AnyAsync(i => i.HouseholdId == oldHouseholdId && i.Status == InvoiceStatus.Issued, ct);
            if (hasData)
                return ServiceResult<User>.Fail(ServiceError.Conflict,
                    "Jūsų dabartiniame namų ūkyje yra sutarčių ar dokumentų. Kad jų neprarastumėte, pirma juos ištrinkite "
                    + "arba pakvieskite kviečiantį asmenį į savo namų ūkį.");
            deleteOld = true;
        }
        else if (user.HouseholdRole == HouseholdRole.Owner
                 && !await db.Users.AnyAsync(u => u.HouseholdId == oldHouseholdId && u.Id != userId && u.HouseholdRole == HouseholdRole.Owner, ct))
        {
            return ServiceResult<User>.Fail(ServiceError.Conflict,
                "Esate vienintelis dabartinio namų ūkio savininkas. Pirma suteikite savininko teises kitam nariui.");
        }

        user.HouseholdId = invitation.HouseholdId;
        user.HouseholdRole = invitation.Role;
        invitation.AcceptedAt = now;
        invitation.AcceptedByUserId = user.Id;
        if (deleteOld)
        {
            var old = await db.Households.FirstAsync(h => h.Id == oldHouseholdId, ct);
            db.Households.Remove(old);
        }
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Vartotojas {UserId} prisijungė prie namų ūkio {HouseholdId} ({Role})",
            user.Id, invitation.HouseholdId, invitation.Role);
        return ServiceResult<User>.Ok(user);
    }

    public async Task<ServiceResult<HouseholdMemberResponse>> ChangeRoleAsync(
        Guid householdId, Guid actorId, Guid memberId, HouseholdRole role, CancellationToken ct = default)
    {
        var member = await db.Users.FirstOrDefaultAsync(u => u.Id == memberId && u.HouseholdId == householdId, ct);
        if (member is null) return ServiceResult<HouseholdMemberResponse>.Fail(ServiceError.NotFound, "Narys nerastas.");
        if (member.HouseholdRole == role) return ServiceResult<HouseholdMemberResponse>.Ok(HouseholdMemberResponse.From(member));

        if (member.HouseholdRole == HouseholdRole.Owner && !await HasOtherOwnerAsync(householdId, memberId, ct))
            return ServiceResult<HouseholdMemberResponse>.Fail(ServiceError.Conflict,
                "Namų ūkyje turi likti bent vienas savininkas. Pirma suteikite savininko teises kitam nariui.");

        member.HouseholdRole = role;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Namų ūkis {HouseholdId}: {ActorId} pakeitė nario {MemberId} vaidmenį į {Role}", householdId, actorId, memberId, role);
        return ServiceResult<HouseholdMemberResponse>.Ok(HouseholdMemberResponse.From(member));
    }

    public async Task<ServiceResult<bool>> RemoveAsync(Guid householdId, Guid actorId, Guid memberId, CancellationToken ct = default)
    {
        var actor = await db.Users.FirstOrDefaultAsync(u => u.Id == actorId && u.HouseholdId == householdId, ct);
        var member = await db.Users.Include(u => u.Household).FirstOrDefaultAsync(u => u.Id == memberId && u.HouseholdId == householdId, ct);
        if (actor is null || member is null) return ServiceResult<bool>.Fail(ServiceError.NotFound, "Narys nerastas.");

        var self = actorId == memberId;
        if (!self && actor.HouseholdRole != HouseholdRole.Owner)
            return ServiceResult<bool>.Fail(ServiceError.Forbidden, "Narius šalinti gali tik namų ūkio savininkas.");
        if (member.HouseholdRole == HouseholdRole.Owner && !await HasOtherOwnerAsync(householdId, memberId, ct))
            return ServiceResult<bool>.Fail(ServiceError.Conflict, self
                ? "Esate vienintelis savininkas. Pirma suteikite savininko teises kitam nariui arba ištrinkite visą namų ūkį."
                : "Namų ūkyje turi likti bent vienas savininkas.");

        // Pašalintas narys gauna naują tuščią namų ūkį – paskyra ir prisijungimas lieka.
        var fresh = new Household { Id = Guid.CreateVersion7(), Name = $"{member.FullName} namų ūkis" };
        db.Households.Add(fresh);
        member.HouseholdId = fresh.Id;
        member.HouseholdRole = HouseholdRole.Owner;
        await db.SaveChangesAsync(ct);

        if (!self)
        {
            try
            {
                await email.SendAsync(member.Email, "Jūs pašalintas iš namų ūkio",
                    $"Sveiki,\n\n{actor.FullName} pašalino jus iš namų ūkio „{member.Household?.Name}“. Jūsų paskyra lieka, "
                    + $"jai sukurtas naujas tuščias namų ūkis.\n\n{app.Value.Link("dashboard")}", ct);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Nepavyko išsiųsti pranešimo pašalintam nariui {MemberId}", memberId);
            }
        }
        logger.LogInformation("Namų ūkis {HouseholdId}: narys {MemberId} pašalintas ({Actor})", householdId, memberId, self ? "išėjo pats" : actorId.ToString());
        return ServiceResult<bool>.Ok(true);
    }

    private Task<bool> HasOtherOwnerAsync(Guid householdId, Guid exceptUserId, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.HouseholdId == householdId && u.Id != exceptUserId && u.HouseholdRole == HouseholdRole.Owner, ct);

    private async Task<HouseholdInvitation?> FindPendingAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var hash = tokens.Hash(token.Trim());
        var invitation = await db.Set<HouseholdInvitation>().Include(i => i.Household).FirstOrDefaultAsync(i => i.TokenHash == hash, ct);
        return invitation is not null && invitation.IsPending(clock.GetUtcNow()) ? invitation : null;
    }

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? email : email[0] + new string('•', Math.Min(at - 1, 6)) + email[at..];
    }
}
