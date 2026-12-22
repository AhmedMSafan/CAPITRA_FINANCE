using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Lnd;

public sealed class LndProvisionRunConfiguration : IEntityTypeConfiguration<LndProvisionRun>
{
    public void Configure(EntityTypeBuilder<LndProvisionRun> builder)
    {
        builder.ToTable("LND_PROVISION_RUNS");
        builder.HasKey(x => x.ProvisionRunId);
        builder.HasIndex(x => x.RunDate).IsUnique();

        builder.Property(x => x.ProvisionRunId).UseIdentityByDefaultColumn();
        builder.Property(x => x.GlTranSetIds).HasMaxLength(500);
        builder.ConfigureAudit();
    }
}

public sealed class LndProvisionConfiguration : IEntityTypeConfiguration<LndProvision>
{
    public void Configure(EntityTypeBuilder<LndProvision> builder)
    {
        builder.ToTable("LND_PROVISIONS");
        builder.HasKey(x => x.ProvisionId);
        builder.HasIndex(x => x.ProvisionRunId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.ProvisionId).UseIdentityByDefaultColumn();
        builder.HasOne<LndProvisionRun>().WithMany().HasForeignKey(x => x.ProvisionRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LndLoan>().WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
