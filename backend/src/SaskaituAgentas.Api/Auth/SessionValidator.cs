using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;

namespace SaskaituAgentas.Api.Auth;

/// <summary>
/// Kiekvienai užklausai prieigos žetono teiginiai sutikrinami su DB: vartotojas egzistuoja, jo namų ūkis, vaidmuo
/// namų ūkyje ir sistemos vaidmuo nepasikeitę, MFA žyma vis dar galioja. Taip atimtos teisės (pvz. Admin),
/// ištrintas vartotojas ar išjungtas MFA įsigalioja iš karto, o ne tik pasibaigus 15 min. žetonui.
/// Objektų savininko patikra (namų ūkis iš žetono) remiasi šiais, DB patvirtintais teiginiais.
/// </summary>
public static class SessionValidator
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (principal is null) return;

        if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var userId))
        {
            context.Fail("Žetone nėra vartotojo.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.HouseholdId, u.HouseholdRole, u.Role, MfaEnabled = u.MfaEnabledAt != null && u.MfaSecret != null })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (user is null)
        {
            context.Fail("Vartotojas nebeegzistuoja.");
            return;
        }

        if (principal.FindFirst(AppClaims.HouseholdId)?.Value != user.HouseholdId.ToString()
            || principal.FindFirst(AppClaims.HouseholdRole)?.Value != user.HouseholdRole.ToString()
            || principal.FindFirst(AppClaims.Role)?.Value != user.Role.ToString()
            || (principal.IsMfaAuthenticated() && !user.MfaEnabled))
        {
            // Frontend'as gavęs 401 atnaujins sesiją – naujas žetonas turės dabartines teises.
            context.Fail("Vartotojo teisės pasikeitė.");
        }
    }
}
