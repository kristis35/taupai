using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.FileName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.StorageKey).HasMaxLength(500).IsRequired();
        builder.HasIndex(d => d.StorageKey).IsUnique();
        builder.HasIndex(d => d.HouseholdId);
        builder.HasIndex(d => d.ContractId);

        builder.HasOne(d => d.Household)
            .WithMany(h => h.Documents)
            .HasForeignKey(d => d.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        // Ištrynus sutartį dokumentas lieka namų ūkyje (pvz. sena sąskaita vis dar naudinga palyginimui).
        builder.HasOne(d => d.Contract)
            .WithMany(c => c.Documents)
            .HasForeignKey(d => d.ContractId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(d => d.UploadedByUser)
            .WithMany()
            .HasForeignKey(d => d.UploadedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
