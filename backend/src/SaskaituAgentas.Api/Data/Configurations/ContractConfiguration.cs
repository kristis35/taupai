using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.ProviderName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.PlanName).HasMaxLength(200);
        builder.Property(c => c.ContractNumber).HasMaxLength(100);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.Property(c => c.MonthlyCost).HasPrecision(10, 2);
        builder.Property(c => c.MonthlyCostAfterDiscount).HasPrecision(10, 2);
        builder.Property(c => c.TerminationFee).HasPrecision(10, 2);
        builder.Property(c => c.TerminationTerms).HasMaxLength(500);
        builder.Property(c => c.SubscriptionKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.BillingCycle).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.Usage).HasConversion<string>().HasMaxLength(16);

        builder.HasIndex(c => c.HouseholdId);
        builder.HasIndex(c => c.EndDate);
        builder.HasIndex(c => c.ProviderId);
    }
}

public class ContractCancellationConfiguration : IEntityTypeConfiguration<ContractCancellation>
{
    public void Configure(EntityTypeBuilder<ContractCancellation> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.SubscriptionKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.ProviderName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.PlanName).HasMaxLength(200);
        builder.Property(c => c.MonthlyCost).HasPrecision(10, 2);
        builder.Property(c => c.Reason).HasMaxLength(100);
        builder.HasIndex(c => new { c.HouseholdId, c.CancelledOn });
        builder.HasOne(c => c.Household).WithMany().HasForeignKey(c => c.HouseholdId).OnDelete(DeleteBehavior.Cascade);
    }
}
