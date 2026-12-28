using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>One paper the finance expects (an instalment, or the whole amount) and the paper received for it, if any.</summary>
public sealed record LndPaperDto(
    long? PaperId, int? InstallmentNo, DateOnly DueDate, decimal Amount, string? PaperNo, string? BankName, string StatusCode, DateOnly? ReceivedDate,
    DateOnly? ReturnedDate, string? ReturnedBy, bool CanHandBack);

public sealed record LndPapersDto(
    bool IsRequired, string PaperTypeCode, string PaperTypeLabel, string PaperCountCode, string CheckStepCode, string CheckStepLabel,
    bool IsReturnOnPayment, bool IsReturnAtClearance, int Expected, int Held, bool CanEdit, IReadOnlyList<LndPaperDto> Papers);

public sealed record LndPaperSaveDto(int? InstallmentNo, string? PaperNo, string? BankName);

public sealed record LndPapersSaveDto(IReadOnlyList<LndPaperSaveDto>? Papers);

public sealed record LndPapersReturnDto(IReadOnlyList<long>? PaperIds);

/// <summary>
/// Commercial papers of a consumer finance (Decree 869/2021 Cl 4.5; Ahmed, 21 Dec 2026, Preview 61, A5). The product's terms say whether the
/// customer gives cheques or promissory notes, one per instalment or one for the whole amount, which step waits for them (Delivery or
/// Supplier payment) and when they are handed back: once the instalment is paid, and every one still held at final clearance.
/// </summary>
public sealed class LndCommercialPaperService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser)
{
    public const string Held = "HELD";
    public const string Returned = "RETURNED";

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    public async Task<LndPapersDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var terms = await TermsAsync(loan, ct);
        var (slots, papers) = await SlotsAsync(loan, terms, ct);
        var canEdit = terms.IsPapersRequired && loan.StatusCode is not ("CLOSED" or "CANCELLED" or "REJECTED" or "WRITTEN_OFF");
        var list = slots.Select(s =>
        {
            var p = papers.FirstOrDefault(x => x.InstallmentNo == s.No);
            return new LndPaperDto(p?.PaperId, s.No, s.Due, s.Amount, p?.PaperNo, p?.BankName, p?.StatusCode ?? "MISSING", p?.ReceivedDate, p?.ReturnedDate,
                p?.ReturnedBy, p is { StatusCode: Held } && Returnable(loan, terms, s.Paid));
        }).ToList();
        return new LndPapersDto(terms.IsPapersRequired, terms.PaperTypeCode, Label(LndProductTerms.PaperTypes, terms.PaperTypeCode), terms.PaperCountCode,
            terms.PapersCheckStepCode, Label(LndProductTerms.PaperSteps, terms.PapersCheckStepCode), terms.IsPaperReturnOnPayment, terms.IsPaperReturnAtClearance,
            slots.Count, papers.Count(x => x.StatusCode != "CANCELLED"), canEdit, list);
    }

    /// <summary>Records the papers received: a number (and the bank, for a cheque) for each expected paper. A paper handed back cannot change.</summary>
    public async Task SaveAsync(long loanId, LndPapersSaveDto dto, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().SingleOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var terms = await TermsAsync(loan, ct);
        if (!terms.IsPapersRequired) throw new BusinessRuleException("The finance's product does not ask for commercial papers.");
        if (loan.StatusCode is "CLOSED" or "CANCELLED" or "REJECTED" or "WRITTEN_OFF") throw new BusinessRuleException("The finance is no longer open.");
        var (slots, _) = await SlotsAsync(loan, terms, ct);
        var tracked = await db.Set<LndCommercialPaper>().Where(x => x.LoanId == loanId).ToListAsync(ct);
        var today = LndLoanService.CairoToday(clock);
        var errors = new Dictionary<string, string[]>();
        foreach (var e in dto.Papers ?? [])
        {
            var slot = slots.FirstOrDefault(s => s.No == e.InstallmentNo);
            if (slot == default) { errors["papers"] = [$"The finance expects no paper for {(e.InstallmentNo is { } n ? $"instalment {n}" : "the whole amount")}."]; continue; }
            var no = string.IsNullOrWhiteSpace(e.PaperNo) ? null : e.PaperNo.Trim();
            var bank = string.IsNullOrWhiteSpace(e.BankName) ? null : e.BankName.Trim();
            var p = tracked.FirstOrDefault(x => x.InstallmentNo == e.InstallmentNo);
            if (p is { StatusCode: Returned })
            {
                if (no != p.PaperNo) errors["papers"] = [$"The paper of {Of(e.InstallmentNo)} was handed back; it cannot change."];
                continue;
            }
            if (no is null)
            {
                if (p is not null) db.Set<LndCommercialPaper>().Remove(p);
                continue;
            }
            if (no.Length > 50 || bank is { Length: > 100 }) { errors["papers"] = ["A paper number is at most 50 characters and a bank name 100."]; continue; }
            if (terms.PaperTypeCode == "CHEQUE" && bank is null) { errors["papers"] = [$"Enter the bank of the cheque for {Of(e.InstallmentNo)}."]; continue; }
            if (p is null)
            {
                p = new LndCommercialPaper { LoanId = loanId, InstallmentNo = e.InstallmentNo, ReceivedDate = today };
                db.Set<LndCommercialPaper>().Add(p);
                tracked.Add(p);
            }
            p.PaperTypeCode = terms.PaperTypeCode;
            p.PaperNo = no;
            p.BankName = terms.PaperTypeCode == "CHEQUE" ? bank : null;
            p.DueDate = slot.Due;
            p.PaperAmount = slot.Amount;
            p.StatusCode = Held;
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Hands papers back to the customer: each must be held and its instalment paid (or the finance closed, at final clearance).</summary>
    public async Task ReturnAsync(long loanId, LndPapersReturnDto dto, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var terms = await TermsAsync(loan, ct);
        var (slots, _) = await SlotsAsync(loan, terms, ct);
        var ids = (dto.PaperIds ?? []).Distinct().ToList();
        if (ids.Count == 0) throw new BusinessRuleException("Choose the papers to hand back.");
        var papers = await db.Set<LndCommercialPaper>().Where(x => x.LoanId == loanId && ids.Contains(x.PaperId)).ToListAsync(ct);
        if (papers.Count != ids.Count) throw new NotFoundException("A paper was not found on this finance.");
        var today = LndLoanService.CairoToday(clock);
        foreach (var p in papers)
        {
            var paid = slots.FirstOrDefault(s => s.No == p.InstallmentNo).Paid;
            if (p.StatusCode != Held || !Returnable(loan, terms, paid))
                throw new BusinessRuleException($"The paper {p.PaperNo} cannot be handed back yet: its instalment is not paid.");
            p.StatusCode = Returned;
            p.ReturnedDate = today;
            p.ReturnedBy = User;
        }
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loanId, EventCode = "PAPERS_RETURNED", EventDate = today, EventAmount = papers.Sum(x => x.PaperAmount),
            Notes = $"Handed back to the customer: {string.Join(", ", papers.Select(x => x.PaperNo))}.",
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Why the step cannot be accepted yet, or null: the step that waits for the papers, with fewer papers held than expected.</summary>
    public async Task<string?> MissingAsync(LndLoan loan, string stepCode, CancellationToken ct)
    {
        var terms = await TermsAsync(loan, ct);
        if (!terms.IsPapersRequired || !string.Equals(terms.PapersCheckStepCode, stepCode, StringComparison.OrdinalIgnoreCase)) return null;
        var (slots, papers) = await SlotsAsync(loan, terms, ct);
        var held = slots.Count(s => papers.Any(p => p.InstallmentNo == s.No));
        var kind = Label(LndProductTerms.PaperTypes, terms.PaperTypeCode).ToLowerInvariant();
        return held < slots.Count
            ? $"Record the customer's {kind}s under Commercial papers first: {held} of {slots.Count} received."
            : null;
    }

    // ---------- helpers ----------

    /// <summary>
    /// A paper can go back once its instalment is paid (when the terms say so), when the finance is closed (at final clearance), or when it was
    /// cancelled after delivery (28 Dec 2026, RFP 4.G.7 collateral release).
    /// </summary>
    private static bool Returnable(LndLoan loan, LndProductVersion terms, bool paid) =>
        (terms.IsPaperReturnOnPayment && paid) || (terms.IsPaperReturnAtClearance && loan.StatusCode == "CLOSED") || loan.StatusCode == "CANCELLED";

    private async Task<LndProductVersion> TermsAsync(LndLoan loan, CancellationToken ct) =>
        await db.Set<LndProductVersion>().AsNoTracking().SingleOrDefaultAsync(x => x.ProductVersionId == loan.ProductVersionId, ct)
        ?? new LndProductVersion();

    /// <summary>The papers the finance expects, from its schedule: one per instalment, or one for the whole amount due at maturity.</summary>
    private async Task<(List<(int? No, DateOnly Due, decimal Amount, bool Paid)> Slots, List<LndCommercialPaper> Papers)> SlotsAsync(
        LndLoan loan, LndProductVersion terms, CancellationToken ct)
    {
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && x.StatusCode != LndEod.Rescheduled)
            .OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        static decimal Due(LndInstallment i) => i.PrincipalDueAmount + i.InterestDueAmount + i.ChargesDueAmount + i.InsuranceDueAmount;
        List<(int? No, DateOnly Due, decimal Amount, bool Paid)> slots = !terms.IsPapersRequired || schedule.Count == 0 ? []
            : terms.PaperCountCode == "ONE_FOR_TOTAL"
                ? [(null, schedule[^1].DueDate, schedule.Sum(Due), schedule.All(i => i.StatusCode == "PAID"))]
                : [.. schedule.Select(i => ((int?)i.InstallmentNo, i.DueDate, Due(i), i.StatusCode == "PAID"))];
        var papers = await db.Set<LndCommercialPaper>().AsNoTracking().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);
        return (slots, papers);
    }

    private static string Of(int? installmentNo) => installmentNo is { } n ? $"instalment {n}" : "the whole amount";

    private static string Label(IReadOnlyList<Crm.CrmOptionDto> list, string code) => list.FirstOrDefault(x => x.Value == code)?.Label ?? code;
}
