namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Kvietimas prisijungti prie namų ūkio (NEXT-02). Nuorodoje – atsitiktinis žetonas; DB saugoma tik jo SHA-256 maiša.
/// </summary>
public class HouseholdInvitation
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    /// <summary>Kviečiamo asmens el. paštas (mažosiomis raidėmis). Priimti gali tik šiuo el. paštu prisijungęs / užsiregistravęs.</summary>
    public required string Email { get; set; }

    /// <summary>Vaidmuo, kurį gaus priėmęs kvietimą.</summary>
    public HouseholdRole Role { get; set; } = HouseholdRole.Member;

    public required string TokenHash { get; set; }

    public Guid? InvitedByUserId { get; set; }
    public required string InvitedByName { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public Guid? AcceptedByUserId { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsPending(DateTimeOffset now) => AcceptedAt is null && RevokedAt is null && ExpiresAt > now;
}
