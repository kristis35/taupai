using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Legal;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Storage;
using SaskaituAgentas.Api.Switching;

namespace SaskaituAgentas.Api.Services;

/// <summary>Duomenų subjekto teisės (BDAR): duomenų kopija, paskyros ištrynimas, sutikimas su sąlygomis.</summary>
public interface IPrivacyService
{
    /// <summary>Visi vartotojo ir jo namų ūkio duomenys mašininiu formatu (BDAR 15 ir 20 str.).</summary>
    Task<ServiceResult<JsonObject>> ExportAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Ištrina paskyrą (BDAR 17 str.). Jei namų ūkyje nebelieka kitų narių – ištrinamas visas namų ūkis: sutartys,
    /// dokumentai ir jų failai, palyginimai, užklausos ir sutikimai. Neleidžiama, kol vykdoma keitimo užklausa.
    /// Vienintelis savininkas, kai yra kitų narių, pirma turi perduoti savininko teises.
    /// </summary>
    Task<ServiceResult<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct = default);

    /// <summary>Užregistruoja sutikimą su dabartine sąlygų ir politikos versija.</summary>
    Task<ServiceResult<UserResponse>> AcceptTermsAsync(Guid userId, CancellationToken ct = default);
}

public class PrivacyService(
    AppDbContext db,
    IDocumentStorage storage,
    IPasswordHasher<User> hasher,
    TimeProvider clock,
    ILogger<PrivacyService> logger) : IPrivacyService
{
    public async Task<ServiceResult<JsonObject>> ExportAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Household).FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user?.Household is not { } household)
            return ServiceResult<JsonObject>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        var hid = household.Id;

        var members = await db.Users.AsNoTracking().Where(u => u.HouseholdId == hid).OrderBy(u => u.CreatedAt)
            .Select(u => new { u.Id, u.FullName, u.Email, u.HouseholdRole, u.CreatedAt }).ToListAsync(ct);
        var contracts = await db.Contracts.AsNoTracking().Where(c => c.HouseholdId == hid).OrderBy(c => c.CreatedAt).ToListAsync(ct);
        var documents = await db.Documents.AsNoTracking().Include(d => d.Extraction).Where(d => d.HouseholdId == hid)
            .OrderBy(d => d.CreatedAt).ToListAsync(ct);
        var recommendations = await db.Recommendations.AsNoTracking()
            .Where(r => r.HouseholdId == hid && r.Status == RecommendationStatus.Sent).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var requests = await db.SwitchRequests.AsNoTracking().Where(r => r.HouseholdId == hid).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var requestIds = requests.Select(r => r.Id).ToList();
        var history = await db.SwitchRequestStatusChanges.AsNoTracking().Where(h => requestIds.Contains(h.SwitchRequestId))
            .OrderBy(h => h.CreatedAt).ToListAsync(ct);
        var consents = await db.CustomerAuthorizations.AsNoTracking().Where(a => a.HouseholdId == hid)
            .OrderBy(a => a.GrantedAt).ToListAsync(ct);

        var export = new
        {
            exportedAt = clock.GetUtcNow(),
            format = "SaskaituAgentas.lt duomenų kopija v1",
            note = "Dokumentų failus galite atsisiųsti paskyroje (Dokumentai). Šiame faile – jų aprašai ir iš jų ištraukti duomenys.",
            user = new
            {
                user.Id, user.Email, user.FullName, user.Role, user.HouseholdRole, user.CreatedAt, user.LastLoginAt,
                mfaEnabled = user.MfaEnabled, user.TermsAcceptedAt, user.TermsVersion,
            },
            household = new { household.Id, household.Name, household.City, household.ResidentCount, household.RenewalReminderDays, household.CreatedAt },
            members,
            contracts = contracts.Select(c => new
            {
                c.Id, c.Category, c.ProviderName, c.PlanName, c.ContractNumber, c.MonthlyCost, c.StartDate, c.EndDate,
                c.DiscountEndDate, c.MonthlyCostAfterDiscount, c.TerminationFee, c.TerminationTerms, c.Notes, c.CreatedAt, c.UpdatedAt,
            }),
            documents = documents.Select(d => new
            {
                d.Id, d.Type, d.FileName, d.ContentType, d.SizeBytes, d.ContractId, d.CreatedAt,
                extraction = d.Extraction is not { } e ? null : new
                {
                    e.Category, e.Status, e.Confidence, e.VerificationStatus, e.VerifiedAt, e.CompletedAt,
                    result = Json(e.ResultJson), verifiedResult = Json(e.VerifiedResultJson), extractedText = e.ExtractedText,
                },
            }),
            recommendations = recommendations.Select(r => new
            {
                r.Id, r.ContractId, r.Category, r.PeriodStart, r.Months, r.CurrentCost, r.BestSavings, r.CreatedAt,
                criteria = Json(r.CriteriaJson), result = Json(r.ResultJson),
            }),
            switchRequests = requests.Select(r => new
            {
                r.Id, r.ContractId, r.Status, r.Category, r.CurrentProviderName, r.CurrentPlanName, r.NewProviderName, r.NewPlanName,
                r.SwitchDate, r.CurrentCost, r.NewCost, r.Savings, r.OneTimeFees, r.ContactPhone, r.CustomerNote,
                r.SummaryConfirmedAt, r.CreatedAt, r.CompletedAt, r.CancelledAt,
                summary = Json(r.SummaryJson),
                history = history.Where(h => h.SwitchRequestId == r.Id)
                    .Select(h => new { h.FromStatus, h.ToStatus, h.Note, h.Actor, h.CreatedAt }),
            }),
            consents = consents.Select(a => new
            {
                a.Id, a.SwitchRequestId, a.Type, a.TextVersion, a.Text, a.GrantedByName, a.GrantedByEmail, a.GrantedAt,
                a.IpAddress, a.UserAgent, a.RevokedAt, a.RevocationReason,
            }),
        };

        logger.LogInformation("Vartotojas {UserId} atsisiuntė savo duomenų kopiją", userId);
        return ServiceResult<JsonObject>.Ok((JsonObject)System.Text.Json.JsonSerializer.SerializeToNode(export, System.Text.Json.JsonSerializerOptions.Web)!);
    }

    public async Task<ServiceResult<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return ServiceResult<bool>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return ServiceResult<bool>.Fail(ServiceError.Validation, "Neteisingas slaptažodis.");

        var householdId = user.HouseholdId;
        // Visas namų ūkis ištrinamas tik tada, kai jame nebelieka kitų narių (NEXT-02: šeimos narių paskyros išlieka).
        var others = await db.Users.Where(u => u.HouseholdId == householdId && u.Id != userId).Select(u => u.HouseholdRole).ToListAsync(ct);
        var wholeHousehold = others.Count == 0;
        if (!wholeHousehold && user.HouseholdRole == HouseholdRole.Owner && !others.Contains(HouseholdRole.Owner))
            return ServiceResult<bool>.Fail(ServiceError.Conflict,
                "Esate vienintelis namų ūkio savininkas, o jame yra kitų narių. Pirma suteikite savininko teises kitam nariui "
                + "arba pašalinkite narius, tada ištrinkite paskyrą.");
        if (wholeHousehold)
        {
            var statuses = await db.SwitchRequests.Where(r => r.HouseholdId == householdId).Select(r => r.Status).ToListAsync(ct);
            if (statuses.Any(SwitchWorkflow.IsOpen))
                return ServiceResult<bool>.Fail(ServiceError.Conflict,
                    "Turite vykdomą keitimo užklausą. Atšaukite ją arba palaukite, kol bus užbaigta, tada ištrinkite paskyrą.");

            var household = await db.Households.FirstAsync(h => h.Id == householdId, ct);
            db.Households.Remove(household); // kaskadiškai: nariai, sutartys, dokumentai, palyginimai, užklausos, sutikimai
        }
        else
        {
            db.Users.Remove(user);
        }
        await db.SaveChangesAsync(ct);

        if (wholeHousehold)
        {
            try
            {
                await storage.DeletePrefixAsync($"{householdId:N}", CancellationToken.None);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Ištrinto namų ūkio {HouseholdId} failų pašalinti nepavyko – reikia sutvarkyti rankiniu būdu", householdId);
            }
        }

        logger.LogInformation("Paskyra {UserId} ištrinta vartotojo prašymu (namų ūkis {HouseholdId}, visas: {Whole})",
            userId, householdId, wholeHousehold);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<UserResponse>> AcceptTermsAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return ServiceResult<UserResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");
        user.TermsAcceptedAt = clock.GetUtcNow();
        user.TermsVersion = LegalDocuments.Version;
        await db.SaveChangesAsync(ct);
        return ServiceResult<UserResponse>.Ok(UserResponse.From(user));
    }

    private static JsonNode? Json(string? json) => string.IsNullOrEmpty(json) ? null : JsonNode.Parse(json);
}
