using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Apex;
using Capitra.Domain.Modules.Gl;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Gl.Journals;

/// <summary>
/// Reverses every journal of a GL transaction set (shared by the reversals, 22 Dec 2026): a posted journal gets a REV- journal on the day,
/// one not yet posted is cancelled. Returns what was done, journal by journal.
/// </summary>
public static class GlTranSetReversal
{
    public static async Task<List<string>> ReverseAsync(ICapitraDbContext db, GlPostingApi gl, string tranSetId, DateOnly day, string reason, CancellationToken ct)
    {
        var done = new List<string>();
        var text = reason.Length <= 4000 ? reason : reason[..4000];
        var journals = await db.Set<GlJournalHeader>().AsNoTracking()
            .Where(h => h.ReferenceNo == tranSetId && !h.IsReversal && h.JournalStatus != "CANCELLED").OrderBy(h => h.JournalHeaderId).ToListAsync(ct);
        if (journals.Count == 0) throw new BusinessRuleException($"No GL journal of {tranSetId} was found; nothing was reversed.");
        try
        {
            foreach (var h in journals)
            {
                if (h.PostingStatus == "POSTED")
                {
                    await gl.ReverseJournalAsync(h.JournalHeaderId, day, text, ct);
                    done.Add("REV-" + h.JournalNo);
                }
                else
                {
                    await gl.CancelJournalAsync(h.JournalHeaderId, text, ct);
                    done.Add(h.JournalNo + " cancelled");
                }
            }
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL reversal failed, nothing was reversed: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        return done;
    }
}
