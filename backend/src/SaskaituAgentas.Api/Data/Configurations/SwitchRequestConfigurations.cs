using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class SwitchRequestConfiguration : IEntityTypeConfiguration<SwitchRequest>
{
    public void Configure(EntityTypeBuilder<SwitchRequest> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.CurrentProviderName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.CurrentPlanName).HasMaxLength(200);
        builder.Property(r => r.NewProviderName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.NewPlanName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.CurrentCost).HasPrecision(12, 2);
        builder.Property(r => r.NewCost).HasPrecision(12, 2);
        builder.Property(r => r.Savings).HasPrecision(12, 2);
        builder.Property(r => r.OneTimeFees).HasPrecision(12, 2);
        builder.Property(r => r.SummaryJson).HasColumnType("jsonb");
        builder.Property(r => r.ContactPhone).HasMaxLength(32);
        builder.Property(r => r.CustomerNote).HasMaxLength(1000);
        builder.Property(r => r.ActualSavings).HasPrecision(12, 2);
        builder.Property(r => r.ActualSavingsNote).HasMaxLength(1000);
        builder.Property(r => r.ServiceFee).HasPrecision(12, 2);
        builder.Property(r => r.ServiceFeeNote).HasMaxLength(1000);

        builder.HasIndex(r => new { r.HouseholdId, r.CreatedAt });
        builder.HasIndex(r => new { r.Status, r.CreatedAt });
        // Sutarčiai vienu metu – tik viena atvira užklausa (apsauga nuo dvigubo paspaudimo ir lygiagrečių užklausų).
        builder.HasIndex(r => r.ContractId)
            .IsUnique()
            .HasFilter("status NOT IN ('Completed', 'Cancelled')")
            .HasDatabaseName("ix_switch_requests_contract_id_open");

        builder.HasOne(r => r.Household)
            .WithMany()
            .HasForeignKey(r => r.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
        // Ištrynus sutartį, palyginimą ar planą užklausos istorija lieka (suvestinė išsaugota JSON).
        builder.HasOne(r => r.Contract)
            .WithMany()
            .HasForeignKey(r => r.ContractId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(r => r.Recommendation)
            .WithMany()
            .HasForeignKey(r => r.RecommendationId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(r => r.ServicePlan)
            .WithMany()
            .HasForeignKey(r => r.ServicePlanId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class SwitchRequestStatusChangeConfiguration : IEntityTypeConfiguration<SwitchRequestStatusChange>
{
    public void Configure(EntityTypeBuilder<SwitchRequestStatusChange> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.FromStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.ToStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.Actor).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.Note).HasMaxLength(2000);
        builder.HasIndex(c => new { c.SwitchRequestId, c.CreatedAt });

        builder.HasOne(c => c.SwitchRequest)
            .WithMany(r => r.StatusChanges)
            .HasForeignKey(c => c.SwitchRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SwitchRequestNoteConfiguration : IEntityTypeConfiguration<SwitchRequestNote>
{
    public void Configure(EntityTypeBuilder<SwitchRequestNote> builder)
    {
        builder.HasKey(n => n.Id);
        builder.Property(n => n.AuthorName).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Text).HasMaxLength(2000).IsRequired();
        builder.HasIndex(n => new { n.SwitchRequestId, n.CreatedAt });

        builder.HasOne(n => n.SwitchRequest)
            .WithMany(r => r.Notes)
            .HasForeignKey(n => n.SwitchRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CustomerAuthorizationConfiguration : IEntityTypeConfiguration<CustomerAuthorization>
{
    public void Configure(EntityTypeBuilder<CustomerAuthorization> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.TextVersion).HasMaxLength(32).IsRequired();
        builder.Property(a => a.Text).HasMaxLength(4000).IsRequired();
        builder.Property(a => a.GrantedByName).HasMaxLength(200).IsRequired();
        builder.Property(a => a.GrantedByEmail).HasMaxLength(320).IsRequired();
        builder.Property(a => a.IpAddress).HasMaxLength(64);
        builder.Property(a => a.UserAgent).HasMaxLength(512);
        builder.Property(a => a.RevocationReason).HasMaxLength(1000);

        builder.HasIndex(a => new { a.HouseholdId, a.GrantedAt });
        builder.HasIndex(a => new { a.SwitchRequestId, a.Type }).IsUnique();

        builder.HasOne(a => a.Household)
            .WithMany()
            .HasForeignKey(a => a.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.SwitchRequest)
            .WithMany(r => r.Authorizations)
            .HasForeignKey(a => a.SwitchRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
