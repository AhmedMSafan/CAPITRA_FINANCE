using Capitra.Domain.Modules.Col;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Col;

/// <summary>Collections Phase 1 (16 Dec 2026): cases, contacts and promises to pay.</summary>
public sealed class ColCollectionCaseConfiguration : IEntityTypeConfiguration<ColCollectionCase>
{
    public void Configure(EntityTypeBuilder<ColCollectionCase> builder)
    {
        builder.ToTable("COL_COLLECTION_CASES");
        builder.HasKey(x => x.CaseId);
        builder.HasIndex(x => x.LoanId).IsUnique();
        builder.HasIndex(x => x.CollectorUserName);

        builder.Property(x => x.CaseId).UseIdentityByDefaultColumn();
        builder.Property(x => x.CollectorUserName).HasMaxLength(100);
        builder.Property(x => x.AssignedBy).HasMaxLength(100);
        builder.Property(x => x.NextActionCode).HasMaxLength(20);
        builder.ConfigureAudit();
    }
}

public sealed class ColCollectionContactConfiguration : IEntityTypeConfiguration<ColCollectionContact>
{
    public void Configure(EntityTypeBuilder<ColCollectionContact> builder)
    {
        builder.ToTable("COL_COLLECTION_CONTACTS");
        builder.HasKey(x => x.ContactId);
        builder.HasIndex(x => x.LoanId);
        builder.HasIndex(x => x.ClientId);

        builder.Property(x => x.ContactId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ChannelCode).HasMaxLength(20);
        builder.Property(x => x.OutcomeCode).HasMaxLength(30);
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.NextActionCode).HasMaxLength(20);
        builder.Property(x => x.ReminderCode).HasMaxLength(10);
        builder.ConfigureAudit();
    }
}

public sealed class ColPromiseToPayConfiguration : IEntityTypeConfiguration<ColPromiseToPay>
{
    public void Configure(EntityTypeBuilder<ColPromiseToPay> builder)
    {
        builder.ToTable("COL_PAY_PROMISES");
        builder.HasKey(x => x.PromiseId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.PromiseId).UseIdentityByDefaultColumn();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusCode).HasMaxLength(10);
        builder.ConfigureAudit();
    }
}

/// <summary>Collections Phase 2 (17 Dec 2026): settlements, legal cases, their hearings and fees.</summary>
public sealed class ColSettlementConfiguration : IEntityTypeConfiguration<ColSettlement>
{
    public void Configure(EntityTypeBuilder<ColSettlement> builder)
    {
        builder.ToTable("COL_SETTLEMENTS");
        builder.HasKey(x => x.SettlementId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.SettlementId).UseIdentityByDefaultColumn();
        builder.Property(x => x.PaidInCode).HasMaxLength(10);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.PrincipalDueAmount).HasPrecision(18, 2);
        builder.Property(x => x.PrincipalWaiveAmount).HasPrecision(18, 2);
        builder.Property(x => x.InterestDueAmount).HasPrecision(18, 2);
        builder.Property(x => x.InterestWaiveAmount).HasPrecision(18, 2);
        builder.Property(x => x.LateFeeDueAmount).HasPrecision(18, 2);
        builder.Property(x => x.LateFeeWaiveAmount).HasPrecision(18, 2);
        builder.Property(x => x.ChargesDueAmount).HasPrecision(18, 2);
        builder.Property(x => x.ChargesWaiveAmount).HasPrecision(18, 2);
        builder.Property(x => x.SettlementAmount).HasPrecision(18, 2);
        builder.Property(x => x.WaiveAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusCode).HasMaxLength(10);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.DecisionComment).HasMaxLength(1000);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.WaivedAmount).HasPrecision(18, 2);
        builder.Property(x => x.PaymentGlTranSetId).HasMaxLength(50);
        builder.Property(x => x.WaiverGlTranSetId).HasMaxLength(50);
        builder.ConfigureAudit();
    }
}

public sealed class ColLegalCaseConfiguration : IEntityTypeConfiguration<ColLegalCase>
{
    public void Configure(EntityTypeBuilder<ColLegalCase> builder)
    {
        builder.ToTable("COL_LEGAL_CASES");
        builder.HasKey(x => x.LegalCaseId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.LegalCaseId).UseIdentityByDefaultColumn();
        builder.Property(x => x.CaseTypeCode).HasMaxLength(30);
        builder.Property(x => x.LawyerCode).HasMaxLength(30);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.SentBy).HasMaxLength(100);
        builder.Property(x => x.StageCode).HasMaxLength(15);
        builder.Property(x => x.CaseNumber).HasMaxLength(100);
        builder.Property(x => x.CourtName).HasMaxLength(200);
        builder.Property(x => x.AmountClaimed).HasPrecision(18, 2);
        builder.Property(x => x.JudgmentResultCode).HasMaxLength(15);
        builder.Property(x => x.AmountAwarded).HasPrecision(18, 2);
        builder.Property(x => x.AmountRecovered).HasPrecision(18, 2);
        builder.Property(x => x.ClosingReasonCode).HasMaxLength(15);
        builder.ConfigureAudit();
    }
}

public sealed class ColLegalHearingConfiguration : IEntityTypeConfiguration<ColLegalHearing>
{
    public void Configure(EntityTypeBuilder<ColLegalHearing> builder)
    {
        builder.ToTable("COL_LEGAL_HEARINGS");
        builder.HasKey(x => x.HearingId);
        builder.HasIndex(x => x.LegalCaseId);

        builder.Property(x => x.HearingId).UseIdentityByDefaultColumn();
        builder.Property(x => x.Outcome).HasMaxLength(500);
        builder.ConfigureAudit();
    }
}

public sealed class ColLegalFeeConfiguration : IEntityTypeConfiguration<ColLegalFee>
{
    public void Configure(EntityTypeBuilder<ColLegalFee> builder)
    {
        builder.ToTable("COL_LEGAL_FEES");
        builder.HasKey(x => x.FeeId);
        builder.HasIndex(x => x.LegalCaseId);
        builder.HasIndex(x => x.ClientId);

        builder.Property(x => x.FeeId).UseIdentityByDefaultColumn();
        builder.Property(x => x.FeeName).HasMaxLength(200);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.ChargedToCode).HasMaxLength(10);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.Property(x => x.LawyerPaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.ReversalStatusCode).HasMaxLength(20);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);
        builder.Property(x => x.ReversalRequestedBy).HasMaxLength(100);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);
        builder.ConfigureAudit();
    }
}

public sealed class ColLegalFeePaymentConfiguration : IEntityTypeConfiguration<ColLegalFeePayment>
{
    public void Configure(EntityTypeBuilder<ColLegalFeePayment> builder)
    {
        builder.ToTable("COL_LEGAL_FEE_PAYMENTS");
        builder.HasKey(x => x.FeePaymentId);
        builder.HasIndex(x => x.FeeId);

        builder.Property(x => x.FeePaymentId).UseIdentityByDefaultColumn();
        builder.Property(x => x.PaymentAmount).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.ConfigureAudit();
    }
}

public sealed class ColLkpLawyerConfiguration : LookupConfiguration<ColLkpLawyer>
{
    protected override string TableName => "COL_LKP_LAWYERS";

    protected override int NameMaxLength => 200;
}

public sealed class ColLkpLegalCaseTypeConfiguration : LookupConfiguration<ColLkpLegalCaseType>
{
    protected override string TableName => "COL_LKP_LEGAL_CASE_TYPES";

    protected override int NameMaxLength => 100;
}

/// <summary>Collections Phase 3 (18 Dec 2026): assignment rules, field visits and repossessions.</summary>
public sealed class ColAssignRuleConfiguration : IEntityTypeConfiguration<ColAssignRule>
{
    public void Configure(EntityTypeBuilder<ColAssignRule> builder)
    {
        builder.ToTable("COL_ASSIGN_RULES");
        builder.HasKey(x => x.RuleId);
        builder.Property(x => x.RuleId).UseIdentityByDefaultColumn();
        builder.Property(x => x.RuleName).HasMaxLength(100);
        builder.Property(x => x.AmountFrom).HasPrecision(18, 2);
        builder.Property(x => x.AmountTo).HasPrecision(18, 2);
        builder.Property(x => x.ProductCode).HasMaxLength(50);
        builder.Property(x => x.Governorates).HasMaxLength(300);
        builder.Property(x => x.Collectors).HasMaxLength(1000);
        builder.Property(x => x.PickCode).HasMaxLength(10);
        builder.Property(x => x.LastPicked).HasMaxLength(100);
        builder.Property(x => x.PendingJson).HasMaxLength(4000);
        builder.Property(x => x.PendingBy).HasMaxLength(100);
        builder.Property(x => x.ApprovedBy).HasMaxLength(100);
        builder.ConfigureAudit();
    }
}

public sealed class ColVisitConfiguration : IEntityTypeConfiguration<ColVisit>
{
    public void Configure(EntityTypeBuilder<ColVisit> builder)
    {
        builder.ToTable("COL_VISITS");
        builder.HasKey(x => x.VisitId);
        builder.HasIndex(x => x.LoanId);
        builder.HasIndex(x => x.CollectorUserName);
        builder.Property(x => x.VisitId).UseIdentityByDefaultColumn();
        builder.Property(x => x.CollectorUserName).HasMaxLength(100);
        builder.Property(x => x.Address).HasMaxLength(300);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.OutcomeCode).HasMaxLength(30);
        builder.Property(x => x.ResultNote).HasMaxLength(1000);
        builder.Property(x => x.DoneBy).HasMaxLength(100);
        builder.ConfigureAudit();
    }
}

public sealed class ColRepossessionConfiguration : IEntityTypeConfiguration<ColRepossession>
{
    public void Configure(EntityTypeBuilder<ColRepossession> builder)
    {
        builder.ToTable("COL_REPOSSESSIONS");
        builder.HasKey(x => x.RepossessionId);
        builder.HasIndex(x => x.LoanId);
        builder.Property(x => x.RepossessionId).UseIdentityByDefaultColumn();
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.DecisionComment).HasMaxLength(500);
        builder.Property(x => x.OwedAtRepossession).HasPrecision(18, 2);
        builder.Property(x => x.Storage).HasMaxLength(200);
        builder.Property(x => x.ConditionCode).HasMaxLength(20);
        builder.Property(x => x.EstimatedValue).HasPrecision(18, 2);
        builder.Property(x => x.Buyer).HasMaxLength(200);
        builder.Property(x => x.SalePrice).HasPrecision(18, 2);
        builder.Property(x => x.SurplusRule).HasMaxLength(10);
        builder.Property(x => x.SaleStatusCode).HasMaxLength(20);
        builder.Property(x => x.SaleBy).HasMaxLength(100);
        builder.Property(x => x.SaleApprovedBy).HasMaxLength(100);
        builder.Property(x => x.ResaleLoss).HasPrecision(18, 2);
        builder.Property(x => x.Surplus).HasPrecision(18, 2);
        builder.Property(x => x.GlTranSetId).HasMaxLength(50);
        builder.Property(x => x.ReversalStatusCode).HasMaxLength(20);
        builder.Property(x => x.ReversalKindCode).HasMaxLength(20);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);
        builder.Property(x => x.ReversalRequestedBy).HasMaxLength(100);
        builder.Property(x => x.ReversedBy).HasMaxLength(100);
        builder.ConfigureAudit();
    }
}
