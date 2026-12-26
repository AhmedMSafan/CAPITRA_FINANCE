using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Crm;

public sealed class CrmConsentTypeConfiguration : IEntityTypeConfiguration<CrmConsentType>
{
    public void Configure(EntityTypeBuilder<CrmConsentType> builder)
    {
        builder.ToTable("CRM_CONSENT_TYPES");
        builder.HasKey(x => x.ConsentTypeId);
        builder.HasIndex(x => x.ConsentCode).IsUnique().HasDatabaseName("UQ_CRM_CONSENT_TYPES_CONSENT_CODE");
        builder.Property(x => x.ConsentTypeId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ConsentCode).HasMaxLength(30);
        builder.Property(x => x.NameEn).HasMaxLength(200);
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.WordingEn).HasMaxLength(4000);
        builder.Property(x => x.WordingAr).HasMaxLength(4000);
        builder.ConfigureAudit();
    }
}

public sealed class CrmClientConsentConfiguration : IEntityTypeConfiguration<CrmClientConsent>
{
    public void Configure(EntityTypeBuilder<CrmClientConsent> builder)
    {
        builder.ToTable("CRM_CLIENT_CONSENTS");
        builder.HasKey(x => x.ClientConsentId);
        builder.HasIndex(x => new { x.ClientId, x.ConsentTypeId });
        builder.Property(x => x.ClientConsentId).UseIdentityByDefaultColumn();
        builder.Property(x => x.WordingAr).HasMaxLength(4000);
        builder.Property(x => x.ActionCode).HasMaxLength(20);
        builder.Property(x => x.MethodCode).HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.MimeType).HasMaxLength(100);
        builder.Property(x => x.Sha256Hash).HasMaxLength(64);
        builder.ConfigureAudit();
    }
}
