using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class PriceSourceConfiguration : IEntityTypeConfiguration<PriceSource>
{
    public void Configure(EntityTypeBuilder<PriceSource> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.Url).HasMaxLength(500).IsRequired();
        builder.Property(s => s.Permission).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.PermissionNote).HasMaxLength(1000).IsRequired();
        builder.Property(s => s.LastStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.LastError).HasMaxLength(1000);
        builder.Property(s => s.ETag).HasMaxLength(200);
        builder.Property(s => s.LastModified).HasMaxLength(100);
        builder.Property(s => s.LastContentHash).HasMaxLength(64);
        builder.HasOne(s => s.Provider).WithMany().HasForeignKey(s => s.ProviderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PriceImportRunConfiguration : IEntityTypeConfiguration<PriceImportRun>
{
    public void Configure(EntityTypeBuilder<PriceImportRun> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.WarningsJson).HasColumnType("jsonb");
        builder.Property(r => r.Error).HasMaxLength(1000);
        builder.HasIndex(r => new { r.PriceSourceId, r.StartedAt });
        builder.HasOne(r => r.PriceSource).WithMany().HasForeignKey(r => r.PriceSourceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PriceChangeProposalConfiguration : IEntityTypeConfiguration<PriceChangeProposal>
{
    public void Configure(EntityTypeBuilder<PriceChangeProposal> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.MonthlyFee).HasPrecision(10, 2);
        builder.Property(p => p.EnergyPricePerKwh).HasPrecision(10, 5);
        builder.Property(p => p.DiscountedMonthlyFee).HasPrecision(10, 2);
        builder.Property(p => p.OneTimeFee).HasPrecision(10, 2);
        builder.Property(p => p.CurrentMonthlyFee).HasPrecision(10, 2);
        builder.Property(p => p.CurrentEnergyPricePerKwh).HasPrecision(10, 5);
        builder.Property(p => p.Explanation).HasMaxLength(1000);
        builder.Property(p => p.SourceUrl).HasMaxLength(500).IsRequired();
        builder.HasIndex(p => new { p.Status, p.CreatedAt });
        builder.HasIndex(p => p.ServicePlanId);
        builder.HasOne(p => p.PriceSource).WithMany().HasForeignKey(p => p.PriceSourceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.ServicePlan).WithMany().HasForeignKey(p => p.ServicePlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class MarketPriceMonthConfiguration : IEntityTypeConfiguration<MarketPriceMonth>
{
    public void Configure(EntityTypeBuilder<MarketPriceMonth> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Area).HasMaxLength(8).IsRequired();
        builder.Property(m => m.AveragePriceEurMwh).HasPrecision(10, 2);
        builder.HasIndex(m => new { m.Area, m.Month }).IsUnique();
    }
}

public class MonthlyReportConfiguration : IEntityTypeConfiguration<Analytics.MonthlyReport>
{
    public void Configure(EntityTypeBuilder<Analytics.MonthlyReport> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.DataJson).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(r => new { r.HouseholdId, r.Month }).IsUnique();
        builder.HasOne(r => r.Household).WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
    }
}
