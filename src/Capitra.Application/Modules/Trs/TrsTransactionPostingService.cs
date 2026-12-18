using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>A built-in transaction type: its name and the GL account on the other side of the current account.</summary>
public sealed record TrsPostingTypeDto(string Code, string Name, string GlCode, string? GlName, bool IsMoneyIn);

/// <summary>One of our active current accounts, with its description (purpose), balance and GL account.</summary>
public sealed record TrsPostingAccountDto(long AccountId, long BankId, string BankName, string AccountNo, string? Purpose, string CurrencyCode, decimal Balance,
    string? GlCode, string? GlName);

public sealed record TrsPostingOptionsDto(DateOnly BusinessDate, IReadOnlyList<TrsPostingTypeDto> Types, IReadOnlyList<TrsPostingAccountDto> Accounts,
    decimal InsurancePayable = 0);

public sealed record TrsPostingRowDto(long TransactionId, string TransactionNo, string TypeCode, string TypeName, long AccountId, string BankName, string AccountNo,
    string? Purpose, string CurrencyCode, decimal Amount, DateOnly ValueDate, string Reference, string? Note, string StatusCode, string CreatedBy,
    string? DecidedBy, string? RejectReason, string? GlTranSetId, bool CanDecide);

public sealed record TrsPostingSaveDto(string TypeCode, long AccountId, decimal Amount, string? Reference, string? Note);

public sealed record TrsPostingRejectDto(string? Reason);

/// <summary>
/// Treasury › Transaction Posting (agreed with Ahmed, 13 Dec 2026, trstx-preview; was the Transactions module until 18 Dec 2026): built-in transaction types with fixed GL entries, like T24's Funds
/// Transfer. One user saves (PENDING_APPROVAL); another user approves (posts the GL and moves the current account's own balance) or
/// rejects with a reason. First type: Capital increase, Dr the current account's GL / Cr 310101 Share Capital.
/// </summary>
public sealed class TrsTransactionPostingService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay,
    GlTranSetIds tranSetIds, GlPostingApi gl)
{
    public const string CapitalIncrease = "CAPITAL_INCREASE";
    public const string InsurerPayment = "INSURER_PAYMENT";
    private const string InsurancePayableGl = "230803";
    private const string Pending = "PENDING_APPROVAL";

    /// <summary>The built-in types: code, name, the GL account on the other side, money into the current account or out of it.</summary>
    private static readonly (string Code, string Name, string GlCode, bool IsMoneyIn)[] Types =
    [
        (CapitalIncrease, "Capital increase", "310101", true),
        // the insurance premiums collected from customers, paid to the insurer (16 Dec 2026): Dr 230803 Insurance payable / Cr the current account
        (InsurerPayment, "Insurance premium to insurer", InsurancePayableGl, false),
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
            [.. accounts.Select(a => a with { GlName = a.GlCode is null ? null : names.GetValueOrDefault(a.GlCode) })], await InsurancePayableAsync(ct));
    }

    public async Task<IReadOnlyList<TrsPostingRowDto>> ListAsync(CancellationToken ct)
    {
        var rows = await (from t in db.Set<TrsTransaction>().AsNoTracking()
                          join a in db.Set<TrsBankAccount>() on t.AccountId equals a.AccountId
                          join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                          orderby t.TransactionId descending
                          select new { t, a.AccountNo, a.PurposeEn, b.BankNameEn }).Take(500).ToListAsync(ct);
        return [.. rows.Select(r => Row(r.t, r.BankNameEn, r.AccountNo, r.PurposeEn))];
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
        if (reference.Length == 0) throw new BusinessRuleException(type.Code == InsurerPayment ? "Enter the reference: the insurer's invoice or statement number." : "Enter the reference (for example the board resolution).");
        await CheckInsurerAsync(type.Code, dto.Amount, null, ct);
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
            Reference = Cut(reference, 100)!, Note = Cut(dto.Note?.Trim() is { Length: > 0 } n ? n : null, 500), StatusCode = Pending,
        };
        db.Set<TrsTransaction>().Add(t);
        await db.SaveChangesAsync(ct);
        return await GetAsync(t.TransactionId, ct);
    }

    /// <summary>Another user approves: the GL entry is posted and the current account's own balance moves, in one database transaction.</summary>
    public async Task<TrsPostingRowDto> ApproveAsync(long id, CancellationToken ct)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var t = await PendingAsync(id, ct);
        var type = Types.First(x => x.Code == t.TypeCode);
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == t.AccountId, ct);
        if (!account.IsActive) throw new BusinessRuleException("The current account is no longer active.");
        if (string.IsNullOrWhiteSpace(account.ErpAccountCode)) throw new BusinessRuleException("The current account has no GL account. Set it in Treasury › Banks.");
        await EnsureGlAsync(type.GlCode, ct);
        await CheckInsurerAsync(type.Code, t.Amount, t.TransactionId, ct);
        var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == account.BankId).Select(x => x.BankNameEn).FirstAsync(ct);

        var date = await businessDay.PostingDateAsync(ct);
        var text = $"{type.Name} {t.TransactionNo} - {bank} {account.AccountNo} - {t.Reference}";
        var (dr, cr) = type.IsMoneyIn ? (account.ErpAccountCode.Trim(), type.GlCode) : (type.GlCode, account.ErpAccountCode.Trim());
        var ts = await TrsGl.PostAsync(tranSetIds, gl, "TRS_" + type.Code, date, t.CurrencyCode, $"{type.Name} - {t.TransactionNo}", text,
            [new TrsGlJournal($"{t.TransactionNo} - {type.Name}", text, "TRS_TRANSACTION", t.TransactionId.ToString(CultureInfo.InvariantCulture), t.TransactionNo,
                [new TrsGlLine(dr, t.Amount, 0, text), new TrsGlLine(cr, 0, t.Amount, text)])], "posted", ct);
        await TrsAccountBook.MoveAsync(db, account.AccountId, date, type.IsMoneyIn ? t.Amount : -t.Amount, "TRS_" + type.Code, t.TransactionNo,
            $"{type.Name} - {t.Reference}", ts, ct);

        t.StatusCode = "POSTED";
        t.ValueDate = date;
        t.DecidedBy = User;
        t.DecidedAt = clock.UtcNow;
        t.GlTranSetId = ts;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<TrsPostingRowDto> RejectAsync(long id, TrsPostingRejectDto dto, CancellationToken ct)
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

    private async Task<TrsTransaction> PendingAsync(long id, CancellationToken ct)
    {
        var t = await db.Set<TrsTransaction>().FirstOrDefaultAsync(x => x.TransactionId == id, ct)
            ?? throw new NotFoundException($"Transaction {id} was not found.");
        if (t.StatusCode != Pending) throw new BusinessRuleException($"Transaction {t.TransactionNo} is already {t.StatusCode.ToLowerInvariant()}.");
        if (string.Equals(t.CreatedBy, User, StringComparison.OrdinalIgnoreCase))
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
        return Row(r.t, r.BankNameEn, r.AccountNo, r.PurposeEn);
    }

    private TrsPostingRowDto Row(TrsTransaction t, string bank, string accountNo, string? purpose) =>
        new(t.TransactionId, t.TransactionNo, t.TypeCode, TypeName(t.TypeCode), t.AccountId, bank, accountNo,
            purpose, t.CurrencyCode, t.Amount, t.ValueDate, t.Reference, t.Note, t.StatusCode, t.CreatedBy, t.DecidedBy, t.RejectReason, t.GlTranSetId,
            t.StatusCode == Pending && !string.Equals(t.CreatedBy, User, StringComparison.OrdinalIgnoreCase));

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

    private static string TypeName(string code)
    {
        var i = Array.FindIndex(Types, x => x.Code == code);
        return i < 0 ? code : Types[i].Name;
    }

    private static string? Cut(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
