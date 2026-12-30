using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Analytics;
using SaskaituAgentas.Api.Auth;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Realūs sutaupymai ir mėnesio ataskaitos (NEXT-05).</summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}")]
[Produces("application/json")]
public class AnalyticsController(IAnalyticsService service) : ControllerBase
{
    /// <summary>Sutaupymai (patikrinti, įvertinti, vartotojo nurodyti), išlaidos ir grynoji nauda.</summary>
    [HttpGet("analytics")]
    public Task<HouseholdAnalyticsResponse> Get(Guid householdId, CancellationToken ct) => service.GetHouseholdAsync(householdId, ct);

    [HttpGet("reports")]
    public Task<IReadOnlyList<MonthlyReportListItem>> Reports(Guid householdId, CancellationToken ct) => service.ListReportsAsync(householdId, ct);

    /// <summary>Einamojo mėnesio ataskaita iki šios dienos (neišsaugoma).</summary>
    [HttpGet("reports/current")]
    public Task<MonthlyReportData> Current(Guid householdId, CancellationToken ct) => service.PreviewAsync(householdId, ct);

    /// <summary>Mėnesio ataskaita, <paramref name="month"/> – <c>yyyy-MM</c>.</summary>
    [HttpGet("reports/{month:regex(^\\d{{4}}-\\d{{2}}$)}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MonthlyReportData>> Report(Guid householdId, string month, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
            return NotFound();
        var result = await service.GetReportAsync(householdId, first, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin/analytics")]
[Produces("application/json")]
public class AdminAnalyticsController(IAnalyticsService service) : ControllerBase
{
    /// <summary>Visų klientų sutaupymai, veikimo už klientą rodiklis ir pajamos.</summary>
    [HttpGet]
    public Task<AdminAnalyticsResponse> Get(CancellationToken ct) => service.GetAdminAsync(ct);

    /// <summary>Sukuria praėjusio mėnesio ataskaitas dabar (paprastai tai daro foninis procesas).</summary>
    [HttpPost("generate-reports")]
    public async Task<ActionResult<object>> Generate(CancellationToken ct) => Ok(new { generated = await service.GenerateDueReportsAsync(ct) });
}
