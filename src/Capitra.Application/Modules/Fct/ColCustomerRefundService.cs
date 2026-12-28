using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>One of our bank accounts the refund can be paid from.</summary>
public sealed record ColRefundPayFromDto(long AccountId, string Label);

/// <summary>A bank account of the customer: whether it can be paid now, and why not.</summary>
public sealed record ColRefundCustomerAccountDto(long BankAccountId, string Label, bool CanPay, string? WhyNot);

/// <summary>
/// What a refund needs: our accounts, the customer's accounts, and whether another user approves it. An individual (Ahmed, 25 Dec 2026) has no bank
/// accounts kept in CRM: the user types the customer's bank (from the banks list) and account number, kept with the refund as a record.
/// </summary>
public sealed record ColRefundOptionsDto(IReadOnlyList<ColRefundPayFromDto> PayFrom, IReadOnlyList<ColRefundCustomerAccountDto> CustomerAccounts, bool ApprovalNeeded,
    bool IsIndividual, IReadOnlyList<string> Banks);

/// <summary>A refund of the customer, waiting, refunded, rejected or recalled (25 Dec 2026).</summary>
public sealed record ColRefundRowDto(long ActionId, DateTime AskedAt, decimal Amount, string Sources, string PaidFrom, string PaidTo, string? Reason, string StatusCode,
    string AskedBy, string? DecidedBy, DateTime? DecidedAt, string? GlTranSetId);

/// <summary>Refund the customer: the payment sources and amounts, our account it is paid from, the customer's account, why, and the approver.</summary>
public sealed record ColRefundDto(long ClientId, IReadOnlyList<ColSourcePartDto>? Sources, long? PayFromAccountId, long? CustomerBankAccountId, string? Reason,
    string? PickedApprover = null, string? ToBankName = null, string? ToAccountNo = null);

/// <summary>
/// Refund the customer's credit balance (Ahmed, 25 Dec 2026): a transaction of Pay Customer Dues. The customer's money not used yet (their payment
/// sources, held in 230104 Customer Unallocated Receipts, a liability) is paid back to one of their verified bank accounts, from one of our accounts.
/// It waits for another user in the Inbox (COL_CUSTOMER_REFUND, Collection settings › Approvals, default Yes), the money held on the sources until
/// then. On approval the GL posts the action COL_CUSTOMER_REFUND (DR 230104 / CR our bank account; see setup-customer-refund-gl.sql), the sources'
/// money is used and the customer's account with us comes down. A rejection releases the hold.
/// </summary>
public sealed class ColCustomerRefundService(ICapitraDbContext db, BusinessDay businessDay, ProductActionPosting posting, IModuleSettings moduleSettings,
    IClock clock, ColPendingActions pending)
{
    public const string Approval = "COL_CUSTOMER_REFUND";

    private static string N(decimal v) => v.ToString("#,0.00", CultureInfo.InvariantCulture);

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    public async Task<ColRefundOptionsDto> OptionsAsync(long clientId, CancellationToken ct)
    {
        var payFrom = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                             join b in db.Set<TrsBank>().AsNoTracking() on a.BankId equals b.BankId
                             where a.IsActive && a.CurrencyCode == FctCollectionRepaymentService.CurrencyCode && a.AccountTypeCode != "ESCROW"
                                   && a.ErpAccountCode != null && a.ErpAccountCode != ""
                             orderby b.BankNameEn, a.AccountRef
                             select new ColRefundPayFromDto(a.AccountId, b.BankNameEn + " · " + a.AccountRef + " · " + a.AccountNo)).ToListAsync(ct);
        var waiting = await moduleSettings.BankAccountWaitingDaysAsync(ct);
        var now = clock.UtcNow;
        var accounts = (await db.Set<CrmClientBankAccount>().AsNoTracking().Where(x => x.ClientId == clientId && x.StatusCode != CrmClientBankAccount.Suspended)
                .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.BankName).ToListAsync(ct))
            .Select(a =>
            {
                var label = $"{a.BankName} · {a.Iban ?? a.AccountNumber ?? "—"} · {a.AccountHolderName}";
                string? why = a.StatusCode != CrmClientBankAccount.Verified ? "Not verified yet"
                    : a.ChangedAt.AddDays(waiting) > now ? $"Can be paid from {a.ChangedAt.AddDays(waiting).ToString("d MMM yyyy", CultureInfo.InvariantCulture)}" : null;
                return new ColRefundCustomerAccountDto(a.BankAccountId, label, why is null, why);
            }).ToList();
        var individual = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == clientId).Select(x => x.ClientType).FirstOrDefaultAsync(ct) is string t
            && string.Equals(t, "INDIVIDUAL", StringComparison.OrdinalIgnoreCase);
        var banks = individual
            ? await db.Set<TrsBank>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.BankNameEn)
                .Select(x => x.BankNameEn).ToListAsync(ct)
            : new List<string>();
        return new(payFrom, individual ? [] : accounts, await pending.IsNeededAsync(Approval, ct), individual, banks);
    }

    /// <summary>Where the money goes, as text: the customer's bank and account typed (an individual) or their CRM bank account's label.</summary>
    public static string? TypedTo(ColRefundDto d) =>
        string.IsNullOrWhiteSpace(d.ToBankName) ? null : $"{d.ToBankName.Trim()} · {d.ToAccountNo?.Trim()}";

    /// <summary>Checks the request; returns the sources' parts, our account's GL and the customer's account label.</summary>
    private async Task<(List<ColSourcePartDto> Parts, TrsBankAccount From, string To)> CheckAsync(ColRefundDto dto, CancellationToken ct)
    {
        var parts = (dto.Sources ?? []).Where(x => x.Amount is not null and not 0).ToList();
        if (parts.Count == 0) throw BusinessValidationException.For("sources", "Enter the amount to refund from at least one payment source.");
        if (parts.Any(x => x.Amount < 0)) throw BusinessValidationException.For("sources", "An amount cannot be negative.");
        if (parts.Select(x => x.RepaymentSourceId).Distinct().Count() != parts.Count) throw BusinessValidationException.For("sources", "A payment source is used twice.");
        if (string.IsNullOrWhiteSpace(dto.Reason)) throw BusinessValidationException.For("reason", "Write why the money is refunded.");
        var options = await OptionsAsync(dto.ClientId, ct);
        if (dto.PayFromAccountId is not long fromId || options.PayFrom.All(x => x.AccountId != fromId))
            throw BusinessValidationException.For("payFromAccountId", "Choose our bank account it is paid from.");
        string toLabel;
        if (options.IsIndividual)
        {
            if (string.IsNullOrWhiteSpace(dto.ToBankName) || !options.Banks.Contains(dto.ToBankName.Trim()))
                throw BusinessValidationException.For("toBankName", "Choose the customer's bank.");
            if (string.IsNullOrWhiteSpace(dto.ToAccountNo)) throw BusinessValidationException.For("toAccountNo", "Enter the customer's account number or IBAN.");
            if (dto.ToAccountNo.Trim().Length > 60) throw BusinessValidationException.For("toAccountNo", "The account number is too long.");
            toLabel = TypedTo(dto)!;
        }
        else
        {
            var to = options.CustomerAccounts.FirstOrDefault(x => x.BankAccountId == dto.CustomerBankAccountId)
                ?? throw BusinessValidationException.For("customerBankAccountId", "Choose the customer's bank account it is paid to.");
            if (!to.CanPay) throw BusinessValidationException.For("customerBankAccountId", $"This bank account cannot be paid: {to.WhyNot}.");
            toLabel = to.Label;
        }
        var from = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == fromId, ct);
        return (parts, from, toLabel);
    }

    /// <summary>Ask for the refund: it waits in the Inbox with the money held, or is paid at once when no approval is asked for.</summary>
    public async Task<string> RequestAsync(ColRefundDto dto, CancellationToken ct)
    {
        var (parts, from, to) = await CheckAsync(dto, ct);
        var total = parts.Sum(x => x.Amount!.Value);
        if (await pending.IsNeededAsync(Approval, ct))
            return await pending.WaitRefundAsync(dto, total, $"Refund {N(total)} to {to}", dto.PickedApprover, ct);
        // no approval asked for: paid at once, and kept in the refunds list as done by its maker
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var message = await PayAsync(dto, ct);
        db.Set<ColPendingAction>().Add(new ColPendingAction
        {
            TypeCode = Approval, KindCode = ColPendingActions.KindRefund, ClientId = dto.ClientId, Reference = $"Refund {N(total)}", Title = Cut($"Refund {N(total)} to {to}", 300),
            Amount = total, PayloadJson = JsonSerializer.Serialize(dto, Json), StatusCode = "DONE", DecidedAt = clock.UtcNow, ResultText = Cut(message, 1000),
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return message;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Where a refund goes, checked (our account, the customer's), without its sources: a finance's cancellation asks it before the money is back.</summary>
    public async Task<string> CheckToAsync(ColRefundDto dto, CancellationToken ct)
    {
        var (_, _, to) = await CheckAsync(dto, ct);
        return to;
    }

    /// <summary>
    /// A refund approved elsewhere (a finance's cancellation, 29 Dec 2026): paid at once and kept in the customer's refunds list as done.
    /// </summary>
    public async Task<string> PayDoneAsync(ColRefundDto dto, CancellationToken ct)
    {
        var (_, _, to) = await CheckAsync(dto, ct);
        var total = (dto.Sources ?? []).Sum(x => x.Amount ?? 0);
        var message = await PayAsync(dto, ct);
        db.Set<ColPendingAction>().Add(new ColPendingAction
        {
            TypeCode = Approval, KindCode = ColPendingActions.KindRefund, ClientId = dto.ClientId, Reference = $"Refund {N(total)}", Title = Cut($"Refund {N(total)} to {to}", 300),
            Amount = total, PayloadJson = JsonSerializer.Serialize(dto, Json), StatusCode = "DONE", DecidedAt = clock.UtcNow, ResultText = Cut(message, 1000),
        });
        await db.SaveChangesAsync(ct);
        return message;
    }

    /// <summary>The customer's refunds, newest first: waiting in the Inbox, refunded (with or without approval), rejected or recalled.</summary>
    public async Task<List<ColRefundRowDto>> RefundsAsync(long clientId, CancellationToken ct)
    {
        var actions = await db.Set<ColPendingAction>().AsNoTracking().Where(x => x.TypeCode == Approval && x.ClientId == clientId)
            .OrderByDescending(x => x.ActionId).Take(200).ToListAsync(ct);
        if (actions.Count == 0) return [];
        var options = await OptionsAsync(clientId, ct);
        var ids = new HashSet<long>();
        var dtos = actions.Select(a => JsonSerializer.Deserialize<ColRefundDto>(a.PayloadJson, Json)!).ToList();
        foreach (var d in dtos) foreach (var p in d.Sources ?? []) ids.Add(p.RepaymentSourceId);
        var numbers = await (from src in db.Set<ColRepaymentSource>().AsNoTracking()
                             join t in db.Set<ColRepaymentTransaction>().AsNoTracking() on src.RepaymentTxnId equals t.RepaymentTxnId
                             where ids.Contains(src.RepaymentSourceId)
                             select new { src.RepaymentSourceId, t.RepaymentNumber }).ToDictionaryAsync(x => x.RepaymentSourceId, x => x.RepaymentNumber, ct);
        return [.. actions.Select((a, i) =>
        {
            var d = dtos[i];
            var srcs = string.Join(", ", (d.Sources ?? []).Where(p => p.Amount is > 0)
                .Select(p => $"{numbers.GetValueOrDefault(p.RepaymentSourceId, p.RepaymentSourceId.ToString(CultureInfo.InvariantCulture))} {N(p.Amount!.Value)}"));
            var status = a.StatusCode switch
            {
                "PENDING" => "WAITING", "APPROVED" or "DONE" => "REFUNDED",
                _ => a.DecidedBy != null && string.Equals(a.DecidedBy, a.CreatedBy, StringComparison.OrdinalIgnoreCase) ? "RECALLED" : "REJECTED",
            };
            var at = a.ResultText?.IndexOf("GL Tran Set ID ", StringComparison.Ordinal) ?? -1;
            var gl = at < 0 ? null : a.ResultText![(at + 15)..].Split(' ')[0].TrimEnd('.');
            return new ColRefundRowDto(a.ActionId, a.CreatedAt, a.Amount ?? 0, srcs,
                options.PayFrom.FirstOrDefault(x => x.AccountId == d.PayFromAccountId)?.Label ?? "—",
                TypedTo(d) ?? options.CustomerAccounts.FirstOrDefault(x => x.BankAccountId == d.CustomerBankAccountId)?.Label ?? "—",
                d.Reason, status, a.CreatedBy, a.StatusCode == "DONE" ? a.CreatedBy : a.DecidedBy, a.DecidedAt, gl);
        })];
    }

    /// <summary>Pays the refund (approved, or no approval asked for): GL, the sources' money used, the customer's account with us down.</summary>
    /// <summary>A payment source's status after a refund: Refunded when all of it went back to the customer, else Partly or Fully used.</summary>
    public static string StatusAfter(decimal allocated, decimal refunded, decimal amount) =>
        allocated <= 0 ? "UNALLOCATED"
        : allocated < amount ? "PARTIALLY_ALLOCATED"
        : refunded >= allocated ? "REFUNDED" : "ALLOCATED";

    public async Task<string> PayAsync(ColRefundDto dto, CancellationToken ct)
    {
        var (parts, from, to) = await CheckAsync(dto, ct);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var used = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var p in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == p.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {p.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != dto.ClientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED")
                throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount;
            if (p.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {N(available)} available.");
            used.Add((source, txn, Money.Round(p.Amount!.Value)));
        }
        var total = used.Sum(x => x.Amount);
        var day = await businessDay.PostingDateAsync(ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == dto.ClientId).Select(x => x.ClientName).FirstAsync(ct);
        var sources = string.Join(", ", used.Select(u => u.Txn.RepaymentNumber));
        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.CustomerRefund,
                new ProductActionDocument(Approval, dto.ClientId.ToString(CultureInfo.InvariantCulture), Cut($"RFD-{dto.ClientId}-{day:yyyyMMdd}", 50), day,
                    FctCollectionRepaymentService.CurrencyCode, Cut($"Refund to {client}: {N(total)} from {sources}, paid to {to}", 240)),
                [(from.ErpAccountCode!.Trim(), code => code == "REFUND_AMOUNT" ? total : null)], ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was refunded: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        foreach (var (source, txn, amount) in used)
        {
            source.AllocatedAmount += amount;
            txn.AllocatedAmount += amount;
            // a refund is not a use (26 Dec 2026): kept apart, so screens show Used and Refunded separately
            source.RefundedAmount += amount;
            txn.RefundedAmount += amount;
            await ColCustomerAccountBook.MoveAsync(db, dto.ClientId, day, -amount, ColCustomerAccountBook.CustomerRefund, txn.RepaymentTxnId, txn.RepaymentNumber,
                Cut($"Refunded to {to} · {dto.Reason!.Trim()}", 240), ts, ct);
        }
        await db.SaveChangesAsync(ct);
        foreach (var txn in used.Select(u => u.Txn).Distinct())
        {
            var held = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == txn.RepaymentTxnId && x.StatusCode == "ACTIVE")
                .SumAsync(x => (decimal?)x.SourceAmount, ct) ?? 0;
            txn.StatusCode = StatusAfter(txn.AllocatedAmount, txn.RefundedAmount, held);
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return $"{N(total)} refunded to {to}. GL Tran Set ID {ts}.";
    }
}
