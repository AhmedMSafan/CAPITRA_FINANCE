using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>A built-in transaction type: its name and the GL account on the other side of the current account.</summary>
public sealed record TrsPostingTypeDto(string Code, string Name, string GlCode, string? GlName, bool IsMoneyIn);

/// <summary>One of our active current accounts, with its description (purpose), balance and GL account.</summary>
public sealed record TrsPostingAccountDto(long AccountId, long BankId, string BankName, string AccountNo, string? Purpose, string CurrencyCode, decimal Balance,
    string? GlCode, string? GlName);

public sealed record TrsPostingOptionsDto(DateOnly BusinessDate, IReadOnlyList<TrsPostingTypeDto> Types, IReadOnlyList<TrsPostingAccountDto> Accounts,
    decimal InsurancePayable = 0, IReadOnlyList<TrsLawyerDueDto>? Lawyers = null);

/// <summary>A lawyer with legal fees due to them (230105): the fees of their cases not yet paid to them, and the lawyer payments waiting for approval.</summary>
public sealed record TrsLawyerDueDto(string Code, string Name, decimal Due, decimal Waiting);

/// <summary>A legal fee of one of the lawyer's cases, what Treasury has paid the lawyer of it and what is left.</summary>
public sealed record TrsLawyerFeeDto(long FeeId, DateOnly FeeDate, string FeeName, string LoanNumber, string? CaseNumber, string ChargedToCode, decimal Amount,
    decimal PaidToLawyer, decimal Left);

/// <summary>Transaction Posting History filters (18 Dec 2026); empty ones are not applied.</summary>
public sealed record TrsPostingFilterDto(string? TypeCode, string? StatusCode, decimal? AmountFrom, decimal? AmountTo, DateOnly? DateFrom, DateOnly? DateTo, string? Q);

public sealed record TrsPostingRowDto(long TransactionId, string TransactionNo, string TypeCode, string TypeName, long AccountId, string BankName, string AccountNo,
    string? Purpose, string CurrencyCode, decimal Amount, DateOnly ValueDate, string Reference, string? Note, string StatusCode, string CreatedBy,
    string? DecidedBy, string? RejectReason, string? GlTranSetId, bool CanDecide, string? LawyerName = null, string? ApprovalWith = null,
    string? ReversalStatusCode = null, string? ReversalReason = null, string? ReversalRequestedBy = null, string? ReversedBy = null);

/// <summary>Ask for the reversal of a posted transaction (22 Dec 2026): why, and the approver when the maker picks one.</summary>
public sealed record TrsReverseDto(string? Reason, string? PickedApprover = null);

public sealed record TrsPostingSaveDto(string TypeCode, long AccountId, decimal Amount, string? Reference, string? Note, string? LawyerCode = null,
    string? PickedApprover = null);

public sealed record TrsPostingRejectDto(string? Reason);

/// <summary>
/// Treasury › Transaction Posting (agreed with Ahmed, 13 Dec 2026, trstx-preview; was the Transactions module until 18 Dec 2026): built-in transaction types with fixed GL entries, like T24's Funds
/// Transfer. One user saves (PENDING_APPROVAL); another user approves (posts the GL and moves the current account's own balance) or
/// rejects with a reason. Types: Capital increase (Dr the current account / Cr 310101 Share Capital), Insurance premium to insurer (Dr 230803),
/// Legal fees to lawyer (Dr 230105, 18 Dec 2026). The main screen lists what waits for approval; History lists everything with filters.
/// </summary>
public sealed class TrsTransactionPostingService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay,
    GlTranSetIds tranSetIds, GlPostingApi gl, Capitra.Application.Modules.Wfe.WfeApprovals approvals, Capitra.Application.Modules.Wfe.WfeRecall recall)
{
    /// <summary>A transaction is always approved by another user, from the Inbox (Ahmed, 19 Dec 2026).</summary>
    public const string PostingApproval = "TRS_TRANSACTION";

    /// <summary>The reversal of a posted transaction (Ahmed, 22 Dec 2026): Treasury settings › Approvals, default Yes.</summary>
    public const string ReverseApproval = "TRS_TRANSACTION_REVERSE";

    public const string CapitalIncrease = "CAPITAL_INCREASE";
    public const string InsurerPayment = "INSURER_PAYMENT";
    public const string LawyerPayment = "LAWYER_PAYMENT";
    private const string LegalFeesPayableGl = "230105";
    private const string InsurancePayableGl = "230803";
    private const string Pending = "PENDING_APPROVAL";

    /// <summary>The built-in types: code, name, the GL account on the other side, money into the current account or out of it.</summary>
    private static readonly (string Code, string Name, string GlCode, bool IsMoneyIn)[] Types =
    [
        (CapitalIncrease, "Capital increase", "310101", true),
        // the insurance premiums collected from customers, paid to the insurer (16 Dec 2026): Dr 230803 Insurance payable / Cr the current account
        (InsurerPayment, "Insurance premium to insurer", InsurancePayableGl, false),
        // the legal fees due to a lawyer (18 Dec 2026): Dr 230105 Legal Fees Payable / Cr the current account; the fees are paid oldest first
        (LawyerPayment, "Legal fees to lawyer", LegalFeesPayableGl, false),
    ];

    /// <summary>What is owed to the insurer now: the posted credit balance of 230803 Insurance payable.</summary>
    public async Task<decimal> InsurancePayableAsync(CancellationToken ct) =>
        await (from i in db.Set<GlPostingBalanceImpact>()
               join c in db.Set<GlAccountCombination>() on i.AccountCombinationId equals c.AccountCombinationId
               join a in db.Set<GlAccount>() on c.AccountId equals a.AccountId
               where i.ImpactStatus == "APPLIED" && a.AccountCode == InsurancePayableGl
               select (decimal?)(i.AccountedCr - i.AccountedDr)).SumAsync(ct) ?? 0;

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    public async Task<TrsPostingOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var codes = Types.Select(t => t.GlCode).ToList();
        var accounts = await AccountsAsync(ct);
        codes.AddRange(accounts.Where(a => a.GlCode is not null).Select(a => a.GlCode!));
        var names = await GlNamesAsync(codes, ct);
        return new TrsPostingOptionsDto(await businessDay.TodayAsync(ct),
            [.. Types.Select(t => new TrsPostingTypeDto(t.Code, t.Name, t.GlCode, names.GetValueOrDefault(t.GlCode), t.IsMoneyIn))],
            [.. accounts.Select(a => a with { GlName = a.GlCode is null ? null : names.GetValueOrDefault(a.GlCode) })], await InsurancePayableAsync(ct),
            await LawyersAsync(ct));
    }

    public async Task<IReadOnlyList<TrsPostingRowDto>> ListAsync(CancellationToken ct)
    {
        var rows = await (from t in db.Set<TrsTransaction>().AsNoTracking()
                          join a in db.Set<TrsBankAccount>() on t.AccountId equals a.AccountId
                          join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                          orderby t.TransactionId descending
                          select new { t, a.AccountNo, a.PurposeEn, b.BankNameEn }).Take(500).ToListAsync(ct);
        var lawyers = await LawyerNamesAsync(ct);
        var with = await approvals.OpenOfTypeAsync(PostingApproval, ct);
        return [.. rows.Select(r => Row(r.t, r.BankNameEn, r.AccountNo, r.PurposeEn, lawyers) with { ApprovalWith = with.GetValueOrDefault(r.t.TransactionId) })];
    }

    public async Task<TrsPostingRowDto> CreateAsync(TrsPostingSaveDto dto, CancellationToken ct)
    {
        var code = (dto.TypeCode ?? "").Trim();
        var i = Array.FindIndex(Types, t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));
        if (i < 0) throw new BusinessRuleException("Choose the transaction type.");
        var type = Types[i];
        if (dto.Amount <= 0) throw new BusinessRuleException("The amount must be more than zero.");
        if (decimal.Round(dto.Amount, 2) != dto.Amount) throw new BusinessRuleException("The amount can have at most 2 decimals.");
        var reference = (dto.Reference ?? "").Trim();
        if (reference.Length == 0) throw new BusinessRuleException(type.Code == InsurerPayment ? "Enter the reference: the insurer's invoice or statement number."
            : type.Code == LawyerPayment ? "Enter the reference: the lawyer's invoice or receipt number." : "Enter the reference (for example the board resolution).");
        await CheckInsurerAsync(type.Code, dto.Amount, null, ct);
        var lawyerCode = await CheckLawyerAsync(type.Code, dto.LawyerCode, dto.Amount, null, ct);
        var account = await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == dto.AccountId && x.IsActive, ct)
            ?? throw new BusinessRuleException("Choose an active current account.");
        if (string.IsNullOrWhiteSpace(account.ErpAccountCode)) throw new BusinessRuleException("The current account has no GL account. Set it in Treasury › Banks.");
        await EnsureGlAsync(type.GlCode, ct);

        var today = await businessDay.TodayAsync(ct);
        var prefix = $"TRS-{today.Year.ToString(CultureInfo.InvariantCulture)}-";
        var last = await db.Set<TrsTransaction>().Where(x => x.TransactionNo.StartsWith(prefix)).OrderByDescending(x => x.TransactionNo)
            .Select(x => x.TransactionNo).FirstOrDefaultAsync(ct);
        var next = (last is null ? 0 : int.Parse(last[prefix.Length..], CultureInfo.InvariantCulture)) + 1;
        var t = new TrsTransaction
        {
            TransactionNo = prefix + next.ToString("000000", CultureInfo.InvariantCulture),
            TypeCode = type.Code, AccountId = account.AccountId, CurrencyCode = account.CurrencyCode, Amount = dto.Amount, ValueDate = today,
            Reference = Cut(reference, 100)!, Note = Cut(dto.Note?.Trim() is { Length: > 0 } n ? n : null, 500), StatusCode = Pending, LawyerCode = lawyerCode,
        };
        db.Set<TrsTransaction>().Add(t);
        await db.SaveChangesAsync(ct);
        var bankName = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == account.BankId).Select(x => x.BankNameEn).FirstAsync(ct);
        await approvals.RequestAsync(new(PostingApproval, t.TransactionId, t.TransactionNo, $"{type.Name} {t.TransactionNo}", t.Amount, bankName, dto.PickedApprover), ct);
        return await GetAsync(t.TransactionId, ct);
    }

    /// <summary>Another user approves: the GL entry is posted and the current account's own balance moves, in one database transaction.</summary>
    internal async Task<TrsPostingRowDto> ApproveAsync(long id, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var t = await PendingAsync(id, ct);
        var type = Types.First(x => x.Code == t.TypeCode);
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == t.AccountId, ct);
        if (!account.IsActive) throw new BusinessRuleException("The current account is no longer active.");
        if (string.IsNullOrWhiteSpace(account.ErpAccountCode)) throw new BusinessRuleException("The current account has no GL account. Set it in Treasury › Banks.");
        await EnsureGlAsync(type.GlCode, ct);
        await CheckInsurerAsync(type.Code, t.Amount, t.TransactionId, ct);
        await CheckLawyerAsync(type.Code, t.LawyerCode, t.Amount, t.TransactionId, ct);
        var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == account.BankId).Select(x => x.BankNameEn).FirstAsync(ct);

        var date = await businessDay.PostingDateAsync(ct);
        var lawyerName = t.LawyerCode is null ? null : (await LawyerNamesAsync(ct)).GetValueOrDefault(t.LawyerCode, t.LawyerCode);
        var text = $"{type.Name}{(lawyerName is null ? "" : " " + lawyerName)} {t.TransactionNo} - {bank} {account.AccountNo} - {t.Reference}";
        var (dr, cr) = type.IsMoneyIn ? (account.ErpAccountCode.Trim(), type.GlCode) : (type.GlCode, account.ErpAccountCode.Trim());
        var ts = await TrsGl.PostAsync(tranSetIds, gl, "TRS_" + type.Code, date, t.CurrencyCode, $"{type.Name} - {t.TransactionNo}", text,
            [new TrsGlJournal($"{t.TransactionNo} - {type.Name}", text, "TRS_TRANSACTION", t.TransactionId.ToString(CultureInfo.InvariantCulture), t.TransactionNo,
                [new TrsGlLine(dr, t.Amount, 0, text), new TrsGlLine(cr, 0, t.Amount, text)])], "posted", ct);
        await TrsAccountBook.MoveAsync(db, account.AccountId, date, type.IsMoneyIn ? t.Amount : -t.Amount, "TRS_" + type.Code, t.TransactionNo,
            $"{type.Name} - {t.Reference}", ts, ct);
        // a lawyer payment pays the lawyer's fees oldest first, each in full before the next
        if (t.LawyerCode is { } lc)
        {
            var left = t.Amount;
            foreach (var f in await UnpaidFeesAsync(lc, true, ct))
            {
                if (left <= 0) break;
                var pay = Math.Min(left, f.Amount - f.LawyerPaidAmount);
                f.LawyerPaidAmount += pay;
                left -= pay;
            }
        }

        t.StatusCode = "POSTED";
        t.ValueDate = date;
        t.DecidedBy = User;
        t.DecidedAt = clock.UtcNow;
        t.GlTranSetId = ts;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    internal async Task<TrsPostingRowDto> RejectAsync(long id, TrsPostingRejectDto dto, CancellationToken ct)
    {
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw new BusinessRuleException("Enter the reason for rejecting.");
        var t = await PendingAsync(id, ct);
        t.StatusCode = "REJECTED";
        t.RejectReason = Cut(reason, 500);
        t.DecidedBy = User;
        t.DecidedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ================================================================ reversal of a posted transaction (Ahmed, 22 Dec 2026)

    /// <summary>
    /// A posted transaction is reversed: the GL entry is reversed, the current account's balance moves back, and a lawyer payment gives back
    /// what it paid of the lawyer's fees (the latest paid first). It waits for approval in the Inbox when Treasury settings › Approvals ask for it.
    /// </summary>
    public async Task<TrsPostingRowDto> RequestReverseAsync(long id, TrsReverseDto dto, CancellationToken ct)
    {
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw BusinessValidationException.For("reason", "Enter why it is reversed.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var t = await db.Set<TrsTransaction>().FirstOrDefaultAsync(x => x.TransactionId == id, ct) ?? throw new NotFoundException($"Transaction {id} was not found.");
        if (t.StatusCode != "POSTED" || t.GlTranSetId is null) throw new BusinessRuleException("Only a posted transaction can be reversed.");
        if (t.ReversalStatusCode == "PENDING") throw new BusinessRuleException("A reversal of this transaction already waits for approval.");
        t.ReversalStatusCode = "PENDING";
        t.ReversalReason = Cut(reason, 500);
        t.ReversalRequestedBy = User;
        t.ReversalRequestedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (await approvals.IsNeededAsync(ReverseApproval, ct))
        {
            var bank = await (from a in db.Set<TrsBankAccount>() join b in db.Set<TrsBank>() on a.BankId equals b.BankId where a.AccountId == t.AccountId select b.BankNameEn)
                .FirstAsync(ct);
            await approvals.RequestAsync(new(ReverseApproval, t.TransactionId, t.TransactionNo, $"Reverse {TypeName(t.TypeCode)} {t.TransactionNo}", t.Amount, bank,
                dto.PickedApprover), ct);
        }
        else await ApplyReverseAsync(t, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>The approver's decision (the Inbox): approve reverses it, reject leaves it posted. The caller's transaction holds it.</summary>
    internal async Task DecideReverseAsync(long id, bool approve, CancellationToken ct)
    {
        var t = await db.Set<TrsTransaction>().FirstOrDefaultAsync(x => x.TransactionId == id, ct) ?? throw new NotFoundException($"Transaction {id} was not found.");
        if (t.ReversalStatusCode != "PENDING") throw new BusinessRuleException("No reversal of this transaction waits for approval.");
        if (approve) { await ApplyReverseAsync(t, ct); return; }
        t.ReversalStatusCode = null; t.ReversalReason = null; t.ReversalRequestedBy = null; t.ReversalRequestedAt = null;
        await db.SaveChangesAsync(ct);
    }

    private async Task ApplyReverseAsync(TrsTransaction t, CancellationToken ct)
    {
        if (t.StatusCode != "POSTED" || t.GlTranSetId is null) throw new BusinessRuleException("The transaction is no longer posted.");
        var type = Types.First(x => x.Code == t.TypeCode);
        var date = await businessDay.PostingDateAsync(ct);
        await GlTranSetReversal.ReverseAsync(db, gl, t.GlTranSetId, date, $"{type.Name} {t.TransactionNo} reversed: {t.ReversalReason}", ct);
        await TrsAccountBook.MoveAsync(db, t.AccountId, date, type.IsMoneyIn ? -t.Amount : t.Amount, "TRS_" + type.Code + "_REV", t.TransactionNo,
            $"{type.Name} reversed - {t.Reference}", t.GlTranSetId, ct);
        // a lawyer payment: what it paid comes off the lawyer's fees, the latest paid first (payments fill the oldest first)
        if (t.LawyerCode is { } lc)
        {
            var left = t.Amount;
            var paid = await (from f in db.Set<ColLegalFee>()
                              join c in db.Set<ColLegalCase>() on f.LegalCaseId equals c.LegalCaseId
                              where c.LawyerCode == lc && f.LawyerPaidAmount > 0
                              orderby f.FeeDate descending, f.FeeId descending
                              select f).ToListAsync(ct);
            foreach (var f in paid)
            {
                if (left <= 0) break;
                var back = Math.Min(left, f.LawyerPaidAmount);
                f.LawyerPaidAmount -= back;
                left -= back;
            }
        }
        t.StatusCode = "REVERSED";
        t.ReversalStatusCode = "REVERSED";
        t.ReversedBy = User;
        t.ReversedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<TrsTransaction> PendingAsync(long id, CancellationToken ct)
    {
        var t = await db.Set<TrsTransaction>().FirstOrDefaultAsync(x => x.TransactionId == id, ct)
            ?? throw new NotFoundException($"Transaction {id} was not found.");
        if (t.StatusCode != Pending) throw new BusinessRuleException($"Transaction {t.TransactionNo} is already {t.StatusCode.ToLowerInvariant()}.");
        // a recall by the user who saved it (21 Dec 2026) is no decision of a second user
        if (!recall.Active && string.Equals(t.CreatedBy, User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You saved this transaction; another user must approve or reject it.");
        return t;
    }

    private async Task<TrsPostingRowDto> GetAsync(long id, CancellationToken ct)
    {
        var r = await (from t in db.Set<TrsTransaction>().AsNoTracking()
                       join a in db.Set<TrsBankAccount>() on t.AccountId equals a.AccountId
                       join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                       where t.TransactionId == id
                       select new { t, a.AccountNo, a.PurposeEn, b.BankNameEn }).FirstAsync(ct);
        return Row(r.t, r.BankNameEn, r.AccountNo, r.PurposeEn, await LawyerNamesAsync(ct));
    }

    private TrsPostingRowDto Row(TrsTransaction t, string bank, string accountNo, string? purpose, Dictionary<string, string> lawyers) =>
        new(t.TransactionId, t.TransactionNo, t.TypeCode, TypeName(t.TypeCode), t.AccountId, bank, accountNo,
            purpose, t.CurrencyCode, t.Amount, t.ValueDate, t.Reference, t.Note, t.StatusCode, t.CreatedBy, t.DecidedBy, t.RejectReason, t.GlTranSetId,
            false,
            t.LawyerCode is null ? null : lawyers.GetValueOrDefault(t.LawyerCode, t.LawyerCode), null, t.ReversalStatusCode, t.ReversalReason, t.ReversalRequestedBy,
            t.ReversedBy);

    /// <summary>
    /// History (18 Dec 2026): every transaction matching the filters, newest first (at most 2,000). Type, status, amount and dates are filtered in
    /// the database; the free text (number, reference, bank, account, lawyer) on the rows found.
    /// </summary>
    public async Task<IReadOnlyList<TrsPostingRowDto>> HistoryAsync(TrsPostingFilterDto f, CancellationToken ct)
    {
        var q = from t in db.Set<TrsTransaction>().AsNoTracking()
                join a in db.Set<TrsBankAccount>() on t.AccountId equals a.AccountId
                join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                select new { t, a.AccountNo, a.PurposeEn, b.BankNameEn };
        if (!string.IsNullOrWhiteSpace(f.TypeCode)) { var c = f.TypeCode.Trim().ToUpperInvariant(); q = q.Where(x => x.t.TypeCode == c); }
        if (!string.IsNullOrWhiteSpace(f.StatusCode)) { var c = f.StatusCode.Trim().ToUpperInvariant(); q = q.Where(x => x.t.StatusCode == c); }
        if (f.AmountFrom is { } af) q = q.Where(x => x.t.Amount >= af);
        if (f.AmountTo is { } at) q = q.Where(x => x.t.Amount <= at);
        if (f.DateFrom is { } df) q = q.Where(x => x.t.ValueDate >= df);
        if (f.DateTo is { } dt) q = q.Where(x => x.t.ValueDate <= dt);
        var rows = await q.OrderByDescending(x => x.t.TransactionId).Take(2000).ToListAsync(ct);
        var lawyers = await LawyerNamesAsync(ct);
        var list = rows.Select(r => Row(r.t, r.BankNameEn, r.AccountNo, r.PurposeEn, lawyers));
        var text = f.Q?.Trim();
        if (!string.IsNullOrEmpty(text))
            list = list.Where(r => new[] { r.TransactionNo, r.Reference, r.BankName, r.AccountNo, r.LawyerName, r.Note, r.GlTranSetId }
                .Any(x => x is not null && x.Contains(text, StringComparison.OrdinalIgnoreCase)));
        return [.. list];
    }

    // ---------------------------------------------------------------- Legal fees to lawyer (18 Dec 2026)

    private async Task<Dictionary<string, string>> LawyerNamesAsync(CancellationToken ct) =>
        await db.Set<ColLkpLawyer>().AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.NameEn, StringComparer.OrdinalIgnoreCase, ct);

    /// <summary>The legal fees of the lawyer's cases not yet paid to the lawyer, oldest first (tracked when asked, to mark them paid).</summary>
    private async Task<List<ColLegalFee>> UnpaidFeesAsync(string lawyerCode, bool track, CancellationToken ct)
    {
        var fees = track ? db.Set<ColLegalFee>() : db.Set<ColLegalFee>().AsNoTracking();
        return await (from f in fees
                      join c in db.Set<ColLegalCase>() on f.LegalCaseId equals c.LegalCaseId
                      where c.LawyerCode == lawyerCode && f.Amount > f.LawyerPaidAmount && f.ReversalStatusCode != "REVERSED"
                      orderby f.FeeDate, f.FeeId
                      select f).ToListAsync(ct);
    }

    /// <summary>Every lawyer with fees due to them: the fees left and the lawyer payments waiting for approval.</summary>
    private async Task<List<TrsLawyerDueDto>> LawyersAsync(CancellationToken ct)
    {
        var due = await (from f in db.Set<ColLegalFee>().AsNoTracking()
                         join c in db.Set<ColLegalCase>() on f.LegalCaseId equals c.LegalCaseId
                         where f.Amount > f.LawyerPaidAmount && f.ReversalStatusCode != "REVERSED"
                         group f by c.LawyerCode into g
                         select new { Code = g.Key, Due = g.Sum(x => x.Amount - x.LawyerPaidAmount) }).ToListAsync(ct);
        var waiting = await db.Set<TrsTransaction>().AsNoTracking().Where(x => x.TypeCode == LawyerPayment && x.StatusCode == Pending && x.LawyerCode != null)
            .GroupBy(x => x.LawyerCode!).Select(g => new { Code = g.Key, Amount = g.Sum(x => x.Amount) }).ToListAsync(ct);
        var names = await LawyerNamesAsync(ct);
        return [.. due.Where(d => d.Due > 0).OrderBy(d => names.GetValueOrDefault(d.Code, d.Code))
            .Select(d => new TrsLawyerDueDto(d.Code, names.GetValueOrDefault(d.Code, d.Code), d.Due,
                waiting.FirstOrDefault(w => string.Equals(w.Code, d.Code, StringComparison.OrdinalIgnoreCase))?.Amount ?? 0))];
    }

    /// <summary>The lawyer's fees not yet paid to them, oldest first, with the finance and the case number.</summary>
    public async Task<IReadOnlyList<TrsLawyerFeeDto>> LawyerFeesAsync(string lawyerCode, CancellationToken ct)
    {
        var code = (lawyerCode ?? "").Trim().ToUpperInvariant();
        return await (from f in db.Set<ColLegalFee>().AsNoTracking()
                      join c in db.Set<ColLegalCase>() on f.LegalCaseId equals c.LegalCaseId
                      join l in db.Set<LndLoan>() on f.LoanId equals l.LoanId
                      where c.LawyerCode == code && f.Amount > f.LawyerPaidAmount && f.ReversalStatusCode != "REVERSED"
                      orderby f.FeeDate, f.FeeId
                      select new TrsLawyerFeeDto(f.FeeId, f.FeeDate, f.FeeName, l.LoanNumber, c.CaseNumber, f.ChargedToCode, f.Amount, f.LawyerPaidAmount,
                          f.Amount - f.LawyerPaidAmount)).ToListAsync(ct);
    }

    /// <summary>A lawyer payment: a known lawyer, and not more than the lawyer's fees left less their other payments waiting for approval.</summary>
    private async Task<string?> CheckLawyerAsync(string typeCode, string? lawyerCode, decimal amount, long? self, CancellationToken ct)
    {
        if (typeCode != LawyerPayment) return null;
        var code = (lawyerCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) throw new BusinessRuleException("Choose the lawyer.");
        var name = (await LawyerNamesAsync(ct)).GetValueOrDefault(code) ?? throw new BusinessRuleException("Choose a lawyer from the list.");
        var due = (await UnpaidFeesAsync(code, false, ct)).Sum(f => f.Amount - f.LawyerPaidAmount);
        var waiting = await db.Set<TrsTransaction>().Where(x => x.TypeCode == LawyerPayment && x.StatusCode == Pending && x.LawyerCode == code && x.TransactionId != self)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var left = due - waiting;
        if (amount > left)
            throw new BusinessRuleException(waiting > 0
                ? $"{name} is due {due:#,0.00}, of which {waiting:#,0.00} is in payments waiting for approval: at most {Math.Max(0, left):#,0.00} can be paid."
                : $"{name} is due {due:#,0.00}: the payment cannot be more.");
        return code;
    }

    private async Task<List<TrsPostingAccountDto>> AccountsAsync(CancellationToken ct) =>
        await (from a in db.Set<TrsBankAccount>().AsNoTracking()
               join b in db.Set<TrsBank>() on a.BankId equals b.BankId
               where a.IsActive
               orderby b.BankNameEn, a.AccountNo
               select new TrsPostingAccountDto(a.AccountId, a.BankId, b.BankNameEn, a.AccountNo, a.PurposeEn, a.CurrencyCode, a.CurrentBalance, a.ErpAccountCode, null))
            .ToListAsync(ct);

    private async Task<Dictionary<string, string>> GlNamesAsync(IEnumerable<string> codes, CancellationToken ct)
    {
        var list = codes.Select(c => c.Trim()).Distinct().ToList();
        return (await db.Set<GlAccount>().AsNoTracking().Where(x => list.Contains(x.AccountCode)).Select(x => new { x.AccountCode, x.AccountNameEn }).ToListAsync(ct))
            .GroupBy(x => x.AccountCode).ToDictionary(g => g.Key, g => g.First().AccountNameEn);
    }

    /// <summary>
    /// Paying the insurer (16 Dec 2026): not more than 230803 holds, less the other insurer payments waiting for approval (on approval, this
    /// one is left out of them).
    /// </summary>
    private async Task CheckInsurerAsync(string typeCode, decimal amount, long? self, CancellationToken ct)
    {
        if (typeCode != InsurerPayment) return;
        var payable = await InsurancePayableAsync(ct);
        var waiting = await db.Set<TrsTransaction>().Where(x => x.TypeCode == InsurerPayment && x.StatusCode == Pending && x.TransactionId != self)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var left = payable - waiting;
        if (amount > left)
            throw new BusinessRuleException(waiting > 0
                ? $"Insurance payable (230803) is {payable:#,0.00}, of which {waiting:#,0.00} is in payments waiting for approval: at most {Math.Max(0, left):#,0.00} can be paid."
                : $"Insurance payable (230803) is {payable:#,0.00}: the payment cannot be more.");
    }

    private async Task EnsureGlAsync(string code, CancellationToken ct)
    {
        if (!await db.Set<GlAccount>().AnyAsync(x => x.AccountCode == code, ct))
            throw new BusinessRuleException($"GL account {code} was not found in the chart of accounts.");
    }

    internal static string TypeName(string code)
    {
        var i = Array.FindIndex(Types, x => x.Code == code);
        return i < 0 ? code : Types[i].Name;
    }

    private static string? Cut(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
