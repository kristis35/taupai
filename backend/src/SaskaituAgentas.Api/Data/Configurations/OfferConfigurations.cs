using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class ServicePlanConfiguration : IEntityTypeConfiguration<ServicePlan>
{
    public void Configure(EntityTypeBuilder<ServicePlan> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.SourceUrl).HasMaxLength(500).IsRequired();
        builder.Property(p => p.EarlyTerminationFee).HasPrecision(10, 2);
        // Paprastas „;“ atskirtas sąrašas (tuščias – visa Lietuva). Ne text[]: EF tuščių primityvių kolekcijų sėkloje
        // nelaiko lygiomis ir kiekvienai migracijai generuotų perteklinius UpdateData.
        builder.Property(p => p.Regions)
            .HasConversion(
                v => string.Join(';', v),
                v => v.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                new ValueComparer<List<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, x) => HashCode.Combine(hash, x.GetHashCode())),
                    v => v.ToList()))
            .HasMaxLength(1000);
        builder.Property(p => p.ElectricityPricing).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.DataGb).HasPrecision(10, 2);
        builder.Property(p => p.InternetTechnology).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.Property(p => p.SubscriptionKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.ExternalId).HasMaxLength(200);
        builder.Property(p => p.ExchangeAddOnPerKwh).HasPrecision(10, 5);

        builder.HasIndex(p => new { p.Category, p.IsActive });
        builder.HasIndex(p => new { p.ProviderId, p.Name }).IsUnique();

        // Teikėjo su planais ištrinti negalima – pirma ištrinami (ar išjungiami) planai.
        builder.HasOne(p => p.Provider)
            .WithMany(p => p.Plans)
            .HasForeignKey(p => p.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(OfferSeed.Plans);
    }
}

public class PlanPriceVersionConfiguration : IEntityTypeConfiguration<PlanPriceVersion>
{
    public void Configure(EntityTypeBuilder<PlanPriceVersion> builder)
    {
        builder.HasKey(v => v.Id);
        builder.Property(v => v.MonthlyFee).HasPrecision(10, 2);
        builder.Property(v => v.EnergyPricePerKwh).HasPrecision(10, 5);
        builder.Property(v => v.DiscountedMonthlyFee).HasPrecision(10, 2);
        builder.Property(v => v.OneTimeFee).HasPrecision(10, 2);
        builder.Property(v => v.SourceUrl).HasMaxLength(500).IsRequired();
        builder.Property(v => v.Notes).HasMaxLength(1000);
        builder.HasIndex(v => new { v.ServicePlanId, v.ValidFrom }).IsUnique();

        builder.HasOne(v => v.ServicePlan)
            .WithMany(p => p.PriceVersions)
            .HasForeignKey(v => v.ServicePlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(OfferSeed.Prices);
    }
}

public class RecommendationConfiguration : IEntityTypeConfiguration<Recommendation>
{
    public void Configure(EntityTypeBuilder<Recommendation> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.CurrentCost).HasPrecision(12, 2);
        builder.Property(r => r.BestSavings).HasPrecision(12, 2);
        builder.Property(r => r.CriteriaJson).HasColumnType("jsonb");
        builder.Property(r => r.AssumptionsJson).HasColumnType("jsonb");
        builder.Property(r => r.ResultJson).HasColumnType("jsonb");
        builder.Property(r => r.Origin).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.AdminNote).HasMaxLength(2000);
        builder.HasIndex(r => new { r.ContractId, r.CreatedAt });
        builder.HasIndex(r => new { r.Status, r.CreatedAt });

        builder.HasOne(r => r.Household)
            .WithMany()
            .HasForeignKey(r => r.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
        // Ištrynus sutartį jos palyginimai nebeaktualūs.
        builder.HasOne(r => r.Contract)
            .WithMany()
            .HasForeignKey(r => r.ContractId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
