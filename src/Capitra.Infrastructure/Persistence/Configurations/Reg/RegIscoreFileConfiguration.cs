using Capitra.Domain.Modules.Reg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Reg;

public sealed class RegIscoreFileConfiguration : IEntityTypeConfiguration<RegIscoreFile>
{
    public void Configure(EntityTypeBuilder<RegIscoreFile> builder)
    {
        builder.ToTable("REG_ISCORE_FILES");
        builder.HasKey(x => x.IscoreFileId);
        builder.HasIndex(x => x.PeriodMonth);
        builder.Property(x => x.IscoreFileId).UseIdentityByDefaultColumn();
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.ConfigureAudit();
    }
}
