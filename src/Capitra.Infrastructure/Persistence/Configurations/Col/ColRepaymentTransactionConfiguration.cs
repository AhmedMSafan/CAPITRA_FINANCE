using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Col;

public sealed class ColRepaymentTransactionConfiguration : IEntityTypeConfiguration<ColRepaymentTransaction>
{
    public void Configure(EntityTypeBuilder<ColRepaymentTransaction> builder)
    {
        builder.ToTable("COL_REPAYMENT_TRANSACTIONS");
        builder.HasKey(x => x.RepaymentTxnId);
        builder.HasIndex(x => x.RepaymentNumber).IsUnique();
        builder.HasIndex(x => x.BusinessLineCode);
        builder.HasIndex(x => new { x.ClientId, x.LegalEntityId, x.ValueDate, x.StatusCode });

        builder.Property(x => x.RepaymentTxnId).UseIdentityByDefaultColumn();
        builder.Property(x => x.RepaymentNumber).HasMaxLength(40);
        builder.Property(x => x.BusinessLineCode).HasMaxLength(30);
        builder.Property(x => x.RepaymentMethod).HasMaxLength(30);
        builder.Property(x => x.CurrencyCode).HasMaxLength(3);
        builder.Property(x => x.ReceiptAmount).HasPrecision(18, 2);
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        builder.Property(x => x.BankStatementReference).HasMaxLength(100);
        builder.Property(x => x.ExternalReference).HasMaxLength(100);
        builder.Property(x => x.StatusCode).HasMaxLength(30);
        builder.Property(x => x.GlJournalRef).HasMaxLength(100);
        builder.Property(x => x.ReversalReason).HasMaxLength(1000);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.GlTranSetId).HasMaxLength(40);
        builder.Property(x => x.ApprovedBy).HasMaxLength(100);

        builder.HasOne<TrsBankAccount>().WithMany().HasForeignKey(x => x.DepositAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class ColRepaymentDocumentConfiguration : IEntityTypeConfiguration<ColRepaymentDocument>
{
    public void Configure(EntityTypeBuilder<ColRepaymentDocument> builder)
    {
        builder.ToTable("COL_REPAYMENT_DOCUMENTS");
        builder.HasKey(x => x.DocumentId);
        builder.HasIndex(x => x.RepaymentTxnId).IsUnique();

        builder.Property(x => x.DocumentId).UseIdentityByDefaultColumn();
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.MimeType).HasMaxLength(100);

        builder.HasOne<ColRepaymentTransaction>().WithMany().HasForeignKey(x => x.RepaymentTxnId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
