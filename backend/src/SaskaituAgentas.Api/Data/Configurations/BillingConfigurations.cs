using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

public class HouseholdInvitationConfiguration : IEntityTypeConfiguration<HouseholdInvitation>
{
    public void Configure(EntityTypeBuilder<HouseholdInvitation> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Email).HasMaxLength(320).IsRequired();
        builder.Property(i => i.Role).HasConversion<string>().HasMaxLength(32);
        builder.Property(i => i.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.Property(i => i.InvitedByName).HasMaxLength(200).IsRequired();
        builder.HasIndex(i => i.HouseholdId);
        builder.HasOne(i => i.Household).WithMany().HasForeignKey(i => i.HouseholdId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class BillingSettingsConfiguration : IEntityTypeConfiguration<BillingSettings>
{
    public void Configure(EntityTypeBuilder<BillingSettings> builder)
    {
        builder.ToTable("billing_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.SavingsSharePercent).HasPrecision(5, 2);
        builder.Property(s => s.MinimumFee).HasPrecision(10, 2);
        builder.Property(s => s.SubscriptionMonthlyPrice).HasPrecision(10, 2);
        builder.Property(s => s.VatRatePercent).HasPrecision(5, 2);
        builder.Property(s => s.InvoiceSeries).HasMaxLength(10).IsRequired();
        builder.Property(s => s.SellerName).HasMaxLength(200).IsRequired();
        builder.Property(s => s.SellerCompanyCode).HasMaxLength(50).IsRequired();
        builder.Property(s => s.SellerVatCode).HasMaxLength(50);
        builder.Property(s => s.SellerAddress).HasMaxLength(300).IsRequired();
        builder.Property(s => s.SellerBankAccount).HasMaxLength(50);
        builder.Property(s => s.SellerEmail).HasMaxLength(320);
        builder.Ignore(s => s.IsVatPayer);
        builder.Ignore(s => s.SellerDetailsComplete);
        builder.HasData(new BillingSettings
        {
            Id = BillingSettings.SingletonId,
            CreatedAt = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero),
        });
    }
}

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Series).HasMaxLength(10).IsRequired();
        builder.Property(i => i.Number).HasMaxLength(32).IsRequired();
        builder.HasIndex(i => i.Number).IsUnique();
        builder.HasIndex(i => new { i.Series, i.SequenceNumber }).IsUnique();
        builder.Property(i => i.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(i => i.BuyerName).HasMaxLength(200).IsRequired();
        builder.Property(i => i.BuyerEmail).HasMaxLength(320).IsRequired();
        builder.Property(i => i.SellerJson).HasColumnType("jsonb").IsRequired();
        builder.Property(i => i.Currency).HasMaxLength(3).IsRequired();
        builder.Property(i => i.Subtotal).HasPrecision(12, 2);
        builder.Property(i => i.VatRatePercent).HasPrecision(5, 2);
        builder.Property(i => i.VatAmount).HasPrecision(12, 2);
        builder.Property(i => i.Total).HasPrecision(12, 2);
        builder.Property(i => i.PaidVia).HasMaxLength(100);
        builder.Property(i => i.CancellationReason).HasMaxLength(500);
        builder.HasIndex(i => new { i.HouseholdId, i.IssueDate });
        builder.HasIndex(i => i.Status);
        // Viena galiojanti (neanuliuota) sąskaita už vieno keitimo sutaupymą.
        builder.HasIndex(i => i.SwitchRequestId).IsUnique().HasFilter("switch_request_id IS NOT NULL AND status <> 'Cancelled'");

        // Buhalterinis dokumentas – ištrynus namų ūkį ar užklausą sąskaita lieka.
        builder.HasOne(i => i.Household).WithMany().HasForeignKey(i => i.HouseholdId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(i => i.SwitchRequest).WithMany().HasForeignKey(i => i.SwitchRequestId).OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(i => i.Lines).WithOne(l => l.Invoice).HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(i => i.Payments).WithOne(p => p.Invoice).HasForeignKey(p => p.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Description).HasMaxLength(500).IsRequired();
        builder.Property(l => l.Unit).HasMaxLength(20).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(10, 3);
        builder.Property(l => l.UnitPrice).HasPrecision(12, 2);
        builder.Property(l => l.Amount).HasPrecision(12, 2);
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Provider).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.Amount).HasPrecision(12, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        builder.Property(p => p.ProviderReference).HasMaxLength(100);
        builder.Property(p => p.Method).HasMaxLength(100);
        builder.Property(p => p.FailureReason).HasMaxLength(500);
        builder.HasIndex(p => p.InvoiceId);
    }
}

public class HouseholdSubscriptionConfiguration : IEntityTypeConfiguration<HouseholdSubscription>
{
    public void Configure(EntityTypeBuilder<HouseholdSubscription> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.MonthlyPrice).HasPrecision(10, 2);
        // Viena aktyvi (ar vėluojanti) prenumerata namų ūkiui.
        builder.HasIndex(s => s.HouseholdId).IsUnique().HasFilter("status <> 'Cancelled'");
        builder.HasOne(s => s.Household).WithMany().HasForeignKey(s => s.HouseholdId).OnDelete(DeleteBehavior.Cascade);
    }
}
