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
        builder.Property(x => x.RefundedAmount).HasPrecision(18, 2);
        builder.Property(x => x.BankStatementReference).HasMaxLength(100);
        builder.Property(x => x.ExternalReference).HasMaxLength(100);
        builder.Property(x => x.StatusCode).HasMaxLength(30);
        builder.Property(x => x.GlJournalRef).HasMaxLength(100);
        builder.Property(x => x.ReversalReason).HasMaxLength(1000);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.GlTranSetId).HasMaxLength(40);
        builder.Property(x => x.ApprovedBy).HasMaxLength(100);
        builder.Property(x => x.ReversalRequestedBy).HasMaxLength(100);
        builder.Property(x => x.ReversalGlTranSetId).HasMaxLength(40);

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

public sealed class ColCustomerAccountConfiguration : IEntityTypeConfiguration<ColCustomerAccount>
{
    public void Configure(EntityTypeBuilder<ColCustomerAccount> builder)
    {
        builder.ToTable("COL_CUSTOMER_ACCOUNTS");
        builder.HasKey(x => x.CustomerAccountId);
        builder.HasIndex(x => x.ClientId).IsUnique();

        builder.Property(x => x.CustomerAccountId).UseIdentityByDefaultColumn();
        builder.Property(x => x.CurrencyCode).HasMaxLength(3);
        builder.Property(x => x.BalanceAmount).HasPrecision(18, 2);

        builder.HasOne<Capitra.Domain.Modules.Crm.CrmClient>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class ColPaymentReversalConfiguration : IEntityTypeConfiguration<ColPaymentReversal>
{
    public void Configure(EntityTypeBuilder<ColPaymentReversal> builder)
    {
        builder.ToTable("COL_PAYMENT_REVERSALS");
        builder.HasKey(x => x.ReversalId);
        builder.HasIndex(x => x.PaymentGlTranSetId);

        builder.Property(x => x.ReversalId).UseIdentityByDefaultColumn();
        builder.Property(x => x.KindCode).HasMaxLength(10);
        builder.Property(x => x.PaymentGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.DecisionNotes).HasMaxLength(1000);
        builder.Property(x => x.ResultNote).HasMaxLength(2000);
        builder.ConfigureAudit();
    }
}

public sealed class ColChqChargePaymentConfiguration : IEntityTypeConfiguration<ColChqChargePayment>
{
    public void Configure(EntityTypeBuilder<ColChqChargePayment> builder)
    {
        builder.ToTable("COL_CHQ_CHARGE_PAYMENTS");
        builder.HasKey(x => x.ChargePaymentId);
        builder.HasIndex(x => x.ChargeId);
        builder.HasIndex(x => x.GlTranSetId);

        builder.Property(x => x.ChargePaymentId).UseIdentityByDefaultColumn();
        builder.Property(x => x.PaymentAmount).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.ConfigureAudit();
    }
}

public sealed class ColCustomerAccountMovementConfiguration : IEntityTypeConfiguration<ColCustomerAccountMovement>
{
    public void Configure(EntityTypeBuilder<ColCustomerAccountMovement> builder)
    {
        builder.ToTable("COL_CUSTOMER_ACCOUNT_MOVEMENTS");
        builder.HasKey(x => x.MovementId);
        builder.HasIndex(x => new { x.CustomerAccountId, x.MovementDate });

        builder.Property(x => x.MovementId).UseIdentityByDefaultColumn();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.BalanceAfterAmount).HasPrecision(18, 2);
        builder.Property(x => x.SourceCode).HasMaxLength(30);
        builder.Property(x => x.SourceRef).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(240);
        builder.Property(x => x.GlTranSetId).HasMaxLength(40);

        builder.HasOne<ColCustomerAccount>().WithMany().HasForeignKey(x => x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ColRepaymentTransaction>().WithMany().HasForeignKey(x => x.RepaymentTxnId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
