using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Lnd;

public sealed class LndCfCancellationConfiguration : IEntityTypeConfiguration<LndCfCancellation>
{
    public void Configure(EntityTypeBuilder<LndCfCancellation> builder)
    {
        builder.ToTable("LND_CF_CANCELLATIONS");
        builder.HasKey(x => x.CancellationId);
        builder.HasIndex(x => x.LoanId);
        builder.HasIndex(x => x.SupplierClientId);
        builder.Property(x => x.CancellationId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ReasonCode).HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.RequestedBy).HasMaxLength(100);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.DecisionNotes).HasMaxLength(1000);
        builder.Property(x => x.CommissionAmount).HasPrecision(18, 2);
        builder.Property(x => x.SupplierRefundAmount).HasPrecision(18, 2);
        builder.Property(x => x.SupplierRefundPaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetIds).HasMaxLength(500);
        builder.Property(x => x.RefundToBankName).HasMaxLength(150);
        builder.Property(x => x.RefundToAccountNo).HasMaxLength(60);
        builder.Property(x => x.RefundToText).HasMaxLength(300);
        builder.Property(x => x.RefundedAmount).HasPrecision(18, 2);
        builder.Property(x => x.RefundGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.BookingGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.CommissionGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.AccrualGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.ProvisionGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.InterestReversedAmount).HasPrecision(18, 2);
        builder.Property(x => x.LateFeeReversedAmount).HasPrecision(18, 2);
        builder.Property(x => x.ProvisionReleasedAmount).HasPrecision(18, 2);
        builder.Property(x => x.InsuranceBackAmount).HasPrecision(18, 2);
        builder.Property(x => x.DownPaymentBackAmount).HasPrecision(18, 2);
        builder.Property(x => x.FeesKeptAmount).HasPrecision(18, 2);
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.MimeType).HasMaxLength(100);
        builder.Property(x => x.Sha256Hash).HasMaxLength(64);
        builder.ConfigureAudit();
    }
}

public sealed class LndCfCancellationPaymentConfiguration : IEntityTypeConfiguration<LndCfCancellationPayment>
{
    public void Configure(EntityTypeBuilder<LndCfCancellationPayment> builder)
    {
        builder.ToTable("LND_CF_CANCELLATION_PAYMENTS");
        builder.HasKey(x => x.CancellationPaymentId);
        builder.HasIndex(x => x.CancellationId);
        builder.Property(x => x.CancellationPaymentId).UseIdentityByDefaultColumn();
        builder.Property(x => x.PaymentAmount).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.ConfigureAudit();
    }
}
