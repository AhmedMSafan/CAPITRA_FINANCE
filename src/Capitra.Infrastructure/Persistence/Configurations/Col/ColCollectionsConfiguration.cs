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
        builder.ConfigureAudit();
    }
}

public sealed class ColPromiseToPayConfiguration : IEntityTypeConfiguration<ColPromiseToPay>
{
    public void Configure(EntityTypeBuilder<ColPromiseToPay> builder)
    {
        builder.ToTable("COL_PROMISES_TO_PAY");
        builder.HasKey(x => x.PromiseId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.PromiseId).UseIdentityByDefaultColumn();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusCode).HasMaxLength(10);
        builder.ConfigureAudit();
    }
}
