using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Billing;

/// <summary>
/// Mokėjimai ir sąskaitos (NEXT-01). Pagrindinis modelis – procentas nuo patikrinto pirmųjų metų sutaupymo (sąskaita
/// išrašoma po užbaigto keitimo); galima ir mėnesio prenumerata. Sąskaitas numeruoja ir saugo programa, mokėjimų
/// tiekėjas (Paysera) tik surenka pinigus – todėl tiekėją galima pakeisti nekeičiant sąskaitų.
/// </summary>
public interface IBillingService
{
    Task<BillingOverviewResponse> GetOverviewAsync(Guid householdId, CancellationToken ct = default);
    Task<ServiceResult<InvoiceResponse>> GetInvoiceAsync(Guid? householdId, Guid invoiceId, CancellationToken ct = default);
    Task<ServiceResult<CheckoutResponse>> CreateCheckoutAsync(Guid householdId, Guid userId, Guid invoiceId, CancellationToken ct = default);

    /// <summary>Tiekėjo pranešimas (callback). false – pranešimas atmestas (neteisingas parašas, suma ar mokėjimas).</summary>
    Task<bool> HandleNotificationAsync(IReadOnlyDictionary<string, string> parameters, CancellationToken ct = default);

    Task<ServiceResult<TestCheckoutResponse>> GetTestCheckoutAsync(Guid householdId, Guid paymentId, CancellationToken ct = default);
    Task<ServiceResult<TestCheckoutResponse>> CompleteTestCheckoutAsync(Guid householdId, Guid paymentId, bool success, CancellationToken ct = default);

    Task<ServiceResult<InvoiceResponse>> StartSubscriptionAsync(Guid householdId, Guid userId, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>> CancelSubscriptionAsync(Guid householdId, CancellationToken ct = default);

    // Administravimas
    Task<BillingSettingsResponse> GetSettingsAsync(CancellationToken ct = default);
    Task<BillingSettingsResponse> UpdateSettingsAsync(UpdateBillingSettingsRequest request, CancellationToken ct = default);
    Task<AdminInvoiceListResponse> ListInvoicesAsync(InvoiceStatus? status, string? search, int skip, int take, CancellationToken ct = default);
    Task<ServiceResult<SavingsInvoicePreview>> PreviewSavingsInvoiceAsync(Guid switchRequestId, CancellationToken ct = default);
    Task<ServiceResult<InvoiceResponse>> IssueSavingsInvoiceAsync(Guid switchRequestId, Guid adminUserId, CancellationToken ct = default);
    Task<ServiceResult<InvoiceResponse>> MarkPaidAsync(Guid invoiceId, MarkInvoicePaidRequest request, CancellationToken ct = default);
    Task<ServiceResult<InvoiceResponse>> CancelInvoiceAsync(Guid invoiceId, CancelInvoiceRequest request, CancellationToken ct = default);

    /// <summary>Prenumeratų laikotarpiai ir vėluojančių sąskaitų priminimai (kasdien, <see cref="BillingWorker"/>).</summary>
    Task<BillingRunReport> RunScheduledAsync(CancellationToken ct = default);
}

public record BillingRunReport(int SubscriptionInvoices, int SubscriptionsEnded, int Reminders, int PastDue);

public class BillingService(
    AppDbContext db,
    IPaymentProvider provider,
    IEmailSender email,
    IOptions<PaymentSettings> paymentOptions,
    IOptions<AppSettings> app,
    TimeProvider clock,
    ILogger<BillingService> logger) : IBillingService
{
    /// <summary>Po tiek dienų vėlavimo prenumerata nutraukiama.</summary>
    public const int SubscriptionGraceDays = 30;

    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    // ---------- Klientas ----------

    public async Task<BillingOverviewResponse> GetOverviewAsync(Guid householdId, CancellationToken ct = default)
    {
        var settings = await LoadSettingsAsync(ct);
        var today = LocalCalendar.Today(clock);
        var subscription = await db.Set<HouseholdSubscription>().AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.Status != SubscriptionStatus.Cancelled)
            .OrderByDescending(s => s.StartedAt).FirstOrDefaultAsync(ct);
        var invoices = await db.Set<Invoice>().AsNoTracking().Where(i => i.HouseholdId == householdId)
            .OrderByDescending(i => i.IssueDate).ThenByDescending(i => i.SequenceNumber).ToListAsync(ct);
        var verified = await db.SwitchRequests.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.Status == SwitchRequestStatus.Completed
                        && r.ActualSavings != null && r.ActualSavingsMonths > 0)
            .Select(r => new { r.ActualSavings, r.ActualSavingsMonths }).ToListAsync(ct);

        return new BillingOverviewResponse(
            settings.SavingsShareEnabled, settings.SavingsSharePercent, settings.SubscriptionEnabled, settings.SubscriptionMonthlyPrice,
            subscription is null ? null : SubscriptionResponse.From(subscription),
            Round(verified.Sum(v => Math.Max(0, v.ActualSavings!.Value) / v.ActualSavingsMonths!.Value * 12)),
            invoices.Where(i => i.Status == InvoiceStatus.Issued).Sum(i => i.Total),
            invoices.Select(i => ToListItem(i, today)).ToList());
    }

    public async Task<ServiceResult<InvoiceResponse>> GetInvoiceAsync(Guid? householdId, Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await db.Set<Invoice>().AsNoTracking().Include(i => i.Lines).Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && (householdId == null || i.HouseholdId == householdId), ct);
        return invoice is null ? InvoiceNotFound() : ServiceResult<InvoiceResponse>.Ok(ToResponse(invoice));
    }

    public async Task<ServiceResult<CheckoutResponse>> CreateCheckoutAsync(Guid householdId, Guid userId, Guid invoiceId, CancellationToken ct = default)
    {
        if (!ProviderUsable())
            return ServiceResult<CheckoutResponse>.Fail(ServiceError.Unavailable, "Mokėjimai internetu šiuo metu neįjungti. Sumokėkite pavedimu pagal sąskaitos rekvizitus.");

        var invoice = await db.Set<Invoice>().Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && i.HouseholdId == householdId, ct);
        if (invoice is null) return ServiceResult<CheckoutResponse>.Fail(ServiceError.NotFound, "Sąskaita nerasta.");
        if (invoice.Status != InvoiceStatus.Issued)
            return ServiceResult<CheckoutResponse>.Fail(ServiceError.Conflict,
                invoice.Status == InvoiceStatus.Paid ? "Sąskaita jau apmokėta." : "Sąskaita anuliuota.");

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        foreach (var pending in invoice.Payments.Where(p => p.Status == PaymentStatus.Pending))
        {
            pending.Status = PaymentStatus.Abandoned;
            pending.FailureReason = "Pradėtas naujas mokėjimas.";
        }

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = invoice.Id,
            Provider = provider.Name,
            Amount = invoice.Total,
            Currency = invoice.Currency,
            CreatedByUserId = userId,
            IsTest = provider.Kind == PaymentProviderKind.Test || paymentOptions.Value.Paysera.TestMode,
        };
        db.Add(payment);

        var (first, last) = SplitName(user.FullName);
        var url = provider.CreateCheckoutUrl(new CheckoutRequest(
            payment.Id, payment.Amount, payment.Currency, $"Sąskaita {invoice.Number}", user.Email, first, last,
            app.Value.Link($"billing/invoices/{invoice.Id}?payment=success"),
            app.Value.Link($"billing/invoices/{invoice.Id}?payment=cancelled"),
            app.Value.ApiLink("api/payments/paysera/callback")));
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Sąskaitos {InvoiceId} mokėjimas {PaymentId} pradėtas per {Provider}", invoice.Id, payment.Id, provider.Name);
        return ServiceResult<CheckoutResponse>.Ok(new CheckoutResponse(payment.Id, url));
    }

    public async Task<bool> HandleNotificationAsync(IReadOnlyDictionary<string, string> parameters, CancellationToken ct = default)
    {
        if (provider.ParseNotification(parameters) is not { } notification) return false;

        var payment = await db.Set<Payment>().Include(p => p.Invoice).FirstOrDefaultAsync(p => p.Id == notification.PaymentId, ct);
        if (payment?.Invoice is null)
        {
            logger.LogWarning("Mokėjimo pranešimas nežinomam mokėjimui {PaymentId}", notification.PaymentId);
            return false;
        }
        if (notification.AmountCents != PayseraPaymentProvider.ToCents(payment.Amount)
            || !string.Equals(notification.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError("Mokėjimo {PaymentId} suma nesutampa: gauta {Cents} {Currency}, tikėtasi {Amount} {ExpectedCurrency}",
                payment.Id, notification.AmountCents, notification.Currency, payment.Amount, payment.Currency);
            return false;
        }
        if (notification.IsTest && !paymentOptions.Value.Paysera.TestMode)
        {
            logger.LogWarning("Testinis mokėjimo pranešimas {PaymentId} atmestas – Paysera veikia ne testiniu režimu", payment.Id);
            return false;
        }

        await ApplyResultAsync(payment, notification.Status, notification.ProviderReference, notification.Method, ct);
        return true;
    }

    public async Task<ServiceResult<TestCheckoutResponse>> GetTestCheckoutAsync(Guid householdId, Guid paymentId, CancellationToken ct = default)
    {
        if (provider.Kind != PaymentProviderKind.Test) return ServiceResult<TestCheckoutResponse>.Fail(ServiceError.NotFound, "Mokėjimas nerastas.");
        var payment = await db.Set<Payment>().AsNoTracking().Include(p => p.Invoice)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Invoice!.HouseholdId == householdId, ct);
        return payment?.Invoice is null
            ? ServiceResult<TestCheckoutResponse>.Fail(ServiceError.NotFound, "Mokėjimas nerastas.")
            : ServiceResult<TestCheckoutResponse>.Ok(new TestCheckoutResponse(payment.Id, payment.InvoiceId, payment.Invoice.Number, payment.Amount, payment.Status));
    }

    public async Task<ServiceResult<TestCheckoutResponse>> CompleteTestCheckoutAsync(Guid householdId, Guid paymentId, bool success, CancellationToken ct = default)
    {
        if (provider.Kind != PaymentProviderKind.Test) return ServiceResult<TestCheckoutResponse>.Fail(ServiceError.NotFound, "Mokėjimas nerastas.");
        var payment = await db.Set<Payment>().Include(p => p.Invoice)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Invoice!.HouseholdId == householdId, ct);
        if (payment?.Invoice is null) return ServiceResult<TestCheckoutResponse>.Fail(ServiceError.NotFound, "Mokėjimas nerastas.");
        if (payment.Status != PaymentStatus.Pending) return ServiceResult<TestCheckoutResponse>.Fail(ServiceError.Conflict, "Mokėjimas jau užbaigtas.");

        await ApplyResultAsync(payment, success ? PaymentNotificationStatus.Succeeded : PaymentNotificationStatus.Failed, $"test-{payment.Id:N}", "test", ct);
        return ServiceResult<TestCheckoutResponse>.Ok(new TestCheckoutResponse(payment.Id, payment.InvoiceId, payment.Invoice.Number, payment.Amount, payment.Status));
    }

    private async Task ApplyResultAsync(Payment payment, PaymentNotificationStatus status, string? reference, string? method, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var invoice = payment.Invoice!;
        if (status == PaymentNotificationStatus.Pending)
        {
            payment.ProviderReference ??= reference;
            await db.SaveChangesAsync(ct);
            return;
        }
        if (payment.Status == PaymentStatus.Succeeded) return; // pakartotinis pranešimas – jau apdorota

        payment.ProviderReference = reference ?? payment.ProviderReference;
        payment.Method = method ?? payment.Method;
        payment.CompletedAt = now;
        if (status == PaymentNotificationStatus.Failed)
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason ??= "Mokėjimas neįvykdytas.";
            await db.SaveChangesAsync(ct);
            return;
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.FailureReason = null;
        if (invoice.Status == InvoiceStatus.Issued)
        {
            invoice.Status = InvoiceStatus.Paid;
            invoice.PaidAt = now;
            invoice.PaidVia = payment.IsTest ? $"{payment.Provider} (testinis)" : payment.Provider;
            await OnInvoicePaidAsync(invoice, ct);
        }
        else
        {
            // Pvz. sąskaita anuliuota ar apmokėta pavedimu, o klientas vis tiek sumokėjo – reikia grąžinti rankiniu būdu.
            logger.LogError("Gautas apmokėjimas {PaymentId} sąskaitai {Number}, kurios būsena {Status} – patikrinkite ir grąžinkite pinigus",
                payment.Id, invoice.Number, invoice.Status);
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Sąskaita {Number} apmokėta ({Provider}, mokėjimas {PaymentId})", invoice.Number, payment.Provider, payment.Id);
    }

    /// <summary>Apmokėjus: keitimo užklausoje pažymima paslaugos mokesčio apmokėjimo data, prenumerata atnaujinama.</summary>
    private async Task OnInvoicePaidAsync(Invoice invoice, CancellationToken ct)
    {
        var paidOn = LocalCalendar.Today(clock);
        if (invoice.SwitchRequestId is { } requestId
            && await db.SwitchRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct) is { } request)
        {
            request.ServiceFeePaidOn = paidOn;
        }
        if (invoice.Kind == InvoiceKind.Subscription && invoice.HouseholdId is { } hid
            && await db.Set<HouseholdSubscription>().FirstOrDefaultAsync(s => s.HouseholdId == hid && s.Status == SubscriptionStatus.PastDue, ct) is { } sub)
        {
            sub.Status = SubscriptionStatus.Active;
        }
    }

    public async Task<ServiceResult<InvoiceResponse>> StartSubscriptionAsync(Guid householdId, Guid userId, CancellationToken ct = default)
    {
        var settings = await LoadSettingsAsync(ct);
        if (!settings.SubscriptionEnabled)
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, "Prenumerata šiuo metu nesiūloma.");
        if (await db.Set<HouseholdSubscription>().AnyAsync(s => s.HouseholdId == householdId && s.Status != SubscriptionStatus.Cancelled, ct))
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, "Prenumerata jau aktyvi.");

        var today = LocalCalendar.Today(clock);
        var subscription = new HouseholdSubscription
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            MonthlyPrice = settings.SubscriptionMonthlyPrice,
            CurrentPeriodStart = today,
            CurrentPeriodEnd = today.AddMonths(1).AddDays(-1),
            StartedByUserId = userId,
            StartedAt = clock.GetUtcNow(),
        };
        db.Add(subscription);
        await db.SaveChangesAsync(ct);

        var invoice = await IssueSubscriptionInvoiceAsync(subscription, ct);
        return invoice;
    }

    public async Task<ServiceResult<SubscriptionResponse>> CancelSubscriptionAsync(Guid householdId, CancellationToken ct = default)
    {
        var subscription = await db.Set<HouseholdSubscription>()
            .FirstOrDefaultAsync(s => s.HouseholdId == householdId && s.Status != SubscriptionStatus.Cancelled, ct);
        if (subscription is null) return ServiceResult<SubscriptionResponse>.Fail(ServiceError.NotFound, "Aktyvios prenumeratos nėra.");
        subscription.CancelAtPeriodEnd = true;
        subscription.CancelledAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ServiceResult<SubscriptionResponse>.Ok(SubscriptionResponse.From(subscription));
    }

    // ---------- Administravimas ----------

    public async Task<BillingSettingsResponse> GetSettingsAsync(CancellationToken ct = default) =>
        SettingsResponse(await LoadSettingsAsync(ct));

    public async Task<BillingSettingsResponse> UpdateSettingsAsync(UpdateBillingSettingsRequest r, CancellationToken ct = default)
    {
        var s = await db.Set<BillingSettings>().FirstAsync(x => x.Id == BillingSettings.SingletonId, ct);
        s.SavingsShareEnabled = r.SavingsShareEnabled;
        s.SavingsSharePercent = r.SavingsSharePercent;
        s.MinimumFee = r.MinimumFee;
        s.SubscriptionEnabled = r.SubscriptionEnabled;
        s.SubscriptionMonthlyPrice = r.SubscriptionMonthlyPrice;
        if (s.InvoiceSeries != r.InvoiceSeries)
        {
            // Nauja serija – numeracija iš naujo, jei šioje serijoje sąskaitų dar nėra.
            var last = await db.Set<Invoice>().Where(i => i.Series == r.InvoiceSeries).MaxAsync(i => (int?)i.SequenceNumber, ct);
            s.InvoiceSeries = r.InvoiceSeries;
            s.NextInvoiceNumber = (last ?? 0) + 1;
        }
        s.PaymentTermDays = r.PaymentTermDays;
        s.VatRatePercent = r.VatRatePercent;
        s.SellerName = (r.SellerName ?? "").Trim();
        s.SellerCompanyCode = (r.SellerCompanyCode ?? "").Trim();
        s.SellerVatCode = Clean(r.SellerVatCode);
        s.SellerAddress = (r.SellerAddress ?? "").Trim();
        s.SellerBankAccount = Clean(r.SellerBankAccount);
        s.SellerEmail = Clean(r.SellerEmail);
        await db.SaveChangesAsync(ct);
        return SettingsResponse(s);
    }

    public async Task<AdminInvoiceListResponse> ListInvoicesAsync(InvoiceStatus? status, string? search, int skip, int take, CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var query = db.Set<Invoice>().AsNoTracking();
        if (status is { } st) query = query.Where(i => i.Status == st);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(i => EF.Functions.ILike(i.Number, pattern) || EF.Functions.ILike(i.BuyerName, pattern)
                                     || EF.Functions.ILike(i.BuyerEmail, pattern));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(i => i.CreatedAt).Skip(skip).Take(take).ToListAsync(ct);
        var outstanding = await db.Set<Invoice>().Where(i => i.Status == InvoiceStatus.Issued).SumAsync(i => (decimal?)i.Total, ct) ?? 0;
        var since = clock.GetUtcNow().AddDays(-30);
        var paid = await db.Set<Invoice>().Where(i => i.Status == InvoiceStatus.Paid && i.PaidAt >= since).SumAsync(i => (decimal?)i.Total, ct) ?? 0;
        return new AdminInvoiceListResponse(items.Select(i => ToListItem(i, today)).ToList(), total, outstanding, paid);
    }

    public async Task<ServiceResult<SavingsInvoicePreview>> PreviewSavingsInvoiceAsync(Guid switchRequestId, CancellationToken ct = default)
    {
        var request = await db.SwitchRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == switchRequestId, ct);
        if (request is null) return ServiceResult<SavingsInvoicePreview>.Fail(ServiceError.NotFound, "Užklausa nerasta.");
        var settings = await LoadSettingsAsync(ct);
        return ServiceResult<SavingsInvoicePreview>.Ok(await BuildPreviewAsync(request, settings, ct));
    }

    private async Task<SavingsInvoicePreview> BuildPreviewAsync(SwitchRequest r, BillingSettings settings, CancellationToken ct)
    {
        var existing = await db.Set<Invoice>().AsNoTracking()
            .Where(i => i.SwitchRequestId == r.Id && i.Status != InvoiceStatus.Cancelled)
            .Select(i => new { i.Id, i.Number }).FirstOrDefaultAsync(ct);
        decimal? annual = r.ActualSavings is { } s && r.ActualSavingsMonths is { } m and > 0 ? Round(s / m * 12) : null;
        decimal? fee = annual is > 0 ? Round(annual.Value * settings.SavingsSharePercent / 100m) : null;

        string? reason = null;
        if (existing is not null) reason = $"Sąskaita jau išrašyta ({existing.Number}).";
        else if (!settings.SavingsShareEnabled) reason = "Sąskaitos už sutaupymą išjungtos nustatymuose.";
        else if (r.Status != SwitchRequestStatus.Completed) reason = "Keitimas dar neužbaigtas.";
        else if (annual is null) reason = "Pirmiausia užfiksuokite faktinį sutaupymą (Rezultatas).";
        else if (annual <= 0) reason = "Faktinio sutaupymo nėra – mokestis neimamas.";
        else if (fee < settings.MinimumFee) reason = $"Mokestis mažesnis nei minimalus ({LtFormat.Eur(settings.MinimumFee)}) – neimamas.";
        else if (!settings.SellerDetailsComplete) reason = "Užpildykite pardavėjo rekvizitus mokėjimų nustatymuose.";
        else if (r.HouseholdId == Guid.Empty || !await db.Households.AnyAsync(h => h.Id == r.HouseholdId, ct)) reason = "Namų ūkis nebeegzistuoja.";

        return new SavingsInvoicePreview(r.Id, reason is null, reason, annual, settings.SavingsSharePercent, fee, existing?.Id, existing?.Number);
    }

    public async Task<ServiceResult<InvoiceResponse>> IssueSavingsInvoiceAsync(Guid switchRequestId, Guid adminUserId, CancellationToken ct = default)
    {
        var request = await db.SwitchRequests.FirstOrDefaultAsync(r => r.Id == switchRequestId, ct);
        if (request is null) return InvoiceNotFound("Užklausa nerasta.");
        var settings = await LoadSettingsAsync(ct);
        var preview = await BuildPreviewAsync(request, settings, ct);
        if (!preview.CanIssue) return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, preview.Reason!);

        var description = $"Paslaugos mokestis: {settings.SavingsSharePercent:0.##} % nuo patikrinto pirmųjų metų sutaupymo "
            + $"({LtFormat.Eur(preview.VerifiedAnnualSavings ?? 0)}). Keitimas: {request.CurrentProviderName} → {request.NewProviderName} {request.NewPlanName}.";
        var result = await IssueAsync(request.HouseholdId, InvoiceKind.SavingsShare, description, "paslauga", preview.Fee!.Value,
            adminUserId, i => i.SwitchRequestId = request.Id, ct);
        if (!result.IsSuccess) return result;

        request.ServiceFee = result.Value!.Total;
        request.ServiceFeeNote = $"Sąskaita {result.Value.Number}";
        request.ServiceFeeRecordedAt = clock.GetUtcNow();
        request.ServiceFeeRecordedByUserId = adminUserId;
        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<ServiceResult<InvoiceResponse>> MarkPaidAsync(Guid invoiceId, MarkInvoicePaidRequest request, CancellationToken ct = default)
    {
        var invoice = await db.Set<Invoice>().Include(i => i.Lines).Include(i => i.Payments).FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (invoice is null) return InvoiceNotFound();
        if (invoice.Status != InvoiceStatus.Issued)
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, "Apmokėta galima pažymėti tik išrašytą (neapmokėtą) sąskaitą.");
        if (request.PaidOn > LocalCalendar.Today(clock) || request.PaidOn < invoice.IssueDate.AddDays(-1))
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Validation, "Neteisinga apmokėjimo data.");

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAt = new DateTimeOffset(request.PaidOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        invoice.PaidVia = request.PaidVia.Trim();
        foreach (var p in invoice.Payments.Where(p => p.Status == PaymentStatus.Pending)) p.Status = PaymentStatus.Abandoned;
        await OnInvoicePaidAsync(invoice, ct);
        if (invoice.SwitchRequestId is { } rid && await db.SwitchRequests.FirstOrDefaultAsync(r => r.Id == rid, ct) is { } sr)
            sr.ServiceFeePaidOn = request.PaidOn;
        await db.SaveChangesAsync(ct);
        return ServiceResult<InvoiceResponse>.Ok(ToResponse(invoice));
    }

    public async Task<ServiceResult<InvoiceResponse>> CancelInvoiceAsync(Guid invoiceId, CancelInvoiceRequest request, CancellationToken ct = default)
    {
        var invoice = await db.Set<Invoice>().Include(i => i.Lines).Include(i => i.Payments).FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (invoice is null) return InvoiceNotFound();
        if (invoice.Status != InvoiceStatus.Issued)
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, "Anuliuoti galima tik neapmokėtą sąskaitą.");

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAt = clock.GetUtcNow();
        invoice.CancellationReason = request.Reason.Trim();
        foreach (var p in invoice.Payments.Where(p => p.Status == PaymentStatus.Pending)) p.Status = PaymentStatus.Abandoned;
        if (invoice.SwitchRequestId is { } rid && await db.SwitchRequests.FirstOrDefaultAsync(r => r.Id == rid, ct) is { } sr)
        {
            sr.ServiceFee = null;
            sr.ServiceFeePaidOn = null;
            sr.ServiceFeeNote = $"Sąskaita {invoice.Number} anuliuota: {invoice.CancellationReason}";
        }
        await db.SaveChangesAsync(ct);
        return ServiceResult<InvoiceResponse>.Ok(ToResponse(invoice));
    }

    // ---------- Periodiniai darbai ----------

    public async Task<BillingRunReport> RunScheduledAsync(CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        int issued = 0, ended = 0, reminders = 0, pastDue = 0;

        // Prenumeratos: pasibaigus laikotarpiui – naujas laikotarpis ir sąskaita arba pabaiga.
        var due = await db.Set<HouseholdSubscription>()
            .Where(s => s.Status != SubscriptionStatus.Cancelled && s.CurrentPeriodEnd < today).ToListAsync(ct);
        foreach (var sub in due)
        {
            var settings = await LoadSettingsAsync(ct);
            if (sub.CancelAtPeriodEnd || !settings.SubscriptionEnabled)
            {
                sub.Status = SubscriptionStatus.Cancelled;
                sub.CancelledAt ??= clock.GetUtcNow();
                ended++;
                await db.SaveChangesAsync(ct);
                continue;
            }
            sub.CurrentPeriodStart = sub.CurrentPeriodEnd.AddDays(1);
            sub.CurrentPeriodEnd = sub.CurrentPeriodStart.AddMonths(1).AddDays(-1);
            sub.MonthlyPrice = settings.SubscriptionMonthlyPrice;
            await db.SaveChangesAsync(ct);
            if ((await IssueSubscriptionInvoiceAsync(sub, ct)).IsSuccess) issued++;
        }

        // Vėluojančios sąskaitos: vienas priminimas; prenumerata – PastDue, po SubscriptionGraceDays – nutraukiama.
        var overdue = await db.Set<Invoice>()
            .Where(i => i.Status == InvoiceStatus.Issued && i.DueDate < today && i.HouseholdId != null).ToListAsync(ct);
        foreach (var invoice in overdue)
        {
            if (invoice.ReminderSentAt is null)
            {
                invoice.ReminderSentAt = clock.GetUtcNow();
                await SendSafeAsync(invoice.BuyerEmail, $"Priminimas: neapmokėta sąskaita {invoice.Number}",
                    $"Sveiki,\n\nsąskaitos {invoice.Number} ({LtFormat.Eur(invoice.Total)}) apmokėjimo terminas buvo {invoice.DueDate:yyyy-MM-dd}.\n"
                    + $"Apmokėti: {app.Value.Link($"billing/invoices/{invoice.Id}")}\n\nJei jau sumokėjote – ačiū, šį laišką galite ignoruoti.", ct);
                reminders++;
            }
            if (invoice.Kind != InvoiceKind.Subscription) continue;
            var sub = await db.Set<HouseholdSubscription>()
                .FirstOrDefaultAsync(s => s.HouseholdId == invoice.HouseholdId && s.Status != SubscriptionStatus.Cancelled, ct);
            if (sub is null) continue;
            if (invoice.DueDate.AddDays(SubscriptionGraceDays) < today)
            {
                sub.Status = SubscriptionStatus.Cancelled;
                sub.CancelledAt = clock.GetUtcNow();
                ended++;
            }
            else if (sub.Status == SubscriptionStatus.Active)
            {
                sub.Status = SubscriptionStatus.PastDue;
                pastDue++;
            }
        }
        await db.SaveChangesAsync(ct);
        return new BillingRunReport(issued, ended, reminders, pastDue);
    }

    // ---------- Sąskaitų išrašymas ----------

    private async Task<ServiceResult<InvoiceResponse>> IssueSubscriptionInvoiceAsync(HouseholdSubscription sub, CancellationToken ct)
    {
        var description = $"SąskaitųAgentas.lt prenumerata {sub.CurrentPeriodStart:yyyy-MM-dd}–{sub.CurrentPeriodEnd:yyyy-MM-dd}";
        return await IssueAsync(sub.HouseholdId, InvoiceKind.Subscription, description, "mėn.", sub.MonthlyPrice, null, i =>
        {
            i.PeriodStart = sub.CurrentPeriodStart;
            i.PeriodEnd = sub.CurrentPeriodEnd;
        }, ct);
    }

    /// <summary>
    /// Išrašo sąskaitą: numeris imamas iš <see cref="BillingSettings.NextInvoiceNumber"/> užrakinus nustatymų eilutę
    /// (<c>FOR UPDATE</c>) toje pačioje transakcijoje – numeracija be tarpų ir be dublikatų. <paramref name="total"/> –
    /// mokėtina suma su PVM (jei pardavėjas PVM mokėtojas, PVM išskiriamas iš jos).
    /// </summary>
    private async Task<ServiceResult<InvoiceResponse>> IssueAsync(
        Guid householdId, InvoiceKind kind, string description, string unit, decimal total, Guid? issuedBy,
        Action<Invoice> configure, CancellationToken ct)
    {
        var buyer = await db.Users.AsNoTracking()
            .Where(u => u.HouseholdId == householdId)
            .OrderBy(u => u.HouseholdRole == HouseholdRole.Owner ? 0 : 1).ThenBy(u => u.CreatedAt)
            .Select(u => new { u.FullName, u.Email }).FirstOrDefaultAsync(ct);
        if (buyer is null) return ServiceResult<InvoiceResponse>.Fail(ServiceError.NotFound, "Namų ūkis neturi narių.");

        var strategy = db.Database.CreateExecutionStrategy();
        var invoice = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var settings = await db.Set<BillingSettings>()
                .FromSql($"SELECT * FROM billing_settings WHERE id = {BillingSettings.SingletonId} FOR UPDATE").FirstAsync(ct);
            if (!settings.SellerDetailsComplete) return null;

            var today = LocalCalendar.Today(clock);
            var vatRate = settings.IsVatPayer ? settings.VatRatePercent : (decimal?)null;
            var subtotal = vatRate is { } rate ? Round(total / (1 + rate / 100m)) : total;
            var number = settings.NextInvoiceNumber;
            settings.NextInvoiceNumber++;

            var seller = new InvoiceSeller(settings.SellerName, settings.SellerCompanyCode, settings.SellerVatCode,
                settings.SellerAddress, settings.SellerBankAccount, settings.SellerEmail);
            var created = new Invoice
            {
                Id = Guid.CreateVersion7(),
                HouseholdId = householdId,
                Series = settings.InvoiceSeries,
                SequenceNumber = number,
                Number = $"{settings.InvoiceSeries}-{number:D6}",
                Kind = kind,
                IssueDate = today,
                DueDate = today.AddDays(settings.PaymentTermDays),
                BuyerName = buyer.FullName,
                BuyerEmail = buyer.Email,
                SellerJson = JsonSerializer.Serialize(seller, Json),
                Subtotal = subtotal,
                VatRatePercent = vatRate,
                VatAmount = total - subtotal,
                Total = total,
                IssuedByUserId = issuedBy,
                Lines =
                [
                    new InvoiceLine { Id = Guid.CreateVersion7(), Position = 1, Description = description, Unit = unit, Quantity = 1, UnitPrice = subtotal, Amount = subtotal },
                ],
            };
            configure(created);
            db.Add(created);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return created;
        });
        if (invoice is null)
            return ServiceResult<InvoiceResponse>.Fail(ServiceError.Conflict, "Neužpildyti pardavėjo rekvizitai – sąskaitos išrašyti negalima.");

        logger.LogInformation("Išrašyta sąskaita {Number} ({Kind}, {Total} €) namų ūkiui {HouseholdId}", invoice.Number, kind, total, householdId);
        await SendSafeAsync(invoice.BuyerEmail, $"Sąskaita {invoice.Number}",
            $"Sveiki,\n\nišrašyta sąskaita {invoice.Number} – {LtFormat.Eur(invoice.Total)}, apmokėti iki {invoice.DueDate:yyyy-MM-dd}.\n"
            + $"{description}\n\nPeržiūrėti ir apmokėti: {app.Value.Link($"billing/invoices/{invoice.Id}")}", ct);
        return ServiceResult<InvoiceResponse>.Ok(ToResponse(invoice));
    }

    // ---------- Pagalbinės ----------

    private bool ProviderUsable()
    {
        var settings = paymentOptions.Value;
        return provider.Kind switch
        {
            PaymentProviderKind.Test => true,
            PaymentProviderKind.Paysera => settings.Paysera.ProjectId > 0 && !string.IsNullOrEmpty(settings.Paysera.Password),
            _ => false,
        };
    }

    private async Task<BillingSettings> LoadSettingsAsync(CancellationToken ct) =>
        await db.Set<BillingSettings>().AsNoTracking().FirstOrDefaultAsync(s => s.Id == BillingSettings.SingletonId, ct) ?? new BillingSettings();

    private BillingSettingsResponse SettingsResponse(BillingSettings s) =>
        BillingSettingsResponse.From(s, provider.Name, provider.Kind == PaymentProviderKind.Test || paymentOptions.Value.Paysera.TestMode);

    private InvoiceResponse ToResponse(Invoice i)
    {
        var today = LocalCalendar.Today(clock);
        var seller = JsonSerializer.Deserialize<InvoiceSeller>(i.SellerJson, Json)!;
        return new InvoiceResponse(
            i.Id, i.Number, i.Kind, i.Status, i.VatRatePercent is null ? "Sąskaita faktūra" : "PVM sąskaita faktūra",
            i.IssueDate, i.DueDate, seller, i.BuyerName, i.BuyerEmail,
            i.Lines.OrderBy(l => l.Position).Select(l => new InvoiceLineResponse(l.Description, l.Quantity, l.Unit, l.UnitPrice, l.Amount)).ToList(),
            i.Subtotal, i.VatRatePercent, i.VatAmount, i.Total, i.Currency, i.SwitchRequestId, i.PeriodStart, i.PeriodEnd,
            i.PaidAt, i.PaidVia, i.CancelledAt, i.CancellationReason,
            i.Status == InvoiceStatus.Issued && i.DueDate < today,
            i.Status == InvoiceStatus.Issued && ProviderUsable(),
            i.Payments.OrderByDescending(p => p.CreatedAt).Select(p => new PaymentResponse(
                p.Id, p.Provider, p.Status, p.Amount, p.Method, p.IsTest, p.FailureReason, p.CreatedAt, p.CompletedAt)).ToList());
    }

    private static InvoiceListItem ToListItem(Invoice i, DateOnly today) => new(
        i.Id, i.Number, i.Kind, i.Status, i.IssueDate, i.DueDate, i.Total, i.Currency, i.BuyerName, i.HouseholdId, i.PaidAt,
        i.Status == InvoiceStatus.Issued && i.DueDate < today);

    private async Task SendSafeAsync(string to, string subject, string body, CancellationToken ct)
    {
        try
        {
            await email.SendAsync(to, subject, body, ct);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Nepavyko išsiųsti laiško „{Subject}“", subject);
        }
    }

    private static (string? First, string? Last) SplitName(string fullName)
    {
        var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch { 0 => (null, null), 1 => (parts[0], null), _ => (parts[0], parts[1]) };
    }

    private static ServiceResult<InvoiceResponse> InvoiceNotFound(string message = "Sąskaita nerasta.") =>
        ServiceResult<InvoiceResponse>.Fail(ServiceError.NotFound, message);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

/// <summary>Kasdien: prenumeratų sąskaitos ir priminimai apie vėluojančius mokėjimus.</summary>
public class BillingWorker(IServiceScopeFactory scopes, TimeProvider clock, IConfiguration config, ILogger<BillingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Payments:WorkerEnabled", true)) return;
        try { await Task.Delay(TimeSpan.FromMinutes(2), clock, stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var report = await scope.ServiceProvider.GetRequiredService<IBillingService>().RunScheduledAsync(stoppingToken);
                if (report != new BillingRunReport(0, 0, 0, 0))
                    logger.LogInformation("Mokėjimų darbai: {Report}", report);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Mokėjimų periodiniai darbai nepavyko");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
