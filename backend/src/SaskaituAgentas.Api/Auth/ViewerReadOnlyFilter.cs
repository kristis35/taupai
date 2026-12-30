using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Auth;

/// <summary>Leidžia veiksmą ir namų ūkio nariui su <see cref="HouseholdRole.Viewer"/> vaidmeniu (pvz. išeiti iš namų ūkio).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowViewerAttribute : Attribute;

/// <summary>
/// NEXT-02: narys su „tik peržiūra“ vaidmeniu namų ūkio duomenis gali tik skaityti. Visi keičiantys namų ūkio ir
/// mokėjimų maršrutai (<c>/api/households/*</c>, <c>/api/billing/*</c>) jam grąžina 403, nebent pažymėti
/// <see cref="AllowViewerAttribute"/>. Paskyros (slaptažodis, MFA, duomenų kopija) maršrutai neliečiami.
/// </summary>
public class ViewerReadOnlyFilter : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true) return;
        if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || HttpMethods.IsOptions(http.Request.Method)) return;
        if (http.User.FindFirst(AppClaims.HouseholdRole)?.Value != nameof(HouseholdRole.Viewer)) return;

        var path = http.Request.Path;
        if (!path.StartsWithSegments("/api/households") && !path.StartsWithSegments("/api/billing")) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<AllowViewerAttribute>().Any()) return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Tik peržiūra",
            Detail = "Turite tik peržiūros teises šiame namų ūkyje. Paprašykite savininko suteikti nario teises.",
        }) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
