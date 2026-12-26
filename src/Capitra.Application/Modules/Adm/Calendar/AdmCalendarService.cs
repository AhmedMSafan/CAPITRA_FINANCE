using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Gl;
using Capitra.Domain.Modules.Adm;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Adm.Calendar;

public sealed record AdmHolidayDto(long HolidayId, DateOnly HolidayDate, string NameEn, string NameAr);

/// <summary>The Business Calendar page: the weekend days (0 Sunday … 6 Saturday), the years that have holidays and the holidays of one year.</summary>
public sealed record AdmCalendarDto(IReadOnlyList<int> WeekendDays, int Year, IReadOnlyList<int> Years, IReadOnlyList<AdmHolidayDto> Holidays);

public sealed record AdmWeekendRequest(IReadOnlyList<int>? WeekendDays);

public sealed record AdmHolidayRequest(DateOnly? HolidayDate, string? NameEn, string? NameAr);

/// <summary>Admin > System Setup > Business Calendar (agreed with Ahmed, 11 Dec 2026): weekend days and holidays for all of CAPITRA.</summary>
public sealed class AdmCalendarService(ICapitraDbContext db, IClock clock)
{
    public async Task<AdmCalendarDto> GetAsync(int? year, CancellationToken ct)
    {
        var y = year ?? GlTime.Today(clock).Year;
        var weekend = await db.Set<AdmWeekendDay>().AsNoTracking().Select(x => x.DayOfWeekNo).OrderBy(x => x).ToListAsync(ct);
        if (weekend.Count == 0) weekend = [.. BusinessCalendar.DefaultWeekend.Select(d => (int)d)];
        var years = await db.Set<AdmHoliday>().AsNoTracking().Select(x => x.HolidayDate.Year).Distinct().ToListAsync(ct);
        var shown = years.Append(y).Append(GlTime.Today(clock).Year).Distinct().Order().ToList();
        var from = new DateOnly(y, 1, 1);
        var to = new DateOnly(y, 12, 31);
        var holidays = await db.Set<AdmHoliday>().AsNoTracking().Where(x => x.HolidayDate >= from && x.HolidayDate <= to).OrderBy(x => x.HolidayDate)
            .Select(x => new AdmHolidayDto(x.HolidayId, x.HolidayDate, x.NameEn, x.NameAr)).ToListAsync(ct);
        return new AdmCalendarDto(weekend, y, shown, holidays);
    }

    public async Task<AdmCalendarDto> SaveWeekendAsync(AdmWeekendRequest r, CancellationToken ct)
    {
        var days = (r.WeekendDays ?? []).Distinct().ToList();
        if (days.Any(d => d is < 0 or > 6)) throw BusinessValidationException.For("weekendDays", "Choose days of the week.");
        if (days.Count is 0 or > 3) throw BusinessValidationException.For("weekendDays", "Choose one to three weekend days.");
        var rows = await db.Set<AdmWeekendDay>().ToListAsync(ct);
        db.Set<AdmWeekendDay>().RemoveRange(rows.Where(x => !days.Contains(x.DayOfWeekNo)));
        db.Set<AdmWeekendDay>().AddRange(days.Where(d => rows.All(x => x.DayOfWeekNo != d)).Select(d => new AdmWeekendDay { DayOfWeekNo = d }));
        await db.SaveChangesAsync(ct);
        return await GetAsync(null, ct);
    }

    public async Task<AdmCalendarDto> AddHolidayAsync(AdmHolidayRequest r, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var en = r.NameEn?.Trim() ?? "";
        var ar = r.NameAr?.Trim() ?? "";
        if (r.HolidayDate is null) errors["holidayDate"] = ["Enter the date."];
        if (en.Length == 0) errors["nameEn"] = ["Enter the name."];
        if (ar.Length == 0) errors["nameAr"] = ["Enter the name in Arabic."];
        if (en.Length > 160 || ar.Length > 160) errors["nameEn"] = ["The name is too long."];
        if (r.HolidayDate is { } d && await db.Set<AdmHoliday>().AnyAsync(x => x.HolidayDate == d, ct)) errors["holidayDate"] = ["This day is already a holiday."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        db.Set<AdmHoliday>().Add(new AdmHoliday { HolidayDate = r.HolidayDate!.Value, NameEn = en, NameAr = ar });
        await db.SaveChangesAsync(ct);
        return await GetAsync(r.HolidayDate!.Value.Year, ct);
    }

    public async Task<AdmCalendarDto> DeleteHolidayAsync(long id, CancellationToken ct)
    {
        var h = await db.Set<AdmHoliday>().SingleOrDefaultAsync(x => x.HolidayId == id, ct) ?? throw new NotFoundException($"Holiday {id} was not found.");
        db.Set<AdmHoliday>().Remove(h);
        await db.SaveChangesAsync(ct);
        return await GetAsync(h.HolidayDate.Year, ct);
    }
}
