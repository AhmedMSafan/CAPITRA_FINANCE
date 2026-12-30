using Capitra.Application.Abstractions;
using ClosedXML.Excel;

namespace Capitra.Infrastructure.Files;

/// <summary>
/// <see cref="IWorkbookWriter"/> on ClosedXML, in the screens' look (Ahmed, 30 Dec 2026): the company's name and the title in navy, a grey line
/// saying who made it, a navy header row with white bold text that stays in place when scrolling, a filter on each column, zebra rows with
/// thin borders, amounts as 1,234.56 and dates as 30 Dec 2026, the total line bold with a line above, navy sheet tabs.
/// </summary>
public sealed class ExcelWorkbookWriter : IWorkbookWriter
{
    private static readonly XLColor Navy = XLColor.FromHtml("#2B4C7E");
    private static readonly XLColor Ink = XLColor.FromHtml("#10223A");
    private static readonly XLColor Grey = XLColor.FromHtml("#5B6B7B");
    private static readonly XLColor Zebra = XLColor.FromHtml("#F4F7FB");
    private static readonly XLColor Line = XLColor.FromHtml("#D5DEE8");

    public byte[] Write(IReadOnlyList<WorkbookSheet> sheets, string? companyName = null, string? madeLine = null)
    {
        using var book = new XLWorkbook();
        foreach (var s in sheets)
        {
            var ws = book.Worksheets.Add(s.Name);
            ws.SetTabColor(Navy);
            ws.ShowGridLines = false;
            var cols = Math.Max(s.Headers.Count, 1);

            var row = 1;
            if (!string.IsNullOrWhiteSpace(companyName))
            {
                Text(ws.Cell(row, 1), companyName, 16, true, Navy);
                row++;
            }
            Text(ws.Cell(row, 1), s.Title, 13, true, Ink);
            row++;
            if (!string.IsNullOrWhiteSpace(madeLine))
            {
                Text(ws.Cell(row, 1), madeLine, 10, false, Grey);
                row++;
            }
            row++;

            var head = row;
            for (var c = 0; c < s.Headers.Count; c++)
            {
                var cell = ws.Cell(head, c + 1);
                cell.Value = s.Headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = Navy;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Alignment.WrapText = true;
            }
            ws.Row(head).Height = 30;

            for (var r = 0; r < s.Rows.Count; r++)
            {
                var values = s.Rows[r];
                var at = head + 1 + r;
                var isTotal = values.Count > 0 && values[0] is string t && t == "Total";
                for (var c = 0; c < cols; c++)
                {
                    var cell = ws.Cell(at, c + 1);
                    switch (c < values.Count ? values[c] : null)
                    {
                        case null: break;
                        case decimal d: cell.Value = d; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                        case int i: cell.Value = i; cell.Style.NumberFormat.Format = "#,##0"; break;
                        case DateOnly day: cell.Value = day.ToDateTime(TimeOnly.MinValue); cell.Style.DateFormat.Format = "dd mmm yyyy"; break;
                        case DateTime time: cell.Value = time; cell.Style.DateFormat.Format = "dd mmm yyyy"; break;
                        case var v: cell.Value = v.ToString(); break;
                    }
                    cell.Style.Font.FontColor = Ink;
                    cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                    cell.Style.Border.BottomBorderColor = Line;
                    if (isTotal)
                    {
                        cell.Style.Font.Bold = true;
                        cell.Style.Border.TopBorder = XLBorderStyleValues.Medium;
                        cell.Style.Border.TopBorderColor = Navy;
                    }
                    else if (r % 2 == 1)
                    {
                        cell.Style.Fill.BackgroundColor = Zebra;
                    }
                }
            }

            if (s.Headers.Count > 0)
            {
                // a filter on each column (the total line is left out of it) and the header kept in place
                var last = head + s.Rows.Count(x => !(x.Count > 0 && x[0] is string t && t == "Total"));
                ws.Range(head, 1, Math.Max(last, head), s.Headers.Count).SetAutoFilter();
                ws.SheetView.FreezeRows(head);
            }
            ws.Columns(1, cols).AdjustToContents(head, head + Math.Max(s.Rows.Count, 1));
            foreach (var col in ws.Columns(1, cols))
            {
                col.Width = Math.Clamp(col.Width + 2, 12, 50);
            }
        }
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    private static void Text(IXLCell cell, string text, double size, bool bold, XLColor color)
    {
        cell.Value = text;
        cell.Style.Font.FontSize = size;
        cell.Style.Font.Bold = bold;
        cell.Style.Font.FontColor = color;
    }
}
