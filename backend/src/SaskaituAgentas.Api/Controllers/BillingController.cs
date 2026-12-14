using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Billing;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Kliento mokėjimai (NEXT-01): sąskaitos, apmokėjimas per Paysera, prenumerata.</summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[Route("api/billing")]
[Produces("application/json")]
public class BillingController(IBillingService service) : ControllerBase
{
    [HttpGet]
    public Task<BillingOverviewResponse> Overview(CancellationToken ct) => service.GetOverviewAsync(User.GetHouseholdId(), ct);

    [HttpGet("invoices/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceResponse>> Invoice(Guid id, CancellationToken ct)
    {
        var result = await service.GetInvoiceAsync(User.GetHouseholdId(), id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Pradeda apmokėjimą: grąžina mokėjimų tiekėjo puslapio adresą, į kurį nukreipiamas klientas.</summary>
    [HttpPost("invoices/{id:guid}/pay")]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CheckoutResponse>> Pay(Guid id, CancellationToken ct)
    {
        var result = await service.CreateCheckoutAsync(User.GetHouseholdId(), User.GetUserId(), id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Užsako prenumeratą (jei siūloma). Grąžina pirmojo mėnesio sąskaitą. Tik savininkas.</summary>
    [HttpPost("subscription")]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> Subscribe(CancellationToken ct)
    {
        if (!User.IsHouseholdOwner()) return Forbid();
        var result = await service.StartSubscriptionAsync(User.GetHouseholdId(), User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Atšaukia prenumeratą – ji baigsis pasibaigus apmokėtam laikotarpiui. Tik savininkas.</summary>
    [HttpDelete("subscription")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionResponse>> Unsubscribe(CancellationToken ct)
    {
        if (!User.IsHouseholdOwner()) return Forbid();
        var result = await service.CancelSubscriptionAsync(User.GetHouseholdId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Bandomasis mokėjimo puslapis (tik kai Payments:Provider=Test).</summary>
    [HttpGet("test-checkout/{paymentId:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TestCheckoutResponse>> TestCheckout(Guid paymentId, CancellationToken ct)
    {
        var result = await service.GetTestCheckoutAsync(User.GetHouseholdId(), paymentId, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("test-checkout/{paymentId:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TestCheckoutResponse>> CompleteTestCheckout(Guid paymentId, TestCheckoutRequest request, CancellationToken ct)
    {
        var result = await service.CompleteTestCheckoutAsync(User.GetHouseholdId(), paymentId, request.Success, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

/// <summary>
/// Paysera pranešimai apie mokėjimus (callback). Be prisijungimo – autentiškumas tikrinamas parašu (ss1 / ss2).
/// Paysera tikisi atsakymo „OK“; kitaip pranešimą kartoja.
/// </summary>
[ApiController]
[Route("api/payments/paysera")]
[AllowAnonymous]
public class PayseraCallbackController(IBillingService service) : ControllerBase
{
    [HttpGet("callback")]
    [HttpPost("callback")]
    [IgnoreAntiforgeryToken]
    [Produces("text/plain")]
    public async Task<IActionResult> Callback(CancellationToken ct)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in Request.Query) parameters[key] = value.ToString();
        if (Request.HasFormContentType)
            foreach (var (key, value) in await Request.ReadFormAsync(ct)) parameters[key] = value.ToString();

        return await service.HandleNotificationAsync(parameters, ct)
            ? Content("OK", "text/plain")
            : BadRequest("Neteisingas pranešimas");
    }
}

/// <summary>Mokėjimų administravimas: kainodara, pardavėjo rekvizitai, sąskaitos (tik <c>Admin</c>).</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin")]
[Produces("application/json")]
public class AdminBillingController(IBillingService service) : ControllerBase
{
    [HttpGet("billing/settings")]
    public Task<BillingSettingsResponse> Settings(CancellationToken ct) => service.GetSettingsAsync(ct);

    [HttpPut("billing/settings")]
    public Task<BillingSettingsResponse> UpdateSettings(UpdateBillingSettingsRequest request, CancellationToken ct) =>
        service.UpdateSettingsAsync(request, ct);

    [HttpGet("invoices")]
    public Task<AdminInvoiceListResponse> Invoices(
        [FromQuery] Models.InvoiceStatus? status, [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 50,
        CancellationToken ct = default) =>
        service.ListInvoicesAsync(status, search, Math.Max(0, skip), Math.Clamp(take, 1, 200), ct);

    [HttpGet("invoices/{id:guid}")]
    public async Task<ActionResult<InvoiceResponse>> Invoice(Guid id, CancellationToken ct)
    {
        var result = await service.GetInvoiceAsync(null, id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("invoices/{id:guid}/mark-paid")]
    public async Task<ActionResult<InvoiceResponse>> MarkPaid(Guid id, MarkInvoicePaidRequest request, CancellationToken ct)
    {
        var result = await service.MarkPaidAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("invoices/{id:guid}/cancel")]
    public async Task<ActionResult<InvoiceResponse>> Cancel(Guid id, CancelInvoiceRequest request, CancellationToken ct)
    {
        var result = await service.CancelInvoiceAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Kiek būtų sąskaita už šio keitimo sutaupymą ir ar ją galima išrašyti.</summary>
    [HttpGet("switch-requests/{id:guid}/invoice")]
    public async Task<ActionResult<SavingsInvoicePreview>> PreviewSavingsInvoice(Guid id, CancellationToken ct)
    {
        var result = await service.PreviewSavingsInvoiceAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("switch-requests/{id:guid}/invoice")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> IssueSavingsInvoice(Guid id, CancellationToken ct)
    {
        var result = await service.IssueSavingsInvoiceAsync(id, User.GetUserId(), ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }
}
