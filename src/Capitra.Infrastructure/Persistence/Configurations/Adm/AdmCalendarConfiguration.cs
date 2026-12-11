using Capitra.Domain.Modules.Adm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Capitra.Infrastructure.Persistence.Configurations.Adm;

public sealed class AdmHolidayConfiguration : IEntityTypeConfiguration<AdmHoliday>
{
    public void Configure(EntityTypeBuilder<AdmHoliday> builder)
    {
        builder.ToTable("ADM_HOLIDAYS");
        builder.HasKey(x => x.HolidayId);
        builder.HasIndex(x => x.HolidayDate).IsUnique();

        builder.Property(x => x.HolidayId).UseIdentityByDefaultColumn();
        builder.Property(x => x.NameEn).HasMaxLength(160);
        builder.Property(x => x.NameAr).HasMaxLength(160);
        builder.ConfigureAudit();
    }
}

public sealed class AdmWeekendDayConfiguration : IEntityTypeConfiguration<AdmWeekendDay>
{
    public void Configure(EntityTypeBuilder<AdmWeekendDay> builder)
    {
        builder.ToTable("ADM_WEEKEND_DAYS");
        builder.HasKey(x => x.WeekendDayId);
        builder.HasIndex(x => x.DayOfWeekNo).IsUnique();

        builder.Property(x => x.WeekendDayId).UseIdentityByDefaultColumn();
        builder.ConfigureAudit();
    }
}
