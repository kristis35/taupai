using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(p => p.Name).IsUnique();
        builder.Property(p => p.Website).HasMaxLength(300);
        // PostgreSQL text[] su kategorijų pavadinimais (ne skaičiais), kaip ir kiti enum stulpeliai.
        builder.PrimitiveCollection(p => p.Categories).ElementType(e => e.HasConversion<string>());

        builder.HasMany(p => p.Contracts)
            .WithOne(c => c.Provider)
            .HasForeignKey(c => c.ProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(ProviderSeed.All);
    }
}

/// <summary>Pradinis Lietuvos teikėjų katalogas. Id fiksuoti, kad migracijos būtų deterministinės.</summary>
internal static class ProviderSeed
{
    private static readonly DateTimeOffset Seeded = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    private static Provider P(string id, string name, string website, params ContractCategory[] categories) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        Website = website,
        Categories = [.. categories],
        CreatedAt = Seeded,
        UpdatedAt = Seeded,
    };

    public static readonly Provider[] All =
    [
        P("0193a000-0000-7000-8000-000000000001", "Ignitis", "https://ignitis.lt", ContractCategory.Electricity),
        P("0193a000-0000-7000-8000-000000000002", "Elektrum Lietuva", "https://elektrum.lt", ContractCategory.Electricity),
        P("0193a000-0000-7000-8000-000000000003", "Enefit", "https://enefit.lt", ContractCategory.Electricity),
        P("0193a000-0000-7000-8000-000000000004", "Perlas Energija", "https://perlasenergija.lt", ContractCategory.Electricity),
        P("0193a000-0000-7000-8000-000000000005", "Telia", "https://telia.lt",
            ContractCategory.Mobile, ContractCategory.Internet, ContractCategory.Tv),
        P("0193a000-0000-7000-8000-000000000006", "Bitė", "https://bite.lt",
            ContractCategory.Mobile, ContractCategory.Internet, ContractCategory.Tv),
        P("0193a000-0000-7000-8000-000000000007", "Tele2", "https://tele2.lt", ContractCategory.Mobile, ContractCategory.Internet),
        P("0193a000-0000-7000-8000-000000000008", "Pildyk", "https://pildyk.lt", ContractCategory.Mobile),
        P("0193a000-0000-7000-8000-000000000009", "Cgates", "https://cgates.lt", ContractCategory.Internet, ContractCategory.Tv),
        P("0193a000-0000-7000-8000-00000000000a", "Init", "https://init.lt", ContractCategory.Internet, ContractCategory.Tv),
        P("0193a000-0000-7000-8000-00000000000b", "Go3", "https://go3.lt", ContractCategory.Tv, ContractCategory.Subscription),
        P("0193a000-0000-7000-8000-00000000000c", "Netflix", "https://netflix.com", ContractCategory.Subscription),
        P("0193a000-0000-7000-8000-00000000000d", "Spotify", "https://spotify.com", ContractCategory.Subscription),
    ];
}
