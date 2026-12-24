using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

/// <summary>
/// Customer-facing printable invoice report powered by DevExpress XtraReport.
/// Never prints internal product costs or profit margins.
/// </summary>
internal sealed class InvoiceReport : XtraReport
{
    private static readonly Color Navy = Color.FromArgb(24, 30, 57);
    private static readonly Color Violet = Color.FromArgb(86, 66, 192);
    private static readonly Color Slate = Color.FromArgb(100, 116, 139);
    private const int WidthUnits = 720;
    private readonly Bitmap? _logoBitmap;

    internal InvoiceReport(InvoiceReceiptDto receipt, StoreSettingsDto store, Bitmap? logoBitmap = null)
    {
        _logoBitmap = logoBitmap;
        var symbol = store.CurrencySymbol;
        var arabic = Stokora.Desktop.Appearance.Arabic;

        DisplayName = Pick($"فاتورة {receipt.InvoiceNumber}", $"Fatura {receipt.InvoiceNumber}", $"Invoice {receipt.InvoiceNumber}");
        PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        Margins = new DevExpress.Drawing.DXMargins(46, 46, 48, 48);
        if (arabic)
        {
            RightToLeft = DevExpress.XtraReports.UI.RightToLeft.Yes;
            RightToLeftLayout = DevExpress.XtraReports.UI.RightToLeftLayout.Yes;
        }

        DataSource = receipt.Lines.ToArray();

        var header = new ReportHeaderBand { HeightF = 166 };
        var colHeader = new PageHeaderBand { HeightF = 34 };
        var detail = new DetailBand { HeightF = 34, KeepTogether = true };
        var footerSummary = new ReportFooterBand { HeightF = 200 };
        var pageFooter = new PageFooterBand { HeightF = 36 };
        Bands.AddRange([header, colHeader, detail, footerSummary, pageFooter]);

        // Store branding & optional logo
        float titleX = 0;
        if (_logoBitmap is not null)
        {
            header.Controls.Add(new XRPictureBox
            {
                ImageSource = new ImageSource(_logoBitmap),
                BoundsF = new RectangleF(0, 0, 56, 56),
                Sizing = ImageSizeMode.ZoomImage
            });
            titleX = 68;
        }

        header.Controls.Add(MakeLabel(store.StoreName, titleX, 2, 360, 32, 18, Navy, bold: true));
        header.Controls.Add(MakeLabel(Pick("فاتورة بيع رسمية", "Satış Faturası", "Sales Invoice"), titleX, 34, 300, 22, 10, Violet, bold: true));
        header.Controls.Add(MakeLabel(receipt.InvoiceNumber, 450, 4, 270, 26, 12, Violet, bold: true, end: true));
        header.Controls.Add(MakeLabel(receipt.CreatedAt.ToString("dd.MM.yyyy  HH:mm"), 450, 30, 270, 22, 9.5f, Slate, end: true));

        // Meta box
        var metaBg = Color.FromArgb(244, 246, 251);
        var metaLine = Pick(
            $"الكاشير: {receipt.CashierName}    •    العميل: {receipt.CustomerName ?? "عميل نقدي"}",
            $"Kasiyer: {receipt.CashierName}    •    Müşteri: {receipt.CustomerName ?? "Perakende"}",
            $"Cashier: {receipt.CashierName}    •    Customer: {receipt.CustomerName ?? "Walk-in"}");
        var meta = MakeLabel(metaLine, 0, 74, WidthUnits, 34, 9.5f, Navy, bold: true);
        meta.BackColor = metaBg;
        header.Controls.Add(meta);

        // Columns table
        (string Field, string Caption, int Width, bool IsNumeric)[] cols =
        [
            (nameof(InvoiceLineReceiptDto.ProductNameSnapshot), Pick("الصنف", "Ürün", "Product"), 260, false),
            (nameof(InvoiceLineReceiptDto.ProductSkuSnapshot), "SKU", 104, false),
            (nameof(InvoiceLineReceiptDto.Quantity), Pick("الكمية", "Adet", "Qty"), 72, true),
            (nameof(InvoiceLineReceiptDto.UnitSalePrice), Pick("السعر", "Fiyat", "Unit Price"), 94, true),
            (nameof(InvoiceLineReceiptDto.DiscountShare), Pick("الخصم", "İndirim", "Discount"), 86, true),
            (nameof(InvoiceLineReceiptDto.LineNetTotal), Pick("الصافي", "Tutar", "Net Total"), 104, true)
        ];

        var headRow = new XRTableRow();
        var bodyRow = new XRTableRow();
        foreach (var col in cols)
        {
            headRow.Cells.Add(MakeCell(col.Caption, col.Width, heading: true, center: col.IsNumeric));
            var cell = MakeCell("", col.Width, heading: false, center: col.IsNumeric);
            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[{col.Field}]"));
            cell.TextFormatString = col.Field == nameof(InvoiceLineReceiptDto.Quantity) ? "{0:N0}" : col.IsNumeric ? $"{{0:N2}} {symbol}" : "";
            bodyRow.Cells.Add(cell);
        }
        colHeader.Controls.Add(WrapTable(headRow, 34));
        detail.Controls.Add(WrapTable(bodyRow, 34));

        // Totals section (zero internal cost/profit!)
        float ty = 14;
        void AddTotalRow(string caption, string val, bool bold = false, Color? tone = null)
        {
            footerSummary.Controls.Add(MakeLabel(caption, 380, ty, 190, 24, bold ? 10.5f : 9.5f, tone ?? Slate, bold: bold));
            footerSummary.Controls.Add(MakeLabel(val, 570, ty, 150, 24, bold ? 11f : 9.5f, tone ?? Navy, bold: bold, end: true));
            ty += bold ? 28 : 22;
        }

        AddTotalRow(Pick("المجموع الفرعي", "Ara toplam", "Subtotal"), StoreServices.Money(receipt.GrossSubtotal, symbol));
        if (receipt.DiscountAmount > 0)
            AddTotalRow(Pick("الخصم", "İndirim", "Discount"), "-" + StoreServices.Money(receipt.DiscountAmount, symbol), tone: Color.FromArgb(190, 18, 60));
        if (receipt.TaxAmount > 0)
            AddTotalRow(Pick("الضريبة", "KDV", "Tax"), StoreServices.Money(receipt.TaxAmount, symbol));
        AddTotalRow(Pick("الإجمالي النهائي", "Genel toplam", "Grand total"), StoreServices.Money(receipt.NetTotal, symbol), bold: true, tone: Violet);
        AddTotalRow(Pick("المدفوع", "Ödenen", "Paid"), StoreServices.Money(receipt.PaidAmount, symbol), tone: Color.FromArgb(5, 150, 105));
        if (receipt.RemainingDebt > 0)
            AddTotalRow(Pick("المتبقي (آجل)", "Kalan borç", "Remaining due"), StoreServices.Money(receipt.RemainingDebt, symbol), bold: true, tone: Color.FromArgb(180, 83, 9));

        // Payments breakdown
        if (receipt.Payments.Count > 0)
        {
            var payLines = string.Join("   •   ", receipt.Payments.Select(p => $"{PaymentMethodLabel(p.Method)}: {StoreServices.Money(p.Amount, symbol)}"));
            footerSummary.Controls.Add(MakeLabel(Pick("الدفعات: ", "Ödemeler: ", "Payments: ") + payLines, 0, 16, 360, 44, 8.75f, Slate));
        }

        if (!string.IsNullOrWhiteSpace(store.ReceiptFooter))
        {
            footerSummary.Controls.Add(MakeLabel(store.ReceiptFooter, 0, ty + 14, WidthUnits, 34, 9f, Slate, end: false));
        }

        pageFooter.Controls.Add(MakeLabel("Stokora   •   " + store.StoreName, 0, 6, 480, 24, 8.5f, Violet, bold: true));
        pageFooter.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(540, 6, 180, 24),
            TextAlignment = arabic ? TextAlignment.MiddleLeft : TextAlignment.MiddleRight,
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "{0} / {1}",
            ForeColor = Navy
        });
    }

    private static XRTable WrapTable(XRTableRow row, float height)
    {
        var table = new XRTable();
        table.BeginInit();
        table.Rows.Add(row);
        table.BoundsF = new RectangleF(0, 0, WidthUnits, height);
        table.EndInit();
        return table;
    }

    private static XRTableCell MakeCell(string text, int width, bool heading, bool center) => new()
    {
        Text = text,
        Weight = width,
        Font = new DXFont("Segoe UI", heading ? 8.75f : 9.25f, heading ? DXFontStyle.Bold : DXFontStyle.Regular),
        Padding = new PaddingInfo(6, 6, 3, 3, 100),
        CanGrow = true,
        ForeColor = heading ? Color.White : Navy,
        BackColor = heading ? Navy : Color.White,
        TextAlignment = center ? TextAlignment.MiddleCenter
            : (Stokora.Desktop.Appearance.Arabic ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft),
        Borders = BorderSide.Bottom,
        BorderColor = Color.FromArgb(221, 225, 238)
    };

    private static XRLabel MakeLabel(string text, float x, float y, float w, float h, float size,
        Color color, bool bold = false, bool end = false) => new()
    {
        Text = text,
        BoundsF = new RectangleF(x, y, w, h),
        Font = new DXFont("Segoe UI", size, bold ? DXFontStyle.Bold : DXFontStyle.Regular),
        ForeColor = color,
        TextAlignment = (end != Stokora.Desktop.Appearance.Arabic) ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft,
        Padding = new PaddingInfo(6, 6, 0, 0, 100),
        Multiline = true
    };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _logoBitmap?.Dispose();
    }
}
