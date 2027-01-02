using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Lnd;

public sealed class LndHardshipCaseConfiguration : IEntityTypeConfiguration<LndHardshipCase>
{
    public void Configure(EntityTypeBuilder<LndHardshipCase> builder)
    {
        builder.ToTable("LND_HARDSHIP_CASES");
        builder.HasKey(x => x.HardshipCaseId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.HardshipCaseId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ReasonCode).HasMaxLength(30);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.RejectReason).HasMaxLength(500);
        builder.Property(x => x.EndedBy).HasMaxLength(100);
        builder.Property(x => x.EndReason).HasMaxLength(500);
        builder.Property(x => x.ChangeCode).HasMaxLength(20);
        builder.Property(x => x.ChangeReason).HasMaxLength(500);
        builder.Property(x => x.ChangeRequestedBy).HasMaxLength(100);

        builder.HasOne<LndLoan>().WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class LndLateFeeWaiverConfiguration : IEntityTypeConfiguration<LndLateFeeWaiver>
{
    public void Configure(EntityTypeBuilder<LndLateFeeWaiver> builder)
    {
        builder.ToTable("LND_LATE_FEE_WAIVERS");
        builder.HasKey(x => x.LateFeeWaiverId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.LateFeeWaiverId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ReasonCode).HasMaxLength(30);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.WaiverAmount).HasPrecision(18, 2);
        builder.Property(x => x.SuspenseAmount).HasPrecision(18, 2);
        builder.Property(x => x.LinesJson).HasMaxLength(4000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.RejectReason).HasMaxLength(500);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);
        builder.Property(x => x.ReversalRequestedBy).HasMaxLength(100);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);

        builder.HasOne<LndLoan>().WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
