namespace SaskaituAgentas.Api.Models;

/// <summary>Prisijungiantis asmuo. Kiekvienas vartotojas priklauso vienam namų ūkiui.</summary>
public class User
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public required string PasswordHash { get; set; }

    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }
    public HouseholdRole HouseholdRole { get; set; } = HouseholdRole.Owner;

    /// <summary>Sistemos vaidmuo: <see cref="UserRole.Customer"/> arba <see cref="UserRole.Admin"/>.</summary>
    public UserRole Role { get; set; } = UserRole.Customer;

    public DateTimeOffset? LastLoginAt { get; set; }

    // --- Dviejų veiksnių autentifikacija (TOTP). Paslaptys saugomos užšifruotos (ASP.NET Data Protection). ---

    /// <summary>Įjungto TOTP paslaptis (užšifruota). Null – MFA neįjungtas.</summary>
    public string? MfaSecret { get; set; }

    /// <summary>Kol MFA tik nustatomas: sugeneruota, bet dar kodu nepatvirtinta paslaptis (užšifruota).</summary>
    public string? MfaPendingSecret { get; set; }

    public DateTimeOffset? MfaEnabledAt { get; set; }

    /// <summary>Paskutinio panaudoto TOTP kodo laiko žingsnis – tas pats kodas antrą kartą nepriimamas.</summary>
    public long? MfaLastUsedStep { get; set; }

    /// <summary>Nepanaudotų atsarginių kodų SHA-256 maišos.</summary>
    public List<string> MfaRecoveryCodeHashes { get; set; } = [];

    public bool MfaEnabled => MfaEnabledAt is not null && MfaSecret is not null;

    // --- Apsauga nuo slaptažodžių spėliojimo ---

    /// <summary>Nesėkmingi prisijungimo (slaptažodžio ar MFA kodo) bandymai iš eilės.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>Iki kada paskyra laikinai užrakinta po per daug nesėkmingų bandymų.</summary>
    public DateTimeOffset? LockoutEndsAt { get; set; }

    // --- Teisiniai sutikimai (REL-03) ---

    /// <summary>Kada vartotojas sutiko su paslaugų sąlygomis ir susipažino su privatumo politika.</summary>
    public DateTimeOffset? TermsAcceptedAt { get; set; }

    /// <summary>Su kuria sąlygų / politikos versija sutiko (<c>LegalDocuments.Version</c>).</summary>
    public string? TermsVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<RefreshToken> RefreshTokens { get; set; } = [];
    public List<PasswordResetToken> PasswordResetTokens { get; set; } = [];
}
