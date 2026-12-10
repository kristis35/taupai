using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class DocumentExtractionConfiguration : IEntityTypeConfiguration<DocumentExtraction>
{
    public void Configure(EntityTypeBuilder<DocumentExtraction> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.TextSource).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.ResultJson).HasColumnType("jsonb");
        builder.Property(e => e.Error).HasMaxLength(1000);
        builder.Property(e => e.Model).HasMaxLength(100);
        builder.HasIndex(e => e.DocumentId).IsUnique();
        builder.HasIndex(e => e.Status);

        // Ištrynus dokumentą (ar namų ūkį) ištrinamas ir ištraukimas.
        builder.HasOne(e => e.Document)
            .WithOne(d => d.Extraction)
            .HasForeignKey<DocumentExtraction>(e => e.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
