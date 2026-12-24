using System.Data;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Text;
using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Stokora.Core.Contracts;

namespace Stokora.Data;

internal static class ReportFiles
{
    internal static ReportExportResultDto Render(ReportPreviewDto data, ReportFormat format)
    {
        string name = $"Stokora-{data.Type}-{DateTime.Today:yyyyMMdd}";
        return format switch
        {
            ReportFormat.Csv => new(name + ".csv", Csv(data), "text/csv; charset=utf-8"),
            ReportFormat.HtmlReceipt => new(name + ".html", Html(data), "text/html; charset=utf-8"),
            ReportFormat.Pdf => new(name + ".pdf", Pdf(data), "application/pdf"),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    private static byte[] Csv(ReportPreviewDto data)
    {
        static string Quote(string s, bool userText)
        {
            if (userText && s.TrimStart() is { Length: > 0 } text && "=+-@".Contains(text[0])) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        var csv = new StringBuilder("\uFEFF");
        csv.AppendLine(string.Join(",", data.Headers.Select(h => Quote(h, false))));
        foreach (var row in data.Rows)
            csv.AppendLine(string.Join(",", row.Select((cell, i) => Quote(cell, data.Type switch
            {
                ReportType.StockCount or ReportType.InventoryValuation => i < 2,
                ReportType.PartyBalances => i == 1,
                _ => false
            }))));
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static byte[] Html(ReportPreviewDto data)
    {
        var culture = CultureInfo.CurrentUICulture;
        var dir = culture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
        string title = WebUtility.HtmlEncode(data.Title);
        var html = new StringBuilder($$"""
            <!doctype html><html lang="{{culture.TwoLetterISOLanguageName}}" dir="{{dir}}"><meta charset="utf-8">
            <title>{{title}}</title><style>
            body{font:15px 'Segoe UI',sans-serif;margin:4%;color:#182039}
            h1{font-size:1.25rem}strong,tfoot{color:#5642c0}
            table{width:100%;border-collapse:collapse}td,th{padding:.55rem;text-align:start;border-bottom:1px solid #ddd}
            th{background:#f1efff}tr{break-inside:avoid}
            </style><body><strong>STOKORA</strong><h1>{{title}}</h1><table><thead>
            """);
        void Row(IReadOnlyList<string> row, string tag)
        {
            html.Append("<tr>");
            foreach (var cell in row) html.Append($"<{tag}>{WebUtility.HtmlEncode(cell)}</{tag}>");
            html.Append("</tr>");
        }
        Row(data.Headers, "th");
        html.Append("</thead><tbody>");
        foreach (var row in data.Rows) Row(row, "td");
        html.Append($"</tbody><tfoot><tr><th colspan=\"{data.Headers.Count}\">{WebUtility.HtmlEncode(data.SummaryLine)}</th></tr></tfoot></table></body></html>");
        return Encoding.UTF8.GetBytes(html.ToString());
    }

    private static byte[] Pdf(ReportPreviewDto data)
    {
        using var table = new DataTable("Rows");
        for (var i = 0; i < data.Headers.Count; i++) table.Columns.Add($"C{i}", typeof(string));
        foreach (var row in data.Rows) table.Rows.Add(row.ToArray());
        using var report = new XtraReport
        {
            DisplayName = "Stokora", PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4,
            Margins = new DXMargins(50, 50, 50, 50), DataSource = table
        };
        report.ReportPrintOptions.PrintOnEmptyDataSource = true;
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
        {
            report.RightToLeft = RightToLeft.Yes;
            report.RightToLeftLayout = RightToLeftLayout.Yes;
        }
        var heading = new ReportHeaderBand { HeightF = 90 };
        var columns = new PageHeaderBand { HeightF = 40 };
        var detail = new DetailBand { HeightF = 34, KeepTogether = true };
        var total = new ReportFooterBand { HeightF = 42 };
        var page = new PageFooterBand { HeightF = 30 };
        report.Bands.AddRange([heading, columns, detail, total, page]);
        var violet = Color.FromArgb(82, 64, 180);
        XRLabel Label(string text, float y, int height, int size, bool bold) => new()
        {
            Text = text, TopF = y, WidthF = 720, HeightF = height, ForeColor = violet,
            Font = new DXFont("Segoe UI", size, bold ? DXFontStyle.Bold : DXFontStyle.Regular),
            TextAlignment = TextAlignment.MiddleLeft, CanGrow = true
        };
        heading.Controls.Add(Label("STOKORA", 0, 30, 11, true));
        heading.Controls.Add(Label(data.Title, 30, 55, 14, true));
        total.Controls.Add(Label(data.SummaryLine, 0, 42, 11, true));
        page.Controls.Add(new XRPageInfo { WidthF = 720, TextAlignment = TextAlignment.MiddleCenter });
        foreach (var header in new[] { true, false })
        {
            var grid = new XRTable { WidthF = 720, HeightF = header ? 40 : 34,
                BackColor = header ? Color.FromArgb(241, 239, 255) : Color.White,
                ForeColor = header ? violet : Color.FromArgb(24, 32, 57),
                Font = new DXFont("Segoe UI", 10, header ? DXFontStyle.Bold : DXFontStyle.Regular),
                TextAlignment = TextAlignment.MiddleCenter };
            grid.BeginInit();
            var line = new XRTableRow();
            for (var i = 0; i < data.Headers.Count; i++)
            {
                var cell = new XRTableCell { CanGrow = true, Weight = i == 1 && data.Headers.Count <= 4 ? 2 : 1 };
                if (header) cell.Text = data.Headers[i];
                else cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[C{i}]"));
                line.Cells.Add(cell);
            }
            grid.Rows.Add(line);
            grid.EndInit();
            if (header) columns.Controls.Add(grid);
            else detail.Controls.Add(grid);
        }
        using var output = new MemoryStream();
        report.ExportToPdf(output);
        return output.ToArray();
    }
}
