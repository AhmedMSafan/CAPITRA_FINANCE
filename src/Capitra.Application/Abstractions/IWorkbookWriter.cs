namespace Capitra.Application.Abstractions;

/// <summary>One worksheet to write: its name, a title line, the column headers and the rows (text, numbers or dates). A row whose first cell is "Total" is the total line.</summary>
public sealed record WorkbookSheet(string Name, string Title, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

/// <summary>Writes an Excel workbook (.xlsx) from worksheets (30 Dec 2026, the Regulatory Reports files).</summary>
public interface IWorkbookWriter
{
    /// <summary>The sheets, each headed by the company's name, its title and a grey line saying who made it and when (both optional).</summary>
    byte[] Write(IReadOnlyList<WorkbookSheet> sheets, string? companyName = null, string? madeLine = null);
}
