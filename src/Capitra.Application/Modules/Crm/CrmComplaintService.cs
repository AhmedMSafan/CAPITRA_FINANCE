using System.Security.Cryptography;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

/// <summary>
/// A complaint as the lists show it. DueState: WAITING_DOCS (no deadline yet), ON_TIME, DUE_SOON (3 days or less), OVERDUE, or DONE (answered);
/// IsLate: answered after its deadline.
/// </summary>
public sealed record CrmComplaintRowDto(long ComplaintId, string ComplaintNumber, long ClientId, string ClientNumber, string ClientName, long? LoanId,
    string? LoanNumber, string ChannelCode, string CategoryCode, DateOnly ReceivedDate, DateOnly? DocumentsCompleteDate, DateOnly? DueDate, string StatusCode,
    string? AssignedTo, bool IsEscalatedToFra, string? ResultCode, DateOnly? ReplyDate, DateOnly? ClosedDate, string DueState, int? DaysLeft, bool IsLate,
    string Description);

public sealed record CrmComplaintEventDto(long ComplaintEventId, string EventCode, string? Notes, string? FileName, string? MimeType, string CreatedBy, DateTime CreatedAt);

/// <summary>One complaint with its reply and what happened on it (newest first).</summary>
public sealed record CrmComplaintDto(CrmComplaintRowDto Row, string? FraReference, string? ReplyText, string? ReplyChannelCode,
    IReadOnlyList<CrmComplaintEventDto> Events);

/// <summary>The Complaints screen: the complaints and the tiles' counts.</summary>
public sealed record CrmComplaintListDto(IReadOnlyList<CrmComplaintRowDto> Rows, int DecideDays, int Open, int DueSoon, int Overdue, int WaitingDocs,
    int Answered, int Closed);

public sealed record CrmComplaintFinanceDto(long LoanId, string LoanNumber, string StatusCode);

/// <summary>Customer 360's Complaints tab: the customer's complaints and finances (a complaint can name one).</summary>
public sealed record CrmClientComplaintsDto(IReadOnlyList<CrmComplaintRowDto> Rows, IReadOnlyList<CrmComplaintFinanceDto> Finances, int DecideDays);

/// <summary>A new complaint. DocumentsComplete: the deadline starts on the day it was received.</summary>
public sealed record CrmComplaintNewDto(string? ChannelCode, string? CategoryCode, DateOnly ReceivedDate, long? LoanId, string? Description,
    bool DocumentsComplete, string? FraReference);

/// <summary>
/// What is done on a complaint. Action TAKE (the user takes it), NOTE (a note or document), DOCS_COMPLETE (the deadline starts), FRA (escalated to
/// the FRA, with its reference), ANSWER (the result and the reply sent to the customer) or CLOSE.
/// </summary>
public sealed record CrmComplaintActionDto(string? Action, string? Notes, DateOnly? DocumentsCompleteDate, string? FraReference, string? ResultCode,
    string? ReplyText, string? ReplyChannelCode, DateOnly? ReplyDate);

/// <summary>
/// Customer complaints (Ahmed, 28 Dec 2026; RFP 4.I.2; FRA Decision 204/2020: a complaints unit, the ways to complain, a decision within two weeks of
/// the complaint having its documents). Recorded on the customer (CRM.EDIT), no approval: no money moves here. Nothing is deleted; each step is an event.
/// </summary>
public sealed class CrmComplaintService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, IModuleSettings settings)
{
    public const long MaxFileBytes = 20 * 1024 * 1024;
    public const int DueSoonDays = 3;

    public static class St
    {
        public const string Open = "OPEN";
        public const string InProgress = "IN_PROGRESS";
        public const string Answered = "ANSWERED";
        public const string Closed = "CLOSED";
    }

    public static readonly string[] Channels = ["BRANCH", "PHONE", "EMAIL", "WEBSITE", "WHATSAPP", "FRA"];
    public static readonly string[] Categories = ["COLLECTION", "FEES", "STATEMENT", "CONTRACT", "DATA_PRIVACY", "GOODS_SUPPLIER", "OTHER"];
    public static readonly string[] Results = ["UPHELD", "PARTLY_UPHELD", "NOT_UPHELD"];
    private static readonly string[] ReplyChannels = ["BRANCH", "PHONE", "EMAIL", "WHATSAPP", "LETTER"];

    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "image/tiff",
        "application/msword", "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.ms-excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "text/plain",
    };

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private DateOnly Today => LndLoanService.CairoToday(clock);

    /// <summary>The Complaints screen: open ones (answered and closed too when all is true), the deadline first.</summary>
    public async Task<CrmComplaintListDto> ListAsync(bool all, CancellationToken ct)
    {
        var rows = await RowsAsync(db.Set<CrmComplaint>().AsNoTracking(), ct);
        var shown = rows.Where(r => all || r.StatusCode is St.Open or St.InProgress).ToList();
        return new(shown, await DaysAsync(ct), rows.Count(r => r.StatusCode is St.Open or St.InProgress), rows.Count(r => r.DueState == "DUE_SOON"),
            rows.Count(r => r.DueState == "OVERDUE"), rows.Count(r => r.DueState == "WAITING_DOCS"), rows.Count(r => r.StatusCode == St.Answered),
            rows.Count(r => r.StatusCode == St.Closed));
    }

    public async Task<CrmClientComplaintsDto> ClientAsync(long clientId, CancellationToken ct)
    {
        var rows = await RowsAsync(db.Set<CrmComplaint>().AsNoTracking().Where(x => x.ClientId == clientId), ct);
        var finances = await db.Set<LndLoan>().AsNoTracking().Where(x => x.ClientId == clientId).OrderByDescending(x => x.LoanId)
            .Select(x => new CrmComplaintFinanceDto(x.LoanId, x.LoanNumber, x.StatusCode)).ToListAsync(ct);
        return new(rows, finances, await DaysAsync(ct));
    }

    public async Task<CrmComplaintDto> GetAsync(long complaintId, CancellationToken ct)
    {
        var c = await db.Set<CrmComplaint>().AsNoTracking().FirstOrDefaultAsync(x => x.ComplaintId == complaintId, ct)
            ?? throw new NotFoundException($"Complaint {complaintId} was not found.");
        var row = (await RowsAsync(db.Set<CrmComplaint>().AsNoTracking().Where(x => x.ComplaintId == complaintId), ct))[0];
        var events = await db.Set<CrmComplaintEvent>().AsNoTracking().Where(x => x.ComplaintId == complaintId).OrderByDescending(x => x.ComplaintEventId)
            .Select(x => new CrmComplaintEventDto(x.ComplaintEventId, x.EventCode, x.Notes, x.FileName, x.MimeType, x.CreatedBy, x.CreatedAt)).ToListAsync(ct);
        return new(row, c.FraReference, c.ReplyText, c.ReplyChannelCode, events);
    }

    public async Task<long> CreateAsync(long clientId, CrmComplaintNewDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        if (!await db.Set<CrmClient>().AnyAsync(x => x.ClientId == clientId, ct)) throw new NotFoundException($"Customer {clientId} was not found.");
        var channel = Code(dto.ChannelCode);
        var category = Code(dto.CategoryCode);
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        if (!Channels.Contains(channel)) Err("channelCode", "Choose how the complaint came.");
        if (!Categories.Contains(category)) Err("categoryCode", "Choose what the complaint is about.");
        if (dto.ReceivedDate > Today) Err("receivedDate", "The date cannot be in the future.");
        if (string.IsNullOrWhiteSpace(dto.Description)) Err("description", "Write what the customer complains about.");
        if (channel == "FRA" && string.IsNullOrWhiteSpace(dto.FraReference)) Err("fraReference", "Enter the FRA's reference.");
        string? loanNumber = null;
        if (dto.LoanId is long loanId)
        {
            loanNumber = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == loanId && x.ClientId == clientId).Select(x => x.LoanNumber).FirstOrDefaultAsync(ct);
            if (loanNumber is null) Err("loanId", "The finance was not found on this customer.");
        }
        FileProblem(mimeType, content, Err);
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        var c = new CrmComplaint
        {
            ComplaintNumber = Guid.NewGuid().ToString("N")[..30], ClientId = clientId, LoanId = dto.LoanId, LoanNumber = loanNumber, ChannelCode = channel,
            CategoryCode = category, ReceivedDate = dto.ReceivedDate, Description = Cut(dto.Description!.Trim(), 4000), StatusCode = St.Open,
            IsEscalatedToFra = channel == "FRA", FraReference = Blank(dto.FraReference, 100),
        };
        if (dto.DocumentsComplete) await StartAsync(c, dto.ReceivedDate, ct);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        db.Add(c);
        await db.SaveChangesAsync(ct);
        c.ComplaintNumber = $"CMP-{dto.ReceivedDate.Year}-{c.ComplaintId:D6}";
        Event(c.ComplaintId, "RECEIVED", $"Received by {Label(channel)}" + (c.DueDate is { } due ? $"; to be decided by {due:dd MMM yyyy}." : "; waiting for documents."),
            fileName, mimeType, content);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return c.ComplaintId;
    }

    public async Task ActAsync(long complaintId, CrmComplaintActionDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        var c = await db.Set<CrmComplaint>().FirstOrDefaultAsync(x => x.ComplaintId == complaintId, ct)
            ?? throw new NotFoundException($"Complaint {complaintId} was not found.");
        var action = Code(dto.Action);
        var notes = Blank(dto.Notes, 4000);
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        if (c.StatusCode == St.Closed) throw new BusinessRuleException("The complaint is closed.");
        FileProblem(mimeType, content, Err);
        var text = "";
        switch (action)
        {
            case "TAKE":
                if (c.StatusCode != St.Open && c.AssignedTo == User) throw new BusinessRuleException("You have this complaint already.");
                if (c.StatusCode == St.Answered) throw new BusinessRuleException("The complaint is answered.");
                text = c.AssignedTo is null ? $"Taken by {User}." : $"Taken by {User} from {c.AssignedTo}.";
                c.AssignedTo = User;
                c.StatusCode = St.InProgress;
                break;
            case "NOTE":
                if (notes is null && content is not { Length: > 0 }) Err("notes", "Write a note or attach a document.");
                text = "Note";
                break;
            case "DOCS_COMPLETE":
                if (c.DocumentsCompleteDate is not null) throw new BusinessRuleException("The documents are complete already.");
                if (dto.DocumentsCompleteDate is not { } done) { Err("documentsCompleteDate", "Enter the day the documents were complete."); done = Today; }
                if (done > Today || done < c.ReceivedDate) Err("documentsCompleteDate", "Enter a day from the day it was received up to today.");
                if (errors.Count > 0) break;
                await StartAsync(c, done, ct);
                text = $"Documents complete on {done:dd MMM yyyy}; to be decided by {c.DueDate:dd MMM yyyy}.";
                break;
            case "FRA":
                if (string.IsNullOrWhiteSpace(dto.FraReference)) Err("fraReference", "Enter the FRA's reference.");
                c.IsEscalatedToFra = true;
                c.FraReference = Blank(dto.FraReference, 100);
                text = $"Escalated to the FRA, reference {c.FraReference}.";
                break;
            case "ANSWER":
                if (c.StatusCode == St.Answered) throw new BusinessRuleException("The complaint is answered already.");
                var result = Code(dto.ResultCode);
                var channel = Code(dto.ReplyChannelCode);
                if (!Results.Contains(result)) Err("resultCode", "Choose the result.");
                if (string.IsNullOrWhiteSpace(dto.ReplyText)) Err("replyText", "Write the reply sent to the customer.");
                if (!ReplyChannels.Contains(channel)) Err("replyChannelCode", "Choose how the reply was sent.");
                if (dto.ReplyDate is not { } on || on > Today || on < c.ReceivedDate) Err("replyDate", "Enter the day the reply was sent, up to today.");
                if (errors.Count > 0) break;
                c.ResultCode = result;
                c.ReplyText = Cut(dto.ReplyText!.Trim(), 4000);
                c.ReplyChannelCode = channel;
                c.ReplyDate = dto.ReplyDate;
                c.StatusCode = St.Answered;
                c.AssignedTo ??= User;
                text = $"Answered: {Label(result)}, sent by {Label(channel)} on {dto.ReplyDate:dd MMM yyyy}"
                    + (c.DueDate is { } due && dto.ReplyDate > due ? $", after the deadline of {due:dd MMM yyyy}." : ".");
                break;
            case "CLOSE":
                if (c.StatusCode != St.Answered) throw new BusinessRuleException("Answer the complaint before closing it.");
                c.StatusCode = St.Closed;
                c.ClosedDate = Today;
                text = "Closed.";
                break;
            default:
                throw BusinessValidationException.For("action", "Choose what to do.");
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        Event(c.ComplaintId, action, action == "NOTE" ? notes : notes is null ? text : $"{text} {notes}", fileName, mimeType, content);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CrmCfDocumentFile> FileAsync(long complaintEventId, CancellationToken ct)
    {
        var f = await db.Set<CrmComplaintEvent>().AsNoTracking().Where(x => x.ComplaintEventId == complaintEventId && x.FileBlob != null)
            .Select(x => new CrmCfDocumentFile(x.FileName!, x.MimeType!, x.Sha256Hash!, x.FileBlob!)).FirstOrDefaultAsync(ct);
        return f ?? throw new NotFoundException("The document was not found.");
    }

    private async Task StartAsync(CrmComplaint c, DateOnly complete, CancellationToken ct)
    {
        c.DocumentsCompleteDate = complete;
        c.DueDate = complete.AddDays(await DaysAsync(ct));
    }

    private async Task<int> DaysAsync(CancellationToken ct) => await settings.IntAsync(ModuleSettingCatalog.Codes.CrmComplaintDecideDays, ct);

    private void Event(long complaintId, string code, string? notes, string? fileName, string? mimeType, byte[]? content)
    {
        var hasFile = content is { Length: > 0 };
        db.Add(new CrmComplaintEvent
        {
            ComplaintId = complaintId, EventCode = code, Notes = notes is null ? null : Cut(notes, 4000),
            FileName = hasFile ? Cut(Path.GetFileName((fileName ?? "document").Trim()), 260) : null,
            MimeType = hasFile ? mimeType!.Trim().ToLowerInvariant() : null, FileSizeBytes = hasFile ? content!.Length : null,
            Sha256Hash = hasFile ? Convert.ToHexStringLower(SHA256.HashData(content!)) : null, FileBlob = hasFile ? content : null,
        });
    }

    private static void FileProblem(string? mimeType, byte[]? content, Action<string, string> err)
    {
        if (content is not { Length: > 0 }) return;
        if (content.Length > MaxFileBytes) err("file", "The file is larger than 20 MB.");
        else if (!Mimes.Contains((mimeType ?? "").Trim())) err("file", "Attach a PDF, image, Word, Excel or text file.");
    }

    private async Task<List<CrmComplaintRowDto>> RowsAsync(IQueryable<CrmComplaint> q, CancellationToken ct)
    {
        var today = Today;
        var rows = await (from c in q
                          join cl in db.Set<CrmClient>().AsNoTracking() on c.ClientId equals cl.ClientId
                          select new { c, cl.ClientNumber, cl.ClientName }).ToListAsync(ct);
        return [.. rows.Select(x =>
        {
            var c = x.c;
            var done = c.StatusCode is St.Answered or St.Closed;
            int? left = c.DueDate is { } due && !done ? due.DayNumber - today.DayNumber : null;
            var state = done ? "DONE" : left is null ? "WAITING_DOCS" : left < 0 ? "OVERDUE" : left <= DueSoonDays ? "DUE_SOON" : "ON_TIME";
            return new CrmComplaintRowDto(c.ComplaintId, c.ComplaintNumber, c.ClientId, x.ClientNumber, x.ClientName, c.LoanId, c.LoanNumber, c.ChannelCode,
                c.CategoryCode, c.ReceivedDate, c.DocumentsCompleteDate, c.DueDate, c.StatusCode, c.AssignedTo, c.IsEscalatedToFra, c.ResultCode, c.ReplyDate,
                c.ClosedDate, state, left, done && c.DueDate is { } d && c.ReplyDate > d, c.Description);
        }).OrderBy(r => r.DueState switch { "OVERDUE" => 0, "DUE_SOON" => 1, "ON_TIME" => 2, "WAITING_DOCS" => 3, _ => 4 })
            .ThenBy(r => r.DueDate ?? DateOnly.MaxValue).ThenByDescending(r => r.ComplaintId)];
    }

    private static string Label(string code) => code switch
    {
        "BRANCH" => "branch", "PHONE" => "phone", "EMAIL" => "email", "WEBSITE" => "website", "WHATSAPP" => "WhatsApp", "FRA" => "the FRA", "LETTER" => "letter",
        "UPHELD" => "upheld", "PARTLY_UPHELD" => "partly upheld", "NOT_UPHELD" => "not upheld", _ => code,
    };

    private static string Code(string? s) => (s ?? "").Trim().ToUpperInvariant();

    private static string? Blank(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : Cut(s.Trim(), max);

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;
}
