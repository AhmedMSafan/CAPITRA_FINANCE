using System.Globalization;
using Capitra.Application.Abstractions;
using ClosedXML.Excel;

namespace Capitra.Infrastructure.Files;

/// <summary>
/// <see cref="IWorkbookWriter"/> on ClosedXML, in the screens' look (Ahmed, 30 Dec 2026, second version): a navy band with the company's name,
/// a light band with the title and who made it, a navy header row (no filter arrows) that stays in place when scrolling, number columns on the
/// right, zebra rows with light lines, the total line light and bold under a navy line, "Nothing in this period." when there are no rows,
/// printed landscape on one page width.
/// </summary>
public sealed class ExcelWorkbookWriter : IWorkbookWriter
{
    private const string FontName = "Calibri";
    private static readonly XLColor Navy = XLColor.FromHtml("#2B4C7E");
    private static readonly XLColor Ink = XLColor.FromHtml("#10223A");
    private static readonly XLColor Grey = XLColor.FromHtml("#5B6B7B");
    private static readonly XLColor Tint = XLColor.FromHtml("#E8EEF6");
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
            ws.Style.Font.FontName = FontName;
            ws.Style.Font.FontSize = 11;
            var n = Math.Max(s.Headers.Count, 1);
            // a column is a number column when any of its values is a number
            var numeric = Enumerable.Range(0, n).Select(c => s.Rows.Any(r => c < r.Count && r[c] is decimal or int)).ToArray();

            // the top block: the company on navy, the title and who made it on the light band (the text runs over the next cells)
            Band(ws, 1, n, companyName ?? string.Empty, 14, true, XLColor.White, Navy, 28);
            Band(ws, 2, n, s.Title, 13, true, Navy, Tint, 24);
            Band(ws, 3, n, madeLine ?? string.Empty, 10, false, Grey, Tint, 18);
            ws.Row(4).Height = 8;

            const int head = 5;
            for (var c = 0; c < s.Headers.Count; c++)
            {
                var cell = ws.Cell(head, c + 1);
                cell.Value = s.Headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = Navy;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Alignment.Horizontal = numeric[c] ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
                cell.Style.Alignment.Indent = 1;
                cell.Style.Alignment.WrapText = true;
            }
            ws.Row(head).Height = 24;

            if (s.Rows.Count == 0)
            {
                var empty = ws.Range(head + 1, 1, head + 1, n).Merge();
                empty.Value = "Nothing in this period.";
                empty.Style.Font.Italic = true;
                empty.Style.Font.FontColor = Grey;
                empty.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                empty.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                ws.Row(head + 1).Height = 22;
            }

            var widths = s.Headers.Select(h => h.Length).ToArray();
            for (var r = 0; r < s.Rows.Count; r++)
            {
                var values = s.Rows[r];
                var at = head + 1 + r;
                var isTotal = values.Count > 0 && values[0] is string t && t == "Total";
                for (var c = 0; c < n; c++)
                {
                    var cell = ws.Cell(at, c + 1);
                    var value = c < values.Count ? values[c] : null;
                    string shown;
                    switch (value)
                    {
                        case null: shown = string.Empty; break;
                        case decimal d: cell.Value = d; cell.Style.NumberFormat.Format = "#,##0.00"; shown = d.ToString("#,##0.00", CultureInfo.InvariantCulture); break;
                        case int i: cell.Value = i; cell.Style.NumberFormat.Format = "#,##0"; shown = i.ToString("#,##0", CultureInfo.InvariantCulture); break;
                        case DateOnly day: cell.Value = day.ToDateTime(TimeOnly.MinValue); cell.Style.DateFormat.Format = "dd mmm yyyy"; shown = "00 Mmm 0000"; break;
                        case DateTime time: cell.Value = time; cell.Style.DateFormat.Format = "dd mmm yyyy"; shown = "00 Mmm 0000"; break;
                        default: shown = value.ToString() ?? string.Empty; cell.Value = shown; break;
                    }
                    if (c < widths.Length) widths[c] = Math.Max(widths[c], shown.Length);
                    cell.Style.Font.FontColor = Ink;
                    cell.Style.Font.Bold = isTotal;
                    cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    cell.Style.Alignment.Horizontal = numeric[c] ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
                    cell.Style.Alignment.Indent = 1;
                    cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                    cell.Style.Border.BottomBorderColor = Line;
                    if (isTotal)
                    {
                        cell.Style.Fill.BackgroundColor = Tint;
                        cell.Style.Border.TopBorder = XLBorderStyleValues.Medium;
                        cell.Style.Border.TopBorderColor = Navy;
                    }
                    else if (r % 2 == 1)
                    {
                        cell.Style.Fill.BackgroundColor = Zebra;
                    }
                }
                ws.Row(at).Height = 20;
            }

            for (var c = 0; c < n; c++)
            {
                ws.Column(c + 1).Width = Math.Clamp((c < widths.Length ? widths[c] : 10) + 4, 14, 45);
            }
            ws.SheetView.FreezeRows(head);
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.FitToPages(1, 0);
        }
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>One line of the top block: the text in the first cell, the colour across the table's width.</summary>
    private static void Band(IXLWorksheet ws, int row, int columns, string text, double size, bool bold, XLColor color, XLColor fill, double height)
    {
        ws.Range(row, 1, row, columns).Style.Fill.BackgroundColor = fill;
        var cell = ws.Cell(row, 1);
        cell.Value = text;
        cell.Style.Font.FontSize = size;
        cell.Style.Font.Bold = bold;
        cell.Style.Font.FontColor = color;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.Indent = 1;
        ws.Row(row).Height = height;
    }
}
