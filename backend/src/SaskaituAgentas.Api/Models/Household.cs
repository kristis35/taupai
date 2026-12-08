namespace SaskaituAgentas.Api.Models;

/// <summary>Namų ūkis – pagrindinis kliento vienetas. Jam priklauso vartotojai ir sutartys.</summary>
public class Household
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Miestas / savivaldybė – pasiūlymai (pvz. internetas) priklauso nuo vietovės.</summary>
    public string? City { get; set; }

    /// <summary>Gyventojų skaičius – naudojamas elektros suvartojimui įvertinti.</summary>
    public int? ResidentCount { get; set; }

    /// <summary>Prieš kiek dienų iki sutarties pabaigos priminti ir iš naujo patikrinti kainas.</summary>
    public int RenewalReminderDays { get; set; } = DefaultRenewalReminderDays;

    public const int DefaultRenewalReminderDays = 30;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<User> Members { get; set; } = [];
    public List<Contract> Contracts { get; set; } = [];
    public List<Document> Documents { get; set; } = [];
}
