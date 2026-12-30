namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Kainodaros ir sąskaitų išrašymo nustatymai (NEXT-01). Viena eilutė (<see cref="SingletonId"/>), keičiama administravime.
/// Pardavėjo rekvizitai įrašomi į kiekvieną sąskaitą momentine kopija – vėliau juos pakeitus senos sąskaitos nesikeičia.
/// </summary>
public class BillingSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    // --- Sutaupymų dalis (pagrindinis modelis) ---

    /// <summary>Ar po užbaigto keitimo išrašoma sąskaita už sutaupymą.</summary>
    public bool SavingsShareEnabled { get; set; } = true;

    /// <summary>Mokestis – procentas nuo patikrinto pirmųjų metų sutaupymo (pvz. 10 % nuo 100 € = 10 €).</summary>
    public decimal SavingsSharePercent { get; set; } = 10m;

    /// <summary>Mažesnės nei ši suma sąskaitos neišrašomos, €.</summary>
    public decimal MinimumFee { get; set; } = 1m;

    // --- Prenumerata (galima, numatytai išjungta) ---

    public bool SubscriptionEnabled { get; set; }

    /// <summary>Prenumeratos kaina per mėnesį su PVM, €.</summary>
    public decimal SubscriptionMonthlyPrice { get; set; } = 4.99m;

    // --- Sąskaitos ---

    /// <summary>Sąskaitų serija, pvz. „SA“ → SA-000001.</summary>
    public string InvoiceSeries { get; set; } = "SA";

    /// <summary>Kitas sąskaitos numeris serijoje (didinamas toje pačioje transakcijoje, kurioje išrašoma sąskaita – be tarpų).</summary>
    public int NextInvoiceNumber { get; set; } = 1;

    public int PaymentTermDays { get; set; } = 14;

    /// <summary>PVM tarifas, %, taikomas tik jei pardavėjas yra PVM mokėtojas (<see cref="SellerVatCode"/> nurodytas).</summary>
    public decimal VatRatePercent { get; set; } = 21m;

    public string SellerName { get; set; } = "";
    public string SellerCompanyCode { get; set; } = "";

    /// <summary>PVM mokėtojo kodas. Tuščias – ne PVM mokėtojas (sąskaita be PVM).</summary>
    public string? SellerVatCode { get; set; }

    public string SellerAddress { get; set; } = "";
    public string? SellerBankAccount { get; set; }
    public string? SellerEmail { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsVatPayer => !string.IsNullOrWhiteSpace(SellerVatCode);

    /// <summary>Ar užpildyti būtini pardavėjo rekvizitai (be jų sąskaitų išrašyti negalima).</summary>
    public bool SellerDetailsComplete =>
        !string.IsNullOrWhiteSpace(SellerName) && !string.IsNullOrWhiteSpace(SellerCompanyCode) && !string.IsNullOrWhiteSpace(SellerAddress);
}

public enum InvoiceKind
{
    /// <summary>Procentas nuo patikrinto sutaupymo po užbaigto keitimo.</summary>
    SavingsShare,

    /// <summary>Mėnesio prenumerata.</summary>
    Subscription,
}

public enum InvoiceStatus
{
    /// <summary>Išrašyta, laukiama apmokėjimo.</summary>
    Issued,
    Paid,

    /// <summary>Anuliuota (pvz. išrašyta per klaidą). Numeris lieka užimtas.</summary>
    Cancelled,
}

/// <summary>
/// Sąskaita faktūra (arba PVM sąskaita faktūra). Pirkėjo ir pardavėjo duomenys – momentinė kopija. Saugoma ir ištrynus
/// namų ūkį (buhalterinės apskaitos dokumentas): tada <see cref="HouseholdId"/> tampa null.
/// </summary>
public class Invoice
{
    public Guid Id { get; set; }
    public Guid? HouseholdId { get; set; }
    public Household? Household { get; set; }

    public required string Series { get; set; }
    public int SequenceNumber { get; set; }

    /// <summary>Pilnas numeris, pvz. „SA-000001“.</summary>
    public required string Number { get; set; }

    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Issued;

    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }

    public required string BuyerName { get; set; }
    public required string BuyerEmail { get; set; }

    /// <summary>Pardavėjo rekvizitai (<c>InvoiceSeller</c>, JSON).</summary>
    public required string SellerJson { get; set; }

    public string Currency { get; set; } = "EUR";

    /// <summary>Suma be PVM, €.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>PVM tarifas, %; null – pardavėjas ne PVM mokėtojas.</summary>
    public decimal? VatRatePercent { get; set; }
    public decimal VatAmount { get; set; }

    /// <summary>Mokėtina suma, €.</summary>
    public decimal Total { get; set; }

    /// <summary>Keitimas, už kurio sutaupymą išrašyta (<see cref="InvoiceKind.SavingsShare"/>).</summary>
    public Guid? SwitchRequestId { get; set; }
    public SwitchRequest? SwitchRequest { get; set; }

    /// <summary>Prenumeratos laikotarpis (<see cref="InvoiceKind.Subscription"/>).</summary>
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>Kaip apmokėta: „Paysera“, „Bankinis pavedimas“ ir pan.</summary>
    public string? PaidVia { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }

    /// <summary>Kada išsiųstas priminimas apie vėluojantį mokėjimą.</summary>
    public DateTimeOffset? ReminderSentAt { get; set; }

    public Guid? IssuedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<InvoiceLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}

public class InvoiceLine
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public int Position { get; set; }
    public required string Description { get; set; }
    public decimal Quantity { get; set; } = 1;
    public required string Unit { get; set; }

    /// <summary>Vieneto kaina be PVM, €.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Eilutės suma be PVM, €.</summary>
    public decimal Amount { get; set; }
}

public enum PaymentStatus
{
    /// <summary>Klientas nukreiptas į mokėjimo puslapį, rezultato dar nėra.</summary>
    Pending,
    Succeeded,
    Failed,

    /// <summary>Pakeistas nauju bandymu arba sąskaita anuliuota.</summary>
    Abandoned,
}

/// <summary>
/// Vienas apmokėjimo bandymas per mokėjimų tiekėją. <see cref="Id"/> naudojamas kaip užsakymo numeris (Paysera
/// <c>orderid</c>), todėl pranešimą galima susieti be papildomų laukų.
/// </summary>
public class Payment
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    /// <summary>Mokėjimų tiekėjas: „Paysera“ arba „Test“.</summary>
    public required string Provider { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";

    /// <summary>Tiekėjo mokėjimo ID (Paysera <c>requestid</c>).</summary>
    public string? ProviderReference { get; set; }

    /// <summary>Mokėjimo būdas, kurį pasirinko klientas (pvz. bankas).</summary>
    public string? Method { get; set; }

    /// <summary>Testinis mokėjimas (tiekėjo bandomoji aplinka) – sąskaita juo nelaikoma apmokėta produkcijoje.</summary>
    public bool IsTest { get; set; }

    public string? FailureReason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public enum SubscriptionStatus
{
    Active,

    /// <summary>Paskutinė sąskaita neapmokėta laiku.</summary>
    PastDue,
    Cancelled,
}

/// <summary>Namų ūkio prenumerata (galima, kai įjungta <see cref="BillingSettings.SubscriptionEnabled"/>). Kas mėnesį išrašoma sąskaita.</summary>
public class HouseholdSubscription
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public decimal MonthlyPrice { get; set; }

    public DateOnly CurrentPeriodStart { get; set; }

    /// <summary>Paskutinė apmokėto / išrašyto laikotarpio diena (imtinai).</summary>
    public DateOnly CurrentPeriodEnd { get; set; }

    /// <summary>Klientas atšaukė – prenumerata baigsis pasibaigus dabartiniam laikotarpiui.</summary>
    public bool CancelAtPeriodEnd { get; set; }

    public Guid? StartedByUserId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
