using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Adm;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Adm.Calendar;

/// <summary>
/// The business calendar of all of CAPITRA (agreed with Ahmed, 11 Dec 2026): the weekend days (ADM_WEEKEND_DAYS, Friday and Saturday
/// when none are set) and the holidays (ADM_HOLIDAYS). A business day is any other day.
/// </summary>
public sealed class BusinessCalendar(IReadOnlySet<DayOfWeek> weekend, IReadOnlySet<DateOnly> holidays)
{
    public static readonly DayOfWeek[] DefaultWeekend = [DayOfWeek.Friday, DayOfWeek.Saturday];

    public IReadOnlySet<DayOfWeek> Weekend => weekend;

    public bool IsBusinessDay(DateOnly day) => !weekend.Contains(day.DayOfWeek) && !holidays.Contains(day);

    /// <summary>The first business day after the day.</summary>
    public DateOnly Next(DateOnly day) => OnOrAfter(day.AddDays(1));

    /// <summary>The day itself when it is a business day, else the next one.</summary>
    public DateOnly OnOrAfter(DateOnly day)
    {
        for (var i = 0; i < 400 && !IsBusinessDay(day); i++) day = day.AddDays(1);
        return day;
    }

    /// <summary>The day itself when it is a business day, else the last business day before it.</summary>
    public DateOnly OnOrBefore(DateOnly day) => IsBusinessDay(day) ? day : Previous(day);

    /// <summary>The last business day before the day.</summary>
    public DateOnly Previous(DateOnly day)
    {
        day = day.AddDays(-1);
        for (var i = 0; i < 400 && !IsBusinessDay(day); i++) day = day.AddDays(-1);
        return day;
    }

    /// <summary>
    /// The last day whose interest the night batch of a business day accrues (Ahmed, 11 Dec 2026): with "before", up to the day before
    /// the next business day (Thursday accrues Thursday, Friday and Saturday); with "after", only the day itself (the next business day
    /// catches up the closed days). Never past the end of the day's month, so each month keeps its own interest.
    /// </summary>
    public DateOnly AccrueTo(DateOnly businessDay, bool before)
    {
        var next = Next(businessDay);
        var monthEnd = new DateOnly(businessDay.Year, businessDay.Month, DateTime.DaysInMonth(businessDay.Year, businessDay.Month));
        if (next > monthEnd) return monthEnd;
        return before ? next.AddDays(-1) : businessDay;
    }

    public static async Task<BusinessCalendar> LoadAsync(ICapitraDbContext db, CancellationToken ct)
    {
        var days = await db.Set<AdmWeekendDay>().AsNoTracking().Select(x => x.DayOfWeekNo).ToListAsync(ct);
        var holidays = await db.Set<AdmHoliday>().AsNoTracking().Select(x => x.HolidayDate).ToListAsync(ct);
        IEnumerable<DayOfWeek> weekend = days.Count == 0 ? DefaultWeekend : days.Where(d => d is >= 0 and <= 6).Select(d => (DayOfWeek)d);
        return new BusinessCalendar(weekend.ToHashSet(), holidays.ToHashSet());
    }
}
