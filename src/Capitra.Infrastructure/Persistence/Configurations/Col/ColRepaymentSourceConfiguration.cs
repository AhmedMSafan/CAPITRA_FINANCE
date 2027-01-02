using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Col;

public sealed class ColRepaymentSourceConfiguration : IEntityTypeConfiguration<ColRepaymentSource>
{
    public void Configure(EntityTypeBuilder<ColRepaymentSource> builder)
    {
        builder.ToTable("COL_REPAYMENT_SOURCES");
        builder.HasKey(x => x.RepaymentSourceId);
        builder.HasIndex(x => new { x.RepaymentTxnId, x.StatusCode });
        builder.HasIndex(x => new { x.ChequeId, x.StatusCode });
        builder.HasIndex(x => new { x.SourceRepaymentTxnId, x.StatusCode });

        builder.Property(x => x.RepaymentSourceId).UseIdentityByDefaultColumn();
        builder.Property(x => x.SourceType).HasMaxLength(30);
        builder.Property(x => x.SourceReference).HasMaxLength(100);
        builder.Property(x => x.SourceAmount).HasPrecision(18, 2);
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        builder.Property(x => x.RefundedAmount).HasPrecision(18, 2);
        builder.Property(x => x.HeldAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusCode).HasMaxLength(20);

        builder.HasOne<ColRepaymentTransaction>().WithMany().HasForeignKey(x => x.RepaymentTxnId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ChqCheque>().WithMany().HasForeignKey(x => x.ChequeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ColRepaymentTransaction>().WithMany().HasForeignKey(x => x.SourceRepaymentTxnId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

/// <summary>COL_PENDING_ACTIONS: Collection actions waiting for approval in the Inbox (20 Dec 2026).</summary>
public sealed class ColPendingActionConfiguration : IEntityTypeConfiguration<ColPendingAction>
{
    public void Configure(EntityTypeBuilder<ColPendingAction> builder)
    {
        builder.ToTable("COL_PENDING_ACTIONS");
        builder.HasKey(x => x.ActionId);
        builder.HasIndex(x => new { x.TypeCode, x.StatusCode });

        builder.Property(x => x.ActionId).UseIdentityByDefaultColumn();
        builder.Property(x => x.TypeCode).HasMaxLength(50);
        builder.Property(x => x.KindCode).HasMaxLength(20);
        builder.Property(x => x.Reference).HasMaxLength(100);
        builder.Property(x => x.Title).HasMaxLength(300);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.HoldsJson).HasMaxLength(4000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.ResultText).HasMaxLength(2000);
        builder.ConfigureAudit();
    }
}
