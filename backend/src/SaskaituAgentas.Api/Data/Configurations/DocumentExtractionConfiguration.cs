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
        builder.Property(e => e.ErrorCode).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.Confidence).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.VerificationStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.VerifiedResultJson).HasColumnType("jsonb");
        builder.HasIndex(e => e.DocumentId).IsUnique();
        // Užduočių eilė: laukiančios pagal kitą bandymą (žr. ExtractionJobs.ClaimNextAsync).
        builder.HasIndex(e => new { e.Status, e.NextAttemptAt });
        builder.HasIndex(e => e.VerificationStatus);

        builder.HasOne(e => e.VerifiedByUser)
            .WithMany()
            .HasForeignKey(e => e.VerifiedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Ištrynus dokumentą (ar namų ūkį) ištrinamas ir ištraukimas.
        builder.HasOne(e => e.Document)
            .WithOne(d => d.Extraction)
            .HasForeignKey<DocumentExtraction>(e => e.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
