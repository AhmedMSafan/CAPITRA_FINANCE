using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Adm;

/// <summary>
/// ADM_HOLIDAYS: the business calendar of all of CAPITRA (agreed with Ahmed, 11 Dec 2026): a day the company is closed besides the weekend.
/// Replaces the Treasury copy TRS_CALENDARS. The night batch, the business date and the workflow due dates use it.
/// </summary>
public class AdmHoliday : AuditableEntity
{
    public long HolidayId { get; set; }

    public DateOnly HolidayDate { get; set; }

    public string NameEn { get; set; } = string.Empty;

    public string NameAr { get; set; } = string.Empty;
}

/// <summary>ADM_WEEKEND_DAYS: the days of the week the company is closed (default Friday and Saturday).</summary>
public class AdmWeekendDay : AuditableEntity
{
    public long WeekendDayId { get; set; }

    /// <summary>0 Sunday … 6 Saturday (.NET DayOfWeek).</summary>
    public int DayOfWeekNo { get; set; }
}
