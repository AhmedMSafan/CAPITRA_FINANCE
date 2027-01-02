using Capitra.Domain.Modules.Fin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Fin;

public sealed class FinCompanyLogoConfiguration : IEntityTypeConfiguration<FinCompanyLogo>
{
    public void Configure(EntityTypeBuilder<FinCompanyLogo> builder)
    {
        builder.ToTable("FIN_COMPANY_LOGOS");
        builder.HasKey(x => x.LogoId);
        builder.HasIndex(x => x.LegalEntityId).IsUnique();

        builder.Property(x => x.LogoId).UseIdentityByDefaultColumn();
        builder.Property(x => x.FileName).HasMaxLength(200);
        builder.Property(x => x.MimeType).HasMaxLength(50);

        builder.HasOne<FinLegalEntity>().WithMany().HasForeignKey(x => x.LegalEntityId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class FinShareholderConfiguration : IEntityTypeConfiguration<FinShareholder>
{
    public void Configure(EntityTypeBuilder<FinShareholder> builder)
    {
        builder.ToTable("FIN_SHAREHOLDERS");
        builder.HasKey(x => x.ShareholderId);
        builder.HasIndex(x => x.LegalEntityId);

        builder.Property(x => x.ShareholderId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ShareholderName).HasMaxLength(200);
        builder.Property(x => x.HolderTypeCode).HasMaxLength(20);
        builder.Property(x => x.SharePct).HasPrecision(9, 6);
        builder.Property(x => x.BeneficialOwner).HasMaxLength(300);
        builder.Property(x => x.FraStatusCode).HasMaxLength(20);
        builder.Property(x => x.FraReference).HasMaxLength(100);
        builder.Property(x => x.ScreeningResultCode).HasMaxLength(20);
        builder.Property(x => x.ScreenedBy).HasMaxLength(100);

        builder.HasOne<FinLegalEntity>().WithMany().HasForeignKey(x => x.LegalEntityId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class FinBoardMemberConfiguration : IEntityTypeConfiguration<FinBoardMember>
{
    public void Configure(EntityTypeBuilder<FinBoardMember> builder)
    {
        builder.ToTable("FIN_BOARD_MEMBERS");
        builder.HasKey(x => x.BoardMemberId);
        builder.HasIndex(x => x.LegalEntityId);

        builder.Property(x => x.BoardMemberId).UseIdentityByDefaultColumn();
        builder.Property(x => x.MemberName).HasMaxLength(200);
        builder.Property(x => x.BoardRoleCode).HasMaxLength(30);
        builder.Property(x => x.GenderCode).HasMaxLength(1);
        builder.Property(x => x.Represents).HasMaxLength(200);
        builder.Property(x => x.ScreeningResultCode).HasMaxLength(20);
        builder.Property(x => x.ScreenedBy).HasMaxLength(100);

        builder.HasOne<FinLegalEntity>().WithMany().HasForeignKey(x => x.LegalEntityId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}

public sealed class FinCompanyHistoryConfiguration : IEntityTypeConfiguration<FinCompanyHistory>
{
    public void Configure(EntityTypeBuilder<FinCompanyHistory> builder)
    {
        builder.ToTable("FIN_COMPANY_HISTORY");
        builder.HasKey(x => x.HistoryId);
        builder.HasIndex(x => x.LegalEntityId);

        builder.Property(x => x.HistoryId).UseIdentityByDefaultColumn();
        builder.Property(x => x.AreaCode).HasMaxLength(20);
        builder.Property(x => x.ActionCode).HasMaxLength(20);
        builder.Property(x => x.Details).HasMaxLength(2000);

        builder.HasOne<FinLegalEntity>().WithMany().HasForeignKey(x => x.LegalEntityId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAudit();
    }
}
