using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Capitra.Application.Modules.Lnd;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

public sealed record ColLegalHearingDto(long HearingId, DateOnly HearingDate, string Outcome, DateOnly? NextHearingDate);

public sealed record ColLegalFeeDto(long FeeId, DateOnly FeeDate, string FeeName, decimal Amount, string ChargedToCode, decimal PaidAmount, string? GlTranSetId,
    decimal LawyerPaidAmount = 0, string? ReversalStatusCode = null, string? ReversalReason = null);

public sealed record ColLegalCaseDto(
    long LegalCaseId, string StageCode, string CaseTypeCode, string CaseTypeName, string LawyerCode, string LawyerName, string Reason, DateOnly SentDate,
    string SentByName, string? CaseNumber, string? CourtName, DateOnly? FiledDate, decimal? AmountClaimed, DateOnly? NextHearingDate, DateOnly? ClosedDate,
    IReadOnlyList<ColLegalHearingDto> Hearings, IReadOnlyList<ColLegalFeeDto> Fees, DateOnly? JudgmentDate, string? JudgmentResultCode,
    decimal? AmountAwarded, DateOnly? EnforcementDate, decimal? AmountRecovered, string? ClosingReasonCode);

/// <summary>The legal part of the customer collection page: the open case (else the last one), and what the user may do.</summary>
public sealed record ColLegalDto(
    ColLegalCaseDto? Case, bool InLegal, bool CanSend, bool CanEdit, IReadOnlyList<ColOptionDto> CaseTypes, IReadOnlyList<ColOptionDto> Lawyers,
    IReadOnlyList<ColOptionDto> Stages, IReadOnlyList<ColOptionDto> Results, IReadOnlyList<ColOptionDto> ClosingReasons, string? Notice = null);

public sealed record ColLegalSendDto(string? CaseTypeCode, string? LawyerCode, string? Reason);

public sealed record ColLegalUpdateDto(
    string? StageCode, string? CaseTypeCode, string? LawyerCode, string? CaseNumber, string? CourtName, DateOnly? FiledDate, decimal? AmountClaimed,
    DateOnly? NextHearingDate, DateOnly? JudgmentDate = null, string? JudgmentResultCode = null, decimal? AmountAwarded = null,
    DateOnly? EnforcementDate = null, decimal? AmountRecovered = null, string? ClosingReasonCode = null);

public sealed record ColLegalHearingAddDto(DateOnly? HearingDate, string? Outcome, DateOnly? NextHearingDate);

public sealed record ColLegalFeeAddDto(DateOnly? FeeDate, string? FeeName, decimal? Amount, string? ChargedToCode, string? PickedApprover = null);

/// <summary>
/// Legal cases (Ahmed, 17 Dec 2026, Preview 11). A Collections supervisor sends a finance to legal (case type, lawyer, reason); it stays on
/// the worklist with "In legal" and collectors can still log contacts. The supervisor keeps the case: its stage, number, court, filed date,
/// amount claimed and next hearing, the hearings and the fees. A fee posts the rule "Legal fee" of product COLLECTION (our legal expense);
/// charged to the customer it is also a due of the customer in Pay Customer Dues, paid back by the rule "Legal fee payment".
/// </summary>
public sealed class ColLegalService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay, IUserDirectory users,
    ProductActionPosting posting, LndHardshipService hardship)
{
    public static readonly ColOptionDto[] Stages =
    [
        new("PREPARING", "Preparing"), new("FILED", "Filed"), new("IN_COURT", "In court"), new("JUDGMENT", "Judgment"), new("ENFORCEMENT", "Enforcement"),
        new("CLOSED", "Closed"),
    ];

    /// <summary>The judgment's result (Preview 21).</summary>
    public static readonly ColOptionDto[] Results = [new("WON", "Won"), new("PARTLY_WON", "Partly won"), new("LOST", "Lost")];

    /// <summary>Why the legal case is closed (Preview 21); required to close it.</summary>
    public static readonly ColOptionDto[] ClosingReasons =
        [new("PAID", "Paid"), new("SETTLED", "Settled"), new("UNENFORCEABLE", "Judgment unenforceable"), new("WITHDRAWN", "Withdrawn")];

    public const string Customer = "CUSTOMER";
    public const string Company = "COMPANY";

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private Task<bool> CanEditAsync(CancellationToken ct) => users.HasPermissionAsync(User, Permissions.Collection.Assign, ct);

    /// <summary>The finances with a legal case not closed.</summary>
    public async Task<HashSet<long>> InLegalAsync(IReadOnlyCollection<long> loanIds, CancellationToken ct) =>
        [.. await db.Set<ColLegalCase>().AsNoTracking().Where(x => loanIds.Contains(x.LoanId) && x.StageCode != "CLOSED").Select(x => x.LoanId).ToListAsync(ct)];

    public async Task<ColLegalDto> GetAsync(long loanId, CancellationToken ct)
    {
        var c = await db.Set<ColLegalCase>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.StageCode == "CLOSED" ? 1 : 0)
            .ThenByDescending(x => x.LegalCaseId).FirstOrDefaultAsync(ct);
        var types = await db.Set<ColLkpLegalCaseType>().AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.NameEn).ToListAsync(ct);
        var lawyers = await db.Set<ColLkpLawyer>().AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.NameEn).ToListAsync(ct);
        var canEdit = await CanEditAsync(ct);
        var status = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == loanId).Select(x => x.StatusCode).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var inLegal = c is not null && c.StageCode != "CLOSED";
        ColLegalCaseDto? dto = null;
        if (c is not null)
        {
            var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
            var hearings = await db.Set<ColLegalHearing>().AsNoTracking().Where(x => x.LegalCaseId == c.LegalCaseId).OrderBy(x => x.HearingDate)
                .ThenBy(x => x.HearingId).ToListAsync(ct);
            var fees = await db.Set<ColLegalFee>().AsNoTracking().Where(x => x.LegalCaseId == c.LegalCaseId).OrderBy(x => x.FeeDate).ThenBy(x => x.FeeId).ToListAsync(ct);
            dto = new ColLegalCaseDto(c.LegalCaseId, c.StageCode, c.CaseTypeCode, types.FirstOrDefault(t => t.Code == c.CaseTypeCode)?.NameEn ?? c.CaseTypeCode,
                c.LawyerCode, lawyers.FirstOrDefault(t => t.Code == c.LawyerCode)?.NameEn ?? c.LawyerCode, c.Reason, c.SentDate,
                names.GetValueOrDefault(c.SentBy, c.SentBy), c.CaseNumber, c.CourtName, c.FiledDate, c.AmountClaimed, c.NextHearingDate, c.ClosedDate,
                [.. hearings.Select(h => new ColLegalHearingDto(h.HearingId, h.HearingDate, h.Outcome, h.NextHearingDate))],
                [.. fees.Select(f => new ColLegalFeeDto(f.FeeId, f.FeeDate, f.FeeName, f.Amount, f.ChargedToCode, f.PaidAmount, f.GlTranSetId, f.LawyerPaidAmount,
                    f.ReversalStatusCode, f.ReversalReason))],
                c.JudgmentDate, c.JudgmentResultCode, c.AmountAwarded, c.EnforcementDate, c.AmountRecovered, c.ClosingReasonCode);
        }
        // a closed (paid off) finance is display only (18 Dec 2026): its legal case cannot change
        return new ColLegalDto(dto, inLegal, canEdit && !inLegal && status is St.Active or St.WrittenOff, canEdit && inLegal && status != St.Closed,
            [.. types.Where(t => t.IsActive).Select(t => new ColOptionDto(t.Code, t.NameEn))],
            [.. lawyers.Where(t => t.IsActive).Select(t => new ColOptionDto(t.Code, t.NameEn))], Stages, Results, ClosingReasons);
    }

    public async Task<ColLegalDto> SendAsync(long loanId, ColLegalSendDto dto, CancellationToken ct)
    {
        if (!await CanEditAsync(ct)) throw new BusinessRuleException("Only a Collections supervisor sends a finance to legal.");
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw BusinessValidationException.For("reason", "Give the reason for sending the finance to legal.");
        if (reason.Length > 500) throw BusinessValidationException.For("reason", "The reason is longer than 500 characters.");
        var type = await CaseTypeAsync(dto.CaseTypeCode, ct);
        var lawyer = await LawyerAsync(dto.LawyerCode, ct);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (loan.StatusCode is not (St.Active or St.WrittenOff)) throw new BusinessRuleException("Only an active or written-off finance can be sent to legal.");
        if (await db.Set<ColLegalCase>().AnyAsync(x => x.LoanId == loanId && x.StageCode != "CLOSED", ct))
            throw new BusinessRuleException("The finance is already in legal.");
        // hardship (22 Dec 2026): no new legal step while the customer's case pauses Collections
        await hardship.CheckCollectionAsync(loanId, ct);
        db.Set<ColLegalCase>().Add(new ColLegalCase
        {
            LoanId = loanId, ClientId = loan.ClientId, CaseTypeCode = type, LawyerCode = lawyer, Reason = reason, SentDate = await businessDay.TodayAsync(ct),
            SentBy = User, StageCode = "PREPARING",
        });
        await db.SaveChangesAsync(ct);
        return await GetAsync(loanId, ct);
    }

    public async Task<ColLegalDto> UpdateAsync(long loanId, long caseId, ColLegalUpdateDto dto, CancellationToken ct)
    {
        var c = await OpenCaseAsync(loanId, caseId, ct);
        var stage = (dto.StageCode ?? "").Trim().ToUpperInvariant();
        if (Stages.All(s => s.Code != stage)) throw BusinessValidationException.For("stageCode", "Choose the stage.");
        // hardship (22 Dec 2026): the case is not moved to its next stage while the customer is in hardship; closing it is allowed
        if (stage != c.StageCode && stage != "CLOSED") await hardship.CheckCollectionAsync(loanId, ct);
        if (dto.AmountClaimed is < 0) throw BusinessValidationException.For("amountClaimed", "The amount claimed cannot be negative.");
        var number = Clean(dto.CaseNumber, 100, "caseNumber", "case number");
        var court = Clean(dto.CourtName, 200, "courtName", "court");
        var today = await businessDay.TodayAsync(ct);
        if (dto.FiledDate is { } filed && filed > today) throw BusinessValidationException.For("filedDate", "The filed date cannot be after today.");
        // the stage's own facts (Preview 21): the judgment's date and result to save at Judgment, the closing reason to close
        var result = Code(dto.JudgmentResultCode, Results, "judgmentResultCode", "Choose the judgment's result.");
        var closing = Code(dto.ClosingReasonCode, ClosingReasons, "closingReasonCode", "Choose why the case is closed.");
        if (stage == "JUDGMENT" && dto.JudgmentDate is null) throw BusinessValidationException.For("judgmentDate", "Enter the judgment date.");
        if (stage == "JUDGMENT" && result is null) throw BusinessValidationException.For("judgmentResultCode", "Choose the judgment's result.");
        if (stage == "CLOSED" && closing is null) throw BusinessValidationException.For("closingReasonCode", "Choose why the case is closed.");
        if (dto.JudgmentDate is { } judged && judged > today) throw BusinessValidationException.For("judgmentDate", "The judgment date cannot be after today.");
        if (dto.EnforcementDate is { } enforced && enforced > today)
            throw BusinessValidationException.For("enforcementDate", "The enforcement start date cannot be after today.");
        if (dto.AmountAwarded is < 0) throw BusinessValidationException.For("amountAwarded", "The amount awarded cannot be negative.");
        if (dto.AmountRecovered is < 0) throw BusinessValidationException.For("amountRecovered", "The amount recovered cannot be negative.");
        c.CaseTypeCode = await CaseTypeAsync(dto.CaseTypeCode, ct, c.CaseTypeCode);
        c.LawyerCode = await LawyerAsync(dto.LawyerCode, ct, c.LawyerCode);
        c.StageCode = stage;
        c.CaseNumber = number;
        c.CourtName = court;
        c.FiledDate = dto.FiledDate;
        c.AmountClaimed = dto.AmountClaimed;
        c.NextHearingDate = dto.NextHearingDate;
        c.JudgmentDate = dto.JudgmentDate;
        c.JudgmentResultCode = result;
        c.AmountAwarded = dto.AmountAwarded;
        c.EnforcementDate = dto.EnforcementDate;
        c.AmountRecovered = dto.AmountRecovered;
        c.ClosingReasonCode = stage == "CLOSED" ? closing : null;
        c.ClosedDate = stage == "CLOSED" ? today : null;
        await db.SaveChangesAsync(ct);
        return await GetAsync(loanId, ct);
    }

    /// <summary>A hearing that took place, what happened, and the next hearing date (it becomes the case's next hearing).</summary>
    public async Task<ColLegalDto> AddHearingAsync(long loanId, long caseId, ColLegalHearingAddDto dto, CancellationToken ct)
    {
        var c = await OpenCaseAsync(loanId, caseId, ct);
        var outcome = (dto.Outcome ?? "").Trim();
        if (dto.HearingDate is not { } date) throw BusinessValidationException.For("hearingDate", "Enter the hearing date.");
        if (outcome.Length == 0) throw BusinessValidationException.For("outcome", "Write what happened at the hearing.");
        if (outcome.Length > 500) throw BusinessValidationException.For("outcome", "What happened is longer than 500 characters.");
        if (dto.NextHearingDate is { } next && next <= date) throw BusinessValidationException.For("nextHearingDate", "The next hearing must be after this one.");
        db.Set<ColLegalHearing>().Add(new ColLegalHearing { LegalCaseId = c.LegalCaseId, HearingDate = date, Outcome = outcome, NextHearingDate = dto.NextHearingDate });
        c.NextHearingDate = dto.NextHearingDate;
        await db.SaveChangesAsync(ct);
        return await GetAsync(loanId, ct);
    }

    /// <summary>A fee of the case: posted at once (rule "Legal fee" of product COLLECTION), charged to the customer or our expense.</summary>
    public async Task<ColLegalDto> AddFeeAsync(long loanId, long caseId, ColLegalFeeAddDto dto, CancellationToken ct)
    {
        var name = (dto.FeeName ?? "").Trim();
        if (name.Length == 0) throw BusinessValidationException.For("feeName", "Enter what the fee is for.");
        if (name.Length > 200) throw BusinessValidationException.For("feeName", "The fee name is longer than 200 characters.");
        if (dto.Amount is not > 0) throw BusinessValidationException.For("amount", "Enter the fee amount.");
        if (decimal.Round(dto.Amount.Value, 2) != dto.Amount) throw BusinessValidationException.For("amount", "Use at most 2 decimals.");
        await hardship.CheckCollectionAsync(loanId, ct);
        var to = (dto.ChargedToCode ?? "").Trim().ToUpperInvariant();
        if (to is not (Customer or Company)) throw BusinessValidationException.For("chargedToCode", "Choose who pays the fee.");
        var today = await businessDay.PostingDateAsync(ct);
        var feeDate = dto.FeeDate ?? today;
        if (feeDate > today) throw BusinessValidationException.For("feeDate", "The fee date cannot be after today.");

        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var c = await OpenCaseAsync(loanId, caseId, ct);
        var loanNumber = await db.Set<LndLoan>().Where(x => x.LoanId == loanId).Select(x => x.LoanNumber).FirstAsync(ct);
        var fee = new ColLegalFee
        {
            LegalCaseId = c.LegalCaseId, LoanId = loanId, ClientId = c.ClientId, FeeDate = feeDate, FeeName = name, Amount = dto.Amount.Value, ChargedToCode = to,
        };
        db.Set<ColLegalFee>().Add(fee);
        await db.SaveChangesAsync(ct);
        try
        {
            fee.GlTranSetId = await posting.PostAsync(ProductActions.LegalFee,
                new ProductActionDocument("COL_LEGAL_FEE", fee.FeeId.ToString(CultureInfo.InvariantCulture), $"LGL-{loanNumber}-{fee.FeeId}", today,
                    FctCollectionRepaymentService.CurrencyCode, $"Legal fee · {name} · finance {loanNumber}"),
                code => code == "FEE_AMOUNT" ? fee.Amount : null, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting of the legal fee failed, nothing was saved: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(loanId, ct);
    }

    private async Task<ColLegalCase> OpenCaseAsync(long loanId, long caseId, CancellationToken ct)
    {
        if (!await CanEditAsync(ct)) throw new BusinessRuleException("Only a Collections supervisor keeps the legal case.");
        var c = await db.Set<ColLegalCase>().FirstOrDefaultAsync(x => x.LegalCaseId == caseId && x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Legal case {caseId} was not found.");
        if (c.StageCode == "CLOSED") throw new BusinessRuleException("The legal case is closed.");
        var loan = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == loanId).Select(x => new { x.LoanNumber, x.StatusCode }).FirstAsync(ct);
        if (loan.StatusCode == St.Closed) throw new BusinessRuleException(ColCollectionsService.ClosedFinance(loan.LoanNumber));
        return c;
    }

    private async Task<string> CaseTypeAsync(string? code, CancellationToken ct, string? keep = null)
    {
        var c = (code ?? "").Trim();
        if (c.Length == 0 && keep is not null) return keep;
        if (c == keep) return c;
        return await db.Set<ColLkpLegalCaseType>().AnyAsync(x => x.Code == c && x.IsActive, ct) ? c
            : throw BusinessValidationException.For("caseTypeCode", "Choose the case type.");
    }

    private async Task<string> LawyerAsync(string? code, CancellationToken ct, string? keep = null)
    {
        var c = (code ?? "").Trim();
        if (c.Length == 0 && keep is not null) return keep;
        if (c == keep) return c;
        return await db.Set<ColLkpLawyer>().AnyAsync(x => x.Code == c && x.IsActive, ct) ? c
            : throw BusinessValidationException.For("lawyerCode", "Choose the lawyer.");
    }

    /// <summary>The code upper-cased and checked against the list, or null when empty.</summary>
    private static string? Code(string? value, ColOptionDto[] list, string field, string message)
    {
        var v = (value ?? "").Trim().ToUpperInvariant();
        if (v.Length == 0) return null;
        return list.Any(o => o.Code == v) ? v : throw BusinessValidationException.For(field, message);
    }

    private static string? Clean(string? v, int max, string field, string what)
    {
        var t = (v ?? "").Trim();
        if (t.Length > max) throw BusinessValidationException.For(field, $"The {what} is longer than {max} characters.");
        return t.Length == 0 ? null : t;
    }

    // ---------------------------------------------------------------- legal fees as customer dues

    /// <summary>The customer's legal fees charged to them and not fully paid, as dues (Kind LGL, Id = the fee).</summary>
    public async Task<List<ColDueDto>> DuesAsync(long clientId, CancellationToken ct)
    {
        var rows = await (from f in db.Set<ColLegalFee>().AsNoTracking()
                          join l in db.Set<LndLoan>().AsNoTracking() on f.LoanId equals l.LoanId
                          where f.ClientId == clientId && f.ChargedToCode == Customer && f.PaidAt == null && f.ReversalStatusCode != "REVERSED"
                          select new { f.FeeId, f.FeeName, f.FeeDate, f.Amount, f.PaidAmount, l.LoanNumber }).ToListAsync(ct);
        return [.. rows.Select(r => new ColDueDto("LGL", r.FeeId, $"Legal fee · {r.LoanNumber}", r.FeeName, r.FeeDate, r.Amount, r.PaidAmount,
            r.Amount - r.PaidAmount, r.PaidAmount > 0 ? "PARTIALLY_PAID" : "OPEN"))];
    }

    /// <summary>The customers with a legal fee to pay, for the customer list of Pay Customer Dues.</summary>
    public async Task<IReadOnlyList<FctOptionDto>> CustomersAsync(CancellationToken ct)
    {
        var ids = await db.Set<ColLegalFee>().AsNoTracking().Where(x => x.ChargedToCode == Customer && x.PaidAt == null && x.ReversalStatusCode != "REVERSED").Select(x => x.ClientId).Distinct()
            .ToListAsync(ct);
        return [.. (await db.Set<CrmClient>().AsNoTracking().Where(x => ids.Contains(x.ClientId)).Select(x => new { x.ClientId, x.ClientName }).ToListAsync(ct))
            .Select(x => new FctOptionDto(x.ClientId.ToString(CultureInfo.InvariantCulture), x.ClientName))];
    }

    /// <summary>Pays a legal fee back from one or more of the customer's payment sources, under one GL transaction set.</summary>
    public async Task<string> PayAsync(long clientId, long feeId, IReadOnlyList<ColSourcePartDto> parts, DateOnly today, CancellationToken ct)
    {
        if (parts.Select(p => p.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        if (parts.Any(p => p.Amount is null or <= 0)) throw new BusinessRuleException("The amount to pay must be more than zero.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var fee = await db.Set<ColLegalFee>().FirstOrDefaultAsync(x => x.FeeId == feeId, ct) ?? throw new NotFoundException($"Legal fee {feeId} was not found.");
        if (fee.ClientId != clientId || fee.ChargedToCode != Customer || fee.PaidAt is not null || fee.ReversalStatusCode == "REVERSED")
            throw new BusinessRuleException("The legal fee is not a due of this customer. Refresh the page.");
        var outstanding = fee.Amount - fee.PaidAmount;
        var total = parts.Sum(p => p.Amount!.Value);
        if (total > outstanding) throw new BusinessRuleException($"The amounts are more than the fee's outstanding {outstanding:#,0.00}.");
        var loanNumber = await db.Set<LndLoan>().Where(x => x.LoanId == fee.LoanId).Select(x => x.LoanNumber).FirstAsync(ct);

        var used = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var part in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == part.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {part.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != clientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED")
                throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount; // money held by a payment waiting in the Inbox is not free
            if (part.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {available:#,0.00} available.");
            used.Add((source, txn, part.Amount!.Value));
        }

        var from = string.Join(", ", used.Select(u => u.Txn.RepaymentNumber));
        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.LegalFeePayment,
                new ProductActionDocument("COL_LEGAL_FEE", fee.FeeId.ToString(CultureInfo.InvariantCulture), $"LGL-{loanNumber}-{fee.FeeId}", today,
                    FctCollectionRepaymentService.CurrencyCode, $"Legal fee {fee.FeeName} · finance {loanNumber}: paid {total:#,0.00} from {from}"),
                code => code == "PAYMENT_AMOUNT" ? total : null, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        foreach (var (source, txn, amount) in used)
        {
            source.AllocatedAmount += amount;
            txn.AllocatedAmount += amount;
            await ColCustomerAccountBook.MoveAsync(db, clientId, today, -amount, ColCustomerAccountBook.LegalFeePayment, txn.RepaymentTxnId,
                txn.RepaymentNumber, $"Legal fee paid · {loanNumber}", ts, ct);
            db.Add(new ColLegalFeePayment
            {
                FeeId = fee.FeeId, ClientId = clientId, RepaymentSourceId = source.RepaymentSourceId, RepaymentTxnId = txn.RepaymentTxnId, PaymentDate = today,
                PaymentAmount = amount, GlTranSetId = ts,
            });
        }
        fee.PaidAmount += total;
        if (fee.PaidAmount >= fee.Amount) fee.PaidAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return fee.PaidAt is null
            ? $"{total:#,0.00} of the legal fee of finance {loanNumber} was paid. GL Tran Set ID {ts}."
            : $"The legal fee of finance {loanNumber} is paid. GL Tran Set ID {ts}.";
    }
}
