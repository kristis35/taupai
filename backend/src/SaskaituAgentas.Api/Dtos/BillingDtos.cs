using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Pardavėjo rekvizitai sąskaitoje (momentinė kopija).</summary>
public record InvoiceSeller(
    string Name,
    string CompanyCode,
    string? VatCode,
    string Address,
    string? BankAccount,
    string? Email);

public record InvoiceLineResponse(string Description, decimal Quantity, string Unit, decimal UnitPrice, decimal Amount);

public record InvoiceListItem(
    Guid Id,
    string Number,
    InvoiceKind Kind,
    InvoiceStatus Status,
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal Total,
    string Currency,
    string BuyerName,
    Guid? HouseholdId,
    DateTimeOffset? PaidAt,
    bool Overdue);

public record InvoiceResponse(
    Guid Id,
    string Number,
    InvoiceKind Kind,
    InvoiceStatus Status,
    /// <summary>„PVM sąskaita faktūra“ arba „Sąskaita faktūra“.</summary>
    string Title,
    DateOnly IssueDate,
    DateOnly DueDate,
    InvoiceSeller Seller,
    string BuyerName,
    string BuyerEmail,
    IReadOnlyList<InvoiceLineResponse> Lines,
    decimal Subtotal,
    decimal? VatRatePercent,
    decimal VatAmount,
    decimal Total,
    string Currency,
    Guid? SwitchRequestId,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    DateTimeOffset? PaidAt,
    string? PaidVia,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    bool Overdue,
    /// <summary>Ar klientas gali apmokėti internetu (sąskaita išrašyta ir mokėjimų tiekėjas sukonfigūruotas).</summary>
    bool CanPayOnline,
    IReadOnlyList<PaymentResponse> Payments);

public record PaymentResponse(
    Guid Id,
    string Provider,
    PaymentStatus Status,
    decimal Amount,
    string? Method,
    bool IsTest,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public record CheckoutResponse(Guid PaymentId, string RedirectUrl);

public record SubscriptionResponse(
    Guid Id,
    SubscriptionStatus Status,
    decimal MonthlyPrice,
    DateOnly CurrentPeriodStart,
    DateOnly CurrentPeriodEnd,
    bool CancelAtPeriodEnd,
    DateTimeOffset StartedAt)
{
    public static SubscriptionResponse From(HouseholdSubscription s) =>
        new(s.Id, s.Status, s.MonthlyPrice, s.CurrentPeriodStart, s.CurrentPeriodEnd, s.CancelAtPeriodEnd, s.StartedAt);
}

/// <summary>Kliento mokėjimų puslapis: kainodara, prenumerata, sąskaitos.</summary>
public record BillingOverviewResponse(
    bool SavingsShareEnabled,
    decimal SavingsSharePercent,
    bool SubscriptionEnabled,
    decimal SubscriptionMonthlyPrice,
    SubscriptionResponse? Subscription,
    /// <summary>Patikrintas (administratoriaus užfiksuotas) metinis sutaupymas iš užbaigtų keitimų, €.</summary>
    decimal VerifiedAnnualSavings,
    decimal Outstanding,
    IReadOnlyList<InvoiceListItem> Invoices);

public record TestCheckoutRequest(bool Success = true);

/// <summary>Bandomojo mokėjimo puslapio informacija.</summary>
public record TestCheckoutResponse(Guid PaymentId, Guid InvoiceId, string InvoiceNumber, decimal Amount, PaymentStatus Status);

// ---------- Administravimas ----------

public record BillingSettingsResponse(
    bool SavingsShareEnabled,
    decimal SavingsSharePercent,
    decimal MinimumFee,
    bool SubscriptionEnabled,
    decimal SubscriptionMonthlyPrice,
    string InvoiceSeries,
    int NextInvoiceNumber,
    int PaymentTermDays,
    decimal VatRatePercent,
    string SellerName,
    string SellerCompanyCode,
    string? SellerVatCode,
    string SellerAddress,
    string? SellerBankAccount,
    string? SellerEmail,
    bool SellerDetailsComplete,
    /// <summary>Aktyvus mokėjimų tiekėjas (konfigūracijoje): Test arba Paysera.</summary>
    string PaymentProvider,
    bool PaymentProviderTestMode)
{
    public static BillingSettingsResponse From(BillingSettings s, string provider, bool testMode) => new(
        s.SavingsShareEnabled, s.SavingsSharePercent, s.MinimumFee, s.SubscriptionEnabled, s.SubscriptionMonthlyPrice,
        s.InvoiceSeries, s.NextInvoiceNumber, s.PaymentTermDays, s.VatRatePercent, s.SellerName, s.SellerCompanyCode,
        s.SellerVatCode, s.SellerAddress, s.SellerBankAccount, s.SellerEmail, s.SellerDetailsComplete, provider, testMode);
}

public record UpdateBillingSettingsRequest(
    bool SavingsShareEnabled,
    [Range(0, 100)] decimal SavingsSharePercent,
    [Range(0, 1000)] decimal MinimumFee,
    bool SubscriptionEnabled,
    [Range(0, 1000)] decimal SubscriptionMonthlyPrice,
    [Required, RegularExpression("^[A-Z0-9]{1,10}$", ErrorMessage = "Serija – iki 10 didžiųjų raidžių ar skaitmenų.")] string InvoiceSeries,
    [Range(0, 120)] int PaymentTermDays,
    [Range(0, 100)] decimal VatRatePercent,
    [Required, StringLength(200)] string SellerName,
    [Required, StringLength(50)] string SellerCompanyCode,
    [StringLength(50)] string? SellerVatCode,
    [Required, StringLength(300)] string SellerAddress,
    [StringLength(50)] string? SellerBankAccount,
    [EmailAddress, StringLength(320)] string? SellerEmail);

/// <summary>Sąskaitos už sutaupymą peržiūra prieš išrašant.</summary>
public record SavingsInvoicePreview(
    Guid SwitchRequestId,
    bool CanIssue,
    /// <summary>Kodėl negalima išrašyti (pvz. neužfiksuotas faktinis sutaupymas).</summary>
    string? Reason,
    decimal? VerifiedAnnualSavings,
    decimal SavingsSharePercent,
    decimal? Fee,
    Guid? ExistingInvoiceId,
    string? ExistingInvoiceNumber);

public record MarkInvoicePaidRequest(
    [Required] DateOnly PaidOn,
    [Required, StringLength(100, MinimumLength = 1)] string PaidVia);

public record CancelInvoiceRequest([Required, StringLength(500, MinimumLength = 3)] string Reason);

public record AdminInvoiceListResponse(IReadOnlyList<InvoiceListItem> Items, int Total, decimal OutstandingTotal, decimal PaidLast30Days);
