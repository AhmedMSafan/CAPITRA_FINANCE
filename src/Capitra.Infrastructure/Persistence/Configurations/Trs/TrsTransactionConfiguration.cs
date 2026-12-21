using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Trs;

public sealed class TrsTransactionConfiguration : IEntityTypeConfiguration<TrsTransaction>
{
    public void Configure(EntityTypeBuilder<TrsTransaction> builder)
    {
        builder.ToTable("TRS_TRANSACTIONS");
        builder.HasKey(x => x.TransactionId);
        builder.HasIndex(x => x.TransactionNo).IsUnique();
        builder.HasIndex(x => x.AccountId);

        builder.Property(x => x.TransactionId).UseIdentityByDefaultColumn();
        builder.Property(x => x.TransactionNo).HasMaxLength(30);
        builder.Property(x => x.TypeCode).HasMaxLength(30);
        builder.Property(x => x.CurrencyCode).HasMaxLength(3);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Reference).HasMaxLength(100);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.StatusCode).HasMaxLength(30);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.RejectReason).HasMaxLength(500);
        builder.Property(x => x.GlTranSetId).HasMaxLength(40);
        builder.Property(x => x.LawyerCode).HasMaxLength(30);
        builder.Property(x => x.ReversalStatusCode).HasMaxLength(20);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);
        builder.Property(x => x.ReversalRequestedBy).HasMaxLength(100);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);

        builder.HasOne<TrsBankAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
