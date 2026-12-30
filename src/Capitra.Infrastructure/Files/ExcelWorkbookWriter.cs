using Capitra.Application.Abstractions;
using ClosedXML.Excel;

namespace Capitra.Infrastructure.Files;

/// <summary><see cref="IWorkbookWriter"/> on ClosedXML: a title line, a bold header row, then the rows; numbers with two decimals, dates as dates.</summary>
public sealed class ExcelWorkbookWriter : IWorkbookWriter
{
    public byte[] Write(IReadOnlyList<WorkbookSheet> sheets)
    {
        using var book = new XLWorkbook();
        foreach (var s in sheets)
        {
            var ws = book.Worksheets.Add(s.Name);
            ws.Cell(1, 1).Value = s.Title;
            ws.Cell(1, 1).Style.Font.Bold = true;
            for (var c = 0; c < s.Headers.Count; c++)
            {
                ws.Cell(3, c + 1).Value = s.Headers[c];
                ws.Cell(3, c + 1).Style.Font.Bold = true;
            }
            for (var r = 0; r < s.Rows.Count; r++)
            {
                for (var c = 0; c < s.Rows[r].Count; c++)
                {
                    var cell = ws.Cell(r + 4, c + 1);
                    switch (s.Rows[r][c])
                    {
                        case null: break;
                        case decimal d: cell.Value = d; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                        case int i: cell.Value = i; break;
                        case DateOnly day: cell.Value = day.ToDateTime(TimeOnly.MinValue); cell.Style.DateFormat.Format = "yyyy-mm-dd"; break;
                        default: cell.Value = s.Rows[r][c]!.ToString(); break;
                    }
                }
            }
            ws.Columns().AdjustToContents();
        }
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
