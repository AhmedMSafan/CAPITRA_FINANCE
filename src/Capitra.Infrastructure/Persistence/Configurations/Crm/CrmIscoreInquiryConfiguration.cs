using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Crm;

public sealed class CrmIscoreInquiryConfiguration : IEntityTypeConfiguration<CrmIscoreInquiry>
{
    public void Configure(EntityTypeBuilder<CrmIscoreInquiry> builder)
    {
        builder.ToTable("CRM_ISCORE_INQUIRIES");
        builder.HasKey(x => x.InquiryId);
        builder.HasIndex(x => x.ClientId);
        builder.HasIndex(x => new { x.ModuleCode, x.ReferenceId });
        builder.Property(x => x.InquiryId).UseIdentityByDefaultColumn();
        builder.Property(x => x.NationalId).HasMaxLength(30);
        builder.Property(x => x.SourceCode).HasMaxLength(10);
        builder.Property(x => x.ModuleCode).HasMaxLength(10);
        builder.Property(x => x.ReferenceText).HasMaxLength(60);
        builder.Property(x => x.InquiryRef).HasMaxLength(60);
        builder.Property(x => x.RiskGrade).HasMaxLength(20);
        builder.Property(x => x.OtherLendersInstalmentsAmount).HasPrecision(18, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.MimeType).HasMaxLength(100);
        builder.Property(x => x.Sha256Hash).HasMaxLength(64);
        builder.ConfigureAudit();
    }
}
