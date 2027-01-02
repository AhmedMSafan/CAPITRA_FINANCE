using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The portfolio's figures once its accounts are loaded.</summary>
public sealed record MtgImportKpisDto(int Accounts, int Investors, int Units, decimal ContractValue, decimal Paid, decimal Outstanding, decimal Arrears);

/// <summary>The Load portfolio data screen: the portfolio, its Loading Excel Data task and the last validation.</summary>
public sealed record MtgImportScreenDto(long PortfolioId, long DeveloperId, string PortfolioNo, string Developer, string Project, string ProjectCode,
    string StatusCode, string StatusName, bool WorkflowStarted, long? TaskId, bool CanImport, bool Approves, string? LastStatus, string? LastFile,
    MtgImportKpisDto Kpis);

/// <summary>One row of the workbook as the validation found it.</summary>
public sealed record MtgImportRowDto(string Sheet, int Row, string? Code, string? Name, bool Valid, string Message);

/// <summary>The rows of one worksheet: total, valid, errors.</summary>
public sealed record MtgImportSheetDto(string Sheet, int Total, int Valid, int Errors);

/// <summary>The result of validating a workbook: VALIDATED (every row valid) or ERROR.</summary>
public sealed record MtgImportValidationDto(string Status, int Total, int Valid, int Errors, IReadOnlyList<MtgImportSheetDto> Sheets, IReadOnlyList<MtgImportRowDto> Rows);

/// <summary>The result of an import: the accounts added and the next open task.</summary>
public sealed record MtgImportResultDto(int Imported, long? NextTaskId);

/// <summary>
/// Load portfolio data (Ahmed, 1 Jan 2027), CAPITRA's own screen in place of FINOVA's page 208: the seller workbook (tabs INVESTORS, UNITS and
/// ACCOUNTS) is validated, then imported. Importing adds the new investors and units, adds every account as Selected, recalculates the portfolio's
/// totals and completes the Loading Excel Data task. The workbook is sent again at import and validated again, so nothing is kept in between.
/// </summary>
public sealed class MtgPortfolioImportService(ICapitraDbContext db, IWorkbookReader workbooks, MtgWorkflowSteps steps, ICurrentUser user, IClock clock)
{
    public const string Validated = "VALIDATED";
    public const string Error = "ERROR";
    public const string Imported = "IMPORTED";
    private const string StepCode = "LOAD_DATA";

    public async Task<MtgImportScreenDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new
            {
                x.PortfolioId, x.DeveloperId, x.PortfolioNo, x.PortfolioStatusCode, x.WorkflowInstanceId, x.WorkflowTaskId,
                Developer = db.Set<MtgDeveloper>().Where(d => d.DeveloperId == x.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefault(),
                Project = db.Set<MtgProject>().Where(j => j.ProjectId == x.ProjectId).Select(j => new { Name = j.ProjectNameEn ?? j.ProjectNameAr, j.ProjectCode }).FirstOrDefault(),
                Status = db.Set<MtgLkpPortfolioStatus>().Where(s => s.StatusCode == x.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        var staging = p.WorkflowInstanceId is null ? null
            : await db.Set<MtgPurchasedPortfolioImport>().AsNoTracking().Where(s => s.PortfolioId == portfolioId && s.WfInstanceId == p.WorkflowInstanceId)
                .Select(s => new { s.ValidationStatus, s.FileName }).FirstOrDefaultAsync(ct);
        var task = p.WorkflowInstanceId is null ? null : await steps.OpenTaskAsync(portfolioId, StepCode, p.WorkflowTaskId, ct, page: 208);
        IReadOnlyList<string> actions = task is null ? [] : await steps.MyActionsAsync(task.TaskId, ct);
        var approves = !actions.Contains("COMPLETE") && actions.Contains("APPROVE");
        return new(p.PortfolioId, p.DeveloperId, p.PortfolioNo, p.Developer ?? string.Empty, p.Project?.Name ?? string.Empty, p.Project?.ProjectCode ?? string.Empty,
            p.PortfolioStatusCode, p.Status ?? p.PortfolioStatusCode, p.WorkflowInstanceId is not null, task?.TaskId,
            actions.Contains("COMPLETE") || actions.Contains("APPROVE"), approves, staging?.ValidationStatus, staging?.FileName, await KpisAsync(portfolioId, ct));
    }

    /// <summary>Validates the workbook and keeps the result on the portfolio (the last validation).</summary>
    public async Task<MtgImportValidationDto> ValidateAsync(long portfolioId, string fileName, Stream content, CancellationToken ct)
    {
        var (portfolio, instanceId) = await StartedAsync(portfolioId, ct);
        var result = await CheckAsync(portfolio, Read(content), ct);
        var staging = await db.Set<MtgPurchasedPortfolioImport>().FirstOrDefaultAsync(s => s.PortfolioId == portfolioId && s.WfInstanceId == instanceId, ct);
        if (staging is null)
        {
            staging = new MtgPurchasedPortfolioImport { PortfolioId = portfolioId, WfInstanceId = instanceId };
            db.Set<MtgPurchasedPortfolioImport>().Add(staging);
        }

        staging.FileName = fileName;
        staging.ValidationStatus = result.Status;
        staging.ValidationJson = JsonSerializer.Serialize(new { status = result.Status, totalRows = result.Total, validCount = result.Valid, errorCount = result.Errors });
        staging.TotalRows = result.Total;
        staging.ValidCount = result.Valid;
        staging.ErrorCount = result.Errors;
        await db.SaveChangesAsync(ct);
        return result;
    }

    /// <summary>Validates the workbook again and, when every row is valid, imports it and completes the Loading Excel Data task.</summary>
    public async Task<MtgImportResultDto> ImportAsync(long portfolioId, Stream content, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var (portfolio, instanceId) = await StartedAsync(portfolioId, ct);
        var task = await steps.OpenTaskAsync(portfolioId, StepCode, portfolio.WorkflowTaskId, ct, page: 208)
            ?? throw new BusinessRuleException("The Loading Excel Data step of this portfolio is not open.");
        var actions = await steps.MyActionsAsync(task.TaskId, ct);
        if (!actions.Contains("COMPLETE") && !actions.Contains("APPROVE"))
            throw new BusinessRuleException("The Loading Excel Data task is not in your inbox.");
        var sheets = Read(content);
        var check = await CheckAsync(portfolio, sheets, ct);
        if (check.Status != Validated)
            throw new BusinessRuleException($"The workbook has {check.Errors} row(s) with errors. Validate it and fix them first.");

        var projectId = portfolio.ProjectId;
#pragma warning disable CA1862 // upper(code) = :code runs in the database
        foreach (var row in sheets.Investors)
        {
            var code = Upper(row[2])!;
            if (await db.Set<MtgInvestor>().AnyAsync(i => i.InvestorCode.ToUpper() == code, ct)) continue;
            db.Set<MtgInvestor>().Add(new MtgInvestor
            {
                InvestorCode = code,
                FullNameAr = Trim(row[3]) ?? throw new BusinessRuleException($"INVESTORS row {row.RowNumber}: FULL_NAME_AR is required."),
                FullNameEn = Trim(row[4]),
                NationalId = Trim(row[5]),
                DateOfBirthDate = D(row[6]),
                PhoneNo = Trim(row[7]),
                EmailAddress = Trim(row[8]),
                AddressText = Trim(row[9]),
                EmployerName = Trim(row[10]),
                DeclaredIncome = N(row[11]),
                IsActive = (Trim(row[12]) ?? "Y") == "Y",
            });
            await db.SaveChangesAsync(ct);
        }

        foreach (var row in sheets.Units)
        {
            var code = Upper(row[2])!;
            if (await db.Set<MtgProjectUnit>().AnyAsync(u => u.ProjectId == projectId && u.UnitCode.ToUpper() == code, ct)) continue;
            db.Set<MtgProjectUnit>().Add(new MtgProjectUnit
            {
                ProjectId = projectId,
                UnitCode = code,
                UnitTypeCode = Trim(row[3]),
                BuildingNo = Trim(row[4]),
                FloorNo = Trim(row[5]),
                UnitNo = Trim(row[6]),
                AreaSqm = N(row[7]),
                ContractValue = N(row[8]),
                CurrentMarketValue = N(row[9]),
                LicenseStatus = Trim(row[10]),
                IsActive = (Trim(row[11]) ?? "Y") == "Y",
            });
            await db.SaveChangesAsync(ct);
        }

        var imported = 0;
        foreach (var row in sheets.Accounts)
        {
            string invCode = Upper(row[3])!, unitCode = Upper(row[4])!;
            var invId = await db.Set<MtgInvestor>().Where(i => i.InvestorCode.ToUpper() == invCode).Select(i => i.InvestorId).FirstAsync(ct);
            var unitId = await db.Set<MtgProjectUnit>().Where(u => u.ProjectId == projectId && u.UnitCode.ToUpper() == unitCode).Select(u => u.UnitId).FirstAsync(ct);
            if (await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId && a.InvestorId == invId && a.UnitId == unitId, ct)) continue;
            string Required(int i, string column) => Trim(row[i]) is null
                ? throw new BusinessRuleException($"ACCOUNTS row {row.RowNumber}: {column} is required.") : row[i]!;
            db.Set<MtgPurchasedPortfolioAccount>().Add(new MtgPurchasedPortfolioAccount
            {
                PortfolioId = portfolioId,
                InvestorId = invId,
                UnitId = unitId,
                SellerContractNo = Upper(row[2]),
                BookingDate = D(row[5]),
                ContractDate = D(row[6]),
                ContractValue = N(Required(7, "CONTRACT_VALUE")) ?? 0,
                PaidValue = N(Required(8, "PAID_VALUE")) ?? 0,
                OutstandingValue = N(Required(9, "OUTSTANDING_VALUE")) ?? 0,
                InstallmentAmount = N(row[10]),
                InstallmentFrequency = Trim(row[11]),
                LastPaymentDate = D(row[12]),
                RegularPaymentMonths = (int)(N(row[13]) ?? 0),
                ArrearsAmount = N(row[14]) ?? 0,
                AccountStatus = Trim(row[15]) ?? "ACTIVE",
                DealDecisionCode = "SELECTED",
            });
            await db.SaveChangesAsync(ct);
            imported++;
        }
#pragma warning restore CA1862

        var accounts = await db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == portfolioId).ToListAsync(ct);
        foreach (var a in accounts.Where(a => a.DealDecisionCode is null)) a.DealDecisionCode = "SELECTED";
        portfolio.FaceValue = accounts.Sum(a => a.ContractValue);
        portfolio.OutstandingValue = accounts.Sum(a => a.OutstandingValue);
        portfolio.SelectedAccountCount = accounts.Count;
        portfolio.SelectedFaceValue = portfolio.FaceValue;
        portfolio.SelectedOutstandingValue = portfolio.OutstandingValue;
        portfolio.SelectedPaidValue = accounts.Sum(a => a.PaidValue);
        foreach (var s in await db.Set<MtgPurchasedPortfolioImport>().Where(s => s.PortfolioId == portfolioId && s.WfInstanceId == instanceId).ToListAsync(ct))
            s.ValidationStatus = Imported;
        await db.SaveChangesAsync(ct);

        var next = await steps.DecideAsync(task.TaskId, "COMPLETE", "Portfolio Excel workbook validated and imported successfully.", ct);
        var oldStatus = portfolio.PortfolioStatusCode;
        portfolio.WorkflowTaskId = next;
        portfolio.PortfolioStatusCode = "DATA_LOADING_COMPLETED";
        if (oldStatus != portfolio.PortfolioStatusCode)
        {
            db.Set<MtgPurchasedPortfolioStatusHist>().Add(new MtgPurchasedPortfolioStatusHist
            {
                PortfolioId = portfolioId,
                FromStatus = oldStatus,
                ToStatus = portfolio.PortfolioStatusCode,
                ChangeAt = clock.UtcNow,
                ChangedBy = user.UserName ?? string.Empty,
                Comments = "Excel portfolio data loaded successfully.",
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new(imported, next);
    }

    private async Task<MtgImportKpisDto> KpisAsync(long portfolioId, CancellationToken ct)
    {
        var rows = await db.Set<MtgPurchasedPortfolioAccount>().AsNoTracking().Where(a => a.PortfolioId == portfolioId)
            .Select(a => new { a.InvestorId, a.UnitId, a.ContractValue, a.PaidValue, a.OutstandingValue, a.ArrearsAmount }).ToListAsync(ct);
        return new(rows.Count, rows.Select(r => r.InvestorId).Distinct().Count(), rows.Select(r => r.UnitId).Distinct().Count(),
            rows.Sum(r => r.ContractValue), rows.Sum(r => r.PaidValue), rows.Sum(r => r.OutstandingValue), rows.Sum(r => r.ArrearsAmount));
    }

    private async Task<(MtgPurchasedPortfolio Portfolio, long InstanceId)> StartedAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().FirstOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        return p.WorkflowInstanceId is { } id ? (p, id) : throw new BusinessRuleException("Start the portfolio's workflow first.");
    }

    // the checks of FINOVA's "Validate Portfolio Workbook"
    private async Task<MtgImportValidationDto> CheckAsync(MtgPurchasedPortfolio p, Workbook sheets, CancellationToken ct)
    {
        var projectCode = await db.Set<MtgProject>().Where(j => j.ProjectId == p.ProjectId).Select(j => j.ProjectCode).FirstOrDefaultAsync(ct);
        var rows = new List<MtgImportRowDto>();
        string Header(WorkbookRow row) =>
            ((Trim(row[0]) ?? "#") != p.PortfolioNo ? "Portfolio number does not match the selected portfolio. " : string.Empty)
            + ((Trim(row[1]) ?? "#") != (projectCode ?? "#") ? "Project code does not match the selected portfolio project. " : string.Empty);
        void Add(string sheet, WorkbookRow row, string? code, string? name, string errors) =>
            rows.Add(new(sheet, row.RowNumber, code, name, errors.Length == 0, errors.Length == 0 ? "Row is valid." : errors.Trim()));

        var investors = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in sheets.Investors)
        {
            var e = Header(row);
            var c = Upper(row[2]);
            if (c is null) e += "INVESTOR_CODE is required. ";
            else if (!investors.Add(c)) e += "Duplicate INVESTOR_CODE. ";
            Add("INVESTORS", row, c, Trim(row[4]) ?? Trim(row[3]), e);
        }

        var units = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in sheets.Units)
        {
            var e = Header(row);
            var c = Upper(row[2]);
            if (c is null) e += "UNIT_CODE is required. ";
            else if (!units.Add(c)) e += "Duplicate UNIT_CODE. ";
            Add("UNITS", row, c, Trim($"{row[4]} {row[5]} {row[6]}"), e);
        }

        var contracts = new HashSet<string>(StringComparer.Ordinal);
        var existing = (await db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == p.PortfolioId && a.SellerContractNo != null)
            .Select(a => a.SellerContractNo!).ToListAsync(ct)).Select(x => x.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
        foreach (var row in sheets.Accounts)
        {
            var e = Header(row);
            string? c = Upper(row[2]), inv = Upper(row[3]), unit = Upper(row[4]);
            if (c is null) e += "SOURCE_CONTRACT_NO is required. ";
            else if (!contracts.Add(c)) e += "Duplicate SOURCE_CONTRACT_NO. ";
            if (inv is null || !investors.Contains(inv)) e += "INVESTOR_CODE does not exist in INVESTORS sheet. ";
            if (unit is null || !units.Contains(unit)) e += "UNIT_CODE does not exist in UNITS sheet. ";
            if (c is not null && existing.Contains(c)) e += "Account number already exists. ";
            Add("ACCOUNTS", row, c, inv + " / " + unit, e);
        }

        var errors = rows.Count(r => !r.Valid);
        var perSheet = new[] { "INVESTORS", "UNITS", "ACCOUNTS" }
            .Select(s => new MtgImportSheetDto(s, rows.Count(r => r.Sheet == s), rows.Count(r => r.Sheet == s && r.Valid), rows.Count(r => r.Sheet == s && !r.Valid))).ToList();
        return new(errors == 0 && rows.Count > 0 ? Validated : Error, rows.Count, rows.Count - errors, errors, perSheet,
            [.. rows.OrderBy(r => r.Valid ? 1 : 0).Take(3000)]);
    }

    private sealed record Workbook(IReadOnlyList<WorkbookRow> Investors, IReadOnlyList<WorkbookRow> Units, IReadOnlyList<WorkbookRow> Accounts);

    private Workbook Read(Stream content)
    {
        IReadOnlyDictionary<string, IReadOnlyList<WorkbookRow>> sheets;
        try
        {
            sheets = workbooks.Read(content);
        }
        catch (InvalidDataException)
        {
            throw new BusinessRuleException("The file is not an Excel workbook (.xlsx).");
        }

        if (!sheets.TryGetValue("INVESTORS", out var investors) || !sheets.TryGetValue("UNITS", out var units) || !sheets.TryGetValue("ACCOUNTS", out var accounts))
            throw new BusinessRuleException("The workbook must have the tabs INVESTORS, UNITS and ACCOUNTS. Tabs found: " + (sheets.Count == 0 ? "none" : string.Join(", ", sheets.Keys)) + ".");
        return new(investors, units, accounts);
    }

    private static string? Trim(string? p) => string.IsNullOrWhiteSpace(p) ? null : p.Trim();

    private static string? Upper(string? p) => Trim(p)?.ToUpperInvariant();

    private static decimal? N(string? p) =>
        Trim(p) is { } t && decimal.TryParse(t.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    // YYYY-MM-DD, else DD-MON-RR, else none
    private static DateOnly? D(string? p) =>
        Trim(p) is not { } t ? null
        : DateOnly.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : DateOnly.TryParseExact(t, ["dd-MMM-yy", "dd-MMM-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d
        : null;
}
