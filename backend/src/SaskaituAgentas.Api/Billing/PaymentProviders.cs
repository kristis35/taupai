using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Microsoft.Extensions.Options;

namespace SaskaituAgentas.Api.Billing;

public enum PaymentProviderKind
{
    /// <summary>Bandomasis tiekėjas: mokėjimo puslapis – pačioje programoje, pinigai nejuda. Tik kūrimui ir testams.</summary>
    Test,

    /// <summary>Paysera Checkout (bankų nuorodos, kortelės).</summary>
    Paysera,

    /// <summary>Mokėjimų internetu nėra: klientai moka pavedimu, administratorius pažymi apmokėjimą.</summary>
    None,
}

public class PaymentSettings
{
    public const string Section = "Payments";

    public PaymentProviderKind Provider { get; set; } = PaymentProviderKind.Test;

    /// <summary>Leisti bandomąjį tiekėją produkcijoje (numatytai ne – kitaip sąskaitas būtų galima „apmokėti“ nemokant).</summary>
    public bool AllowTestProviderInProduction { get; set; }

    public PayseraSettings Paysera { get; set; } = new();
}

public class PayseraSettings
{
    /// <summary>Paysera projekto ID (Checkout projektas).</summary>
    public int ProjectId { get; set; }

    /// <summary>Projekto slaptažodis (sign / ss1 parašams). Laikyti tik aplinkos kintamuosiuose.</summary>
    public string? Password { get; set; }

    /// <summary>Bandomieji mokėjimai (Paysera <c>test=1</c>). Produkcijoje – false.</summary>
    public bool TestMode { get; set; } = true;

    [Url] public string PaymentUrl { get; set; } = "https://www.paysera.com/pay/";

    /// <summary>
    /// Paysera viešasis raktas (PEM, https://www.paysera.com/download/public.key). Nurodžius tikrinamas ir RSA parašas
    /// <c>ss2</c>, ne tik <c>ss1</c>.
    /// </summary>
    public string? PublicKeyPem { get; set; }

    /// <summary>Mokėjimo puslapio kalba (LIT, ENG, ...).</summary>
    public string Language { get; set; } = "LIT";
}

/// <summary>Užklausa sukurti apmokėjimą: klientas nukreipiamas į tiekėjo mokėjimo puslapį.</summary>
public record CheckoutRequest(
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string Description,
    string PayerEmail,
    string? PayerFirstName,
    string? PayerLastName,
    string AcceptUrl,
    string CancelUrl,
    string CallbackUrl);

/// <summary>Tiekėjo pranešimas apie mokėjimo rezultatą (jau patikrintas parašas).</summary>
public record PaymentNotification(
    Guid PaymentId,
    PaymentNotificationStatus Status,
    /// <summary>Suma centais, kaip ją patvirtino tiekėjas.</summary>
    long AmountCents,
    string Currency,
    string? ProviderReference,
    string? Method,
    bool IsTest);

public enum PaymentNotificationStatus
{
    Succeeded,
    Failed,

    /// <summary>Tarpinė būsena (pvz. laukiama banko patvirtinimo) – nieko nekeičiama.</summary>
    Pending,
}

public interface IPaymentProvider
{
    PaymentProviderKind Kind { get; }

    /// <summary>Tiekėjo pavadinimas, saugomas prie mokėjimo.</summary>
    string Name { get; }

    /// <summary>Adresas, į kurį nukreipiamas klientas apmokėti.</summary>
    string CreateCheckoutUrl(CheckoutRequest request);

    /// <summary>Patikrina pranešimo parašą ir jį iššifruoja. Null – parašas neteisingas arba duomenys sugadinti.</summary>
    PaymentNotification? ParseNotification(IReadOnlyDictionary<string, string> parameters);
}

/// <summary>Bandomasis tiekėjas: „mokėjimo puslapis“ – frontend'e, rezultatas patvirtinamas per testinį API maršrutą.</summary>
public class TestPaymentProvider(IOptions<Configuration.AppSettings> app) : IPaymentProvider
{
    public PaymentProviderKind Kind => PaymentProviderKind.Test;
    public string Name => "Test";

    public string CreateCheckoutUrl(CheckoutRequest request) =>
        app.Value.Link($"billing/test-checkout?payment={request.PaymentId}");

    public PaymentNotification? ParseNotification(IReadOnlyDictionary<string, string> parameters) => null;
}

/// <summary>Kai mokėjimai internetu neįjungti (Payments:Provider=None).</summary>
public class NoPaymentProvider : IPaymentProvider
{
    public PaymentProviderKind Kind => PaymentProviderKind.None;
    public string Name => "Pavedimas";

    public string CreateCheckoutUrl(CheckoutRequest request) =>
        throw new InvalidOperationException("Mokėjimai internetu neįjungti.");

    public PaymentNotification? ParseNotification(IReadOnlyDictionary<string, string> parameters) => null;
}

/// <summary>
/// Paysera Checkout (specifikacija 1.9): parametrai užkoduojami base64 (URL saugiu variantu), pasirašomi
/// <c>sign = md5(data + slaptažodis)</c>. Pranešime (callback) tikrinamas <c>ss1</c> ir, jei nurodytas viešasis
/// raktas, RSA parašas <c>ss2</c>. Į pranešimą reikia atsakyti tekstu „OK“.
/// Žr. https://developers.paysera.com/guides/checkout-classic/getting-started/making-your-first-payment/custom-integration
/// </summary>
public class PayseraPaymentProvider(IOptions<PaymentSettings> options, ILogger<PayseraPaymentProvider> logger) : IPaymentProvider
{
    public const string Version = "1.9";

    public PaymentProviderKind Kind => PaymentProviderKind.Paysera;
    public string Name => "Paysera";

    private PayseraSettings Settings => options.Value.Paysera;

    public string CreateCheckoutUrl(CheckoutRequest request)
    {
        var s = Settings;
        if (s.ProjectId <= 0 || string.IsNullOrEmpty(s.Password))
            throw new InvalidOperationException("Nesukonfigūruotas Paysera projektas (Payments:Paysera:ProjectId, Payments:Paysera:Password).");

        var parameters = new List<KeyValuePair<string, string>>
        {
            new("projectid", s.ProjectId.ToString(CultureInfo.InvariantCulture)),
            new("orderid", request.PaymentId.ToString("N")),
            new("amount", ToCents(request.Amount).ToString(CultureInfo.InvariantCulture)),
            new("currency", request.Currency),
            new("country", "LT"),
            new("lang", s.Language),
            new("p_email", request.PayerEmail),
            new("accepturl", request.AcceptUrl),
            new("cancelurl", request.CancelUrl),
            new("callbackurl", request.CallbackUrl),
            new("version", Version),
        };
        if (request.PayerFirstName is { Length: > 0 } first) parameters.Add(new("p_firstname", first));
        if (request.PayerLastName is { Length: > 0 } last) parameters.Add(new("p_lastname", last));
        if (s.TestMode) parameters.Add(new("test", "1"));

        var data = Encode(parameters);
        var sign = Md5Hex(data + s.Password);
        return $"{s.PaymentUrl}?data={Uri.EscapeDataString(data)}&sign={sign}";
    }

    public PaymentNotification? ParseNotification(IReadOnlyDictionary<string, string> parameters)
    {
        var s = Settings;
        if (string.IsNullOrEmpty(s.Password)) return null;
        if (!parameters.TryGetValue("data", out var data) || string.IsNullOrEmpty(data)) return null;
        if (!parameters.TryGetValue("ss1", out var ss1) || !FixedEquals(ss1, Md5Hex(data + s.Password)))
        {
            logger.LogWarning("Paysera pranešimas atmestas: neteisingas ss1 parašas");
            return null;
        }
        if (!string.IsNullOrWhiteSpace(s.PublicKeyPem) && !VerifyRsa(data, parameters.GetValueOrDefault("ss2"), s.PublicKeyPem))
        {
            logger.LogWarning("Paysera pranešimas atmestas: neteisingas ss2 parašas");
            return null;
        }

        IReadOnlyDictionary<string, string> fields;
        try
        {
            fields = Decode(data);
        }
        catch (FormatException)
        {
            return null;
        }

        if (fields.GetValueOrDefault("projectid") != s.ProjectId.ToString(CultureInfo.InvariantCulture)) return null;
        if (!Guid.TryParseExact(fields.GetValueOrDefault("orderid"), "N", out var paymentId)) return null;
        if (!long.TryParse(fields.GetValueOrDefault("amount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount)) return null;

        var status = fields.GetValueOrDefault("status") switch
        {
            "1" => PaymentNotificationStatus.Succeeded, // vienintelis „apmokėta“ statusas
            "0" => PaymentNotificationStatus.Failed,
            _ => PaymentNotificationStatus.Pending, // 2 – priimta, 3 – papildoma informacija, 4 – be banko patvirtinimo
        };
        return new PaymentNotification(paymentId, status, amount, fields.GetValueOrDefault("currency") ?? "",
            fields.GetValueOrDefault("requestid"), fields.GetValueOrDefault("payment"), fields.GetValueOrDefault("test") == "1");
    }

    public static long ToCents(decimal amount) => (long)Math.Round(amount * 100, MidpointRounding.AwayFromZero);

    public static string Encode(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        var query = string.Join("&", parameters.Select(p => $"{HttpUtility.UrlEncode(p.Key)}={HttpUtility.UrlEncode(p.Value)}"));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(query)).Replace('/', '_').Replace('+', '-');
    }

    public static IReadOnlyDictionary<string, string> Decode(string data)
    {
        var base64 = data.Replace('_', '/').Replace('-', '+');
        var query = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
        var parsed = HttpUtility.ParseQueryString(query);
        return parsed.AllKeys.Where(k => k is not null).ToDictionary(k => k!, k => parsed[k] ?? "");
    }

    public static string Md5Hex(string value) =>
#pragma warning disable CA5351 // Paysera specifikacija reikalauja MD5 (su slaptažodžiu); RSA parašas tikrinamas papildomai
        Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(value)));
#pragma warning restore CA5351

    private static bool VerifyRsa(string data, string? signature, string publicKeyPem)
    {
        if (string.IsNullOrEmpty(signature)) return false;
        try
        {
            var bytes = Convert.FromBase64String(signature.Replace('_', '/').Replace('-', '+'));
            using var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
#pragma warning disable CA5350 // ss2 – Paysera RSA-SHA1 parašas (specifikacija)
            return rsa.VerifyData(Encoding.UTF8.GetBytes(data), bytes, HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
#pragma warning restore CA5350
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    private static bool FixedEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a.ToLowerInvariant()), Encoding.ASCII.GetBytes(b));
}
