namespace Capitra.Application.Abstractions;

/// <summary>One worksheet to write: its name, a title line, the column headers and the rows (text, numbers or dates).</summary>
public sealed record WorkbookSheet(string Name, string Title, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

/// <summary>Writes an Excel workbook (.xlsx) from worksheets (30 Dec 2026, the iScore monthly data file).</summary>
public interface IWorkbookWriter
{
    byte[] Write(IReadOnlyList<WorkbookSheet> sheets);
}
