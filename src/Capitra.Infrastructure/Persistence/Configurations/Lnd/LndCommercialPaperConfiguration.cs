using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Lnd;

public sealed class LndCommercialPaperConfiguration : IEntityTypeConfiguration<LndCommercialPaper>
{
    public void Configure(EntityTypeBuilder<LndCommercialPaper> builder)
    {
        builder.ToTable("LND_COMMERCIAL_PAPERS");
        builder.HasKey(x => x.PaperId);
        builder.HasIndex(x => x.LoanId);

        builder.Property(x => x.PaperId).UseIdentityByDefaultColumn();
        builder.Property(x => x.PaperTypeCode).HasMaxLength(20);
        builder.Property(x => x.PaperNo).HasMaxLength(50);
        builder.Property(x => x.BankName).HasMaxLength(100);
        builder.Property(x => x.PaperAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.ReturnedBy).HasMaxLength(100);

        builder.HasOne<LndLoan>().WithMany().HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
