using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Eod;
using Capitra.Application.Modules.Gl;
using Capitra.Domain.Modules.Eod;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Adm.Calendar;

/// <summary>
/// CAPITRA's business date, as T24 (agreed with Ahmed, 12 Dec 2026): the day the night batch has not closed yet, never the computer's
/// date. Every posting is dated with it. On a weekend or holiday postings are stopped, unless End of Day settings allow them; then they
/// are dated with the business date, the next business day.
/// </summary>
public sealed class BusinessDay(ICapitraDbContext db, IClock clock, IModuleSettings settings)
{
    public const string Blocked = "BLOCKED";

    /// <summary>The business date: the open day, else the business day after the last one closed, else today.</summary>
    public async Task<DateOnly> TodayAsync(CancellationToken ct) => await TodayAsync(await BusinessCalendar.LoadAsync(db, ct), ct);

    public async Task<DateOnly> TodayAsync(BusinessCalendar calendar, CancellationToken ct)
    {
        var open = await db.Set<EodDay>().AsNoTracking().Where(d => d.StatusCode == EodService.Statuses.Open).OrderBy(d => d.BusinessDate)
            .Select(d => (DateOnly?)d.BusinessDate).FirstOrDefaultAsync(ct);
        if (open is { } o) return o;
        var lastDone = await db.Set<EodDay>().AsNoTracking().MaxAsync(d => (DateOnly?)d.BusinessDate, ct);
        // with no day closed yet (a new system, or after reset-all-portfolios.sql) the business date is the computer's date, even on a
        // weekend or holiday (Ahmed, 11 Dec 2026); from the first close on it moves from business day to business day
        return lastDone is { } l ? calendar.Next(l) : GlTime.Today(clock);
    }

    /// <summary>The date a posting made now carries: the business date. Refused on a weekend or holiday when postings are stopped then.</summary>
    public async Task<DateOnly> PostingDateAsync(CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(db, ct);
        await EnsurePostingAllowedAsync(calendar, ct);
        return await TodayAsync(calendar, ct);
    }

    /// <summary>Refuses a posting on a weekend or holiday when End of Day settings stop postings then (the night batch's own go through).</summary>
    public async Task EnsurePostingAllowedAsync(CancellationToken ct) => await EnsurePostingAllowedAsync(await BusinessCalendar.LoadAsync(db, ct), ct);

    private async Task EnsurePostingAllowedAsync(BusinessCalendar calendar, CancellationToken ct)
    {
        if (EodScope.IsActive) return;
        var today = GlTime.Today(clock);
        if (calendar.IsBusinessDay(today)) return;
        var mode = await settings.TextAsync(ModuleSettingCatalog.Codes.EodHolidayPosting, ct);
        if (string.Equals(mode, Blocked, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException($"Today ({today:dd MMM yyyy}) is not a business day. Postings are stopped on weekends and holidays "
                + "(Admin › Module Setup › End of Day › Settings).");
    }
}
