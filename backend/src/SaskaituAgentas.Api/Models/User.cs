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
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<RefreshToken> RefreshTokens { get; set; } = [];
    public List<PasswordResetToken> PasswordResetTokens { get; set; } = [];
}
