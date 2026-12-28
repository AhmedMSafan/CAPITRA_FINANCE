using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Crm;

public sealed class CrmComplaintConfiguration : IEntityTypeConfiguration<CrmComplaint>
{
    public void Configure(EntityTypeBuilder<CrmComplaint> builder)
    {
        builder.ToTable("CRM_COMPLAINTS");
        builder.HasKey(x => x.ComplaintId);
        builder.HasIndex(x => x.ComplaintNumber).IsUnique().HasDatabaseName("UQ_CRM_COMPLAINTS_COMPLAINT_NUMBER");
        builder.HasIndex(x => x.ClientId);
        builder.Property(x => x.ComplaintId).UseIdentityByDefaultColumn();
        builder.Property(x => x.ComplaintNumber).HasMaxLength(30);
        builder.Property(x => x.LoanNumber).HasMaxLength(30);
        builder.Property(x => x.ChannelCode).HasMaxLength(20);
        builder.Property(x => x.CategoryCode).HasMaxLength(30);
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.StatusCode).HasMaxLength(20);
        builder.Property(x => x.AssignedTo).HasMaxLength(100);
        builder.Property(x => x.FraReference).HasMaxLength(100);
        builder.Property(x => x.ResultCode).HasMaxLength(20);
        builder.Property(x => x.ReplyText).HasMaxLength(4000);
        builder.Property(x => x.ReplyChannelCode).HasMaxLength(20);
        builder.ConfigureAudit();
    }
}

public sealed class CrmComplaintEventConfiguration : IEntityTypeConfiguration<CrmComplaintEvent>
{
    public void Configure(EntityTypeBuilder<CrmComplaintEvent> builder)
    {
        builder.ToTable("CRM_COMPLAINT_EVENTS");
        builder.HasKey(x => x.ComplaintEventId);
        builder.HasIndex(x => x.ComplaintId);
        builder.Property(x => x.ComplaintEventId).UseIdentityByDefaultColumn();
        builder.Property(x => x.EventCode).HasMaxLength(30);
        builder.Property(x => x.Notes).HasMaxLength(4000);
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.MimeType).HasMaxLength(100);
        builder.Property(x => x.Sha256Hash).HasMaxLength(64);
        builder.ConfigureAudit();
    }
}
