using Capitra.Domain.Modules.Reg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Reg;

public sealed class RegReportFileConfiguration : IEntityTypeConfiguration<RegReportFile>
{
    public void Configure(EntityTypeBuilder<RegReportFile> builder)
    {
        builder.ToTable("REG_REPORT_FILES");
        builder.HasKey(x => x.ReportFileId);
        builder.HasIndex(x => new { x.ReportCode, x.PeriodStartDate });
        builder.Property(x => x.ReportFileId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ReportCode).HasMaxLength(40);
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.ConfigureAudit();
    }
}
