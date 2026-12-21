using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Stokora.Core;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed class InventoryReport : XtraReport
{
    private static readonly Color Navy = Color.FromArgb(24, 30, 57);
    private static readonly Color Violet = Color.FromArgb(86, 66, 192);
    private const int WidthUnits = 720;

    internal InventoryReport(string store, IReadOnlyList<ProductView> products, DateOnly day, bool demo)
    {
        DisplayName = Pick("تقرير المخزون", "Stok raporu", "Inventory report");
        PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        Margins = new DevExpress.Drawing.DXMargins(50, 50, 55, 52);
        if (Appearance.Arabic)
        {
            RightToLeft = DevExpress.XtraReports.UI.RightToLeft.Yes;
            RightToLeftLayout = DevExpress.XtraReports.UI.RightToLeftLayout.Yes;
        }

        DataSource = products.ToArray();
        var title = new ReportHeaderBand { HeightF = 148 };
        var header = new PageHeaderBand { HeightF = 36 };
        var body = new DetailBand { HeightF = 36, KeepTogether = true };
        var footer = new PageFooterBand { HeightF = 38 };
        Bands.AddRange([title, header, body, footer]);

        var subtitle = demo ? Pick("بيانات تجريبية", "Örnek veriler", "Demo data") : store;
        title.Controls.Add(Label("STOKORA", 0, 0, 300, 24, 11, Violet, true));
        title.Controls.Add(Label(day.ToString("dd MMMM yyyy"), 410, 0, 310, 24, 10, Navy, false, true));
        title.Controls.Add(Label(DisplayName, 0, 26, WidthUnits, 44, 21, Navy, true));
        title.Controls.Add(Label(subtitle, 0, 70, WidthUnits, 24, 10, Navy));
        var units = products.Sum(p => p.Balance);
        var low = products.Count(p => !p.Archived && p.IsLow);
        var summary = Pick($"عدد الأصناف  {products.Count:N0}      •      الوحدات  {units:N0}      •      تحت حد التنبيه  {low:N0}",
            $"Ürün  {products.Count:N0}      •      Birim  {units:N0}      •      Düşük stok  {low:N0}",
            $"Products  {products.Count:N0}      •      Units  {units:N0}      •      Low stock  {low:N0}");
        var totals = Label(summary, 0, 99, WidthUnits, 36, 10, Violet, true);
        totals.BackColor = Color.FromArgb(241, 239, 255);
        title.Controls.Add(totals);

        (string field, string caption, int width)[] columns =
        [
            ("Name", Words.Get("ÜRÜN ADI"), 224),
            ("Sku", Words.Get("SKU"), 118),
            ("Category", Words.Get("KATEGORİ"), 158),
            ("Balance", Words.Get("STOK"), 108),
            ("LowLimit", Words.Get("ALT SINIR"), 112)
        ];
        var captions = new XRTableRow();
        var values = new XRTableRow();
        foreach (var (field, caption, width) in columns)
        {
            captions.Cells.Add(Cell(caption, width, true));
            var cell = Cell("", width, false);
            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[{field}]"));
            if (field is "Balance" or "LowLimit") cell.TextFormatString = "{0:N0}";
            values.Cells.Add(cell);
        }
        header.Controls.Add(Table(captions));
        body.Controls.Add(Table(values));
        footer.Controls.Add(Label("Stokora   /   " + DisplayName, 0, 6, 500, 28, 9, Violet, true));
        footer.Controls.Add(new XRPageInfo { BoundsF = new RectangleF(540, 6, 180, 28), TextAlignment = TextAlignment.MiddleRight,
            PageInfo = PageInfo.NumberOfTotal, TextFormatString = "{0} / {1}", ForeColor = Navy });
    }

    private static XRTable Table(XRTableRow row)
    {
        var table = new XRTable();
        table.BeginInit();
        table.Rows.Add(row);
        table.BoundsF = new RectangleF(0, 0, WidthUnits, 36);
        table.EndInit();
        return table;
    }

    private static XRTableCell Cell(string text, int width, bool heading) => new()
    {
        Text = text, Weight = width, Font = Typeface(heading ? 9 : 10, heading),
        Padding = new PaddingInfo(7, 7, 4, 4, 100), CanGrow = true,
        ForeColor = heading ? Color.White : Navy, BackColor = heading ? Navy : Color.White,
        TextAlignment = Appearance.Arabic ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft, Borders = BorderSide.Bottom,
        BorderColor = Color.FromArgb(221, 225, 238)
    };

    private static DXFont Typeface(float size, bool bold) =>
        new("Segoe UI", size, bold ? DXFontStyle.Bold : DXFontStyle.Regular);

    private static XRLabel Label(string text, float x, float y, float width, float height, float size,
        Color color, bool bold = false, bool end = false) => new()
    {
        Text = text, BoundsF = new RectangleF(x, y, width, height), Font = Typeface(size, bold),
        ForeColor = color,
        TextAlignment = (end != Appearance.Arabic) ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft,
        Padding = new PaddingInfo(6, 6, 0, 0, 100)
    };
}
