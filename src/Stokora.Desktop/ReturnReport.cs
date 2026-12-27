using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

/// <summary>
/// Customer-facing printable sales return receipt powered by DevExpress XtraReport.
/// Never prints internal restored COGS or unit cost snapshots.
/// </summary>
internal sealed class ReturnReport : XtraReport
{
    private static readonly Color Navy = Color.FromArgb(24, 30, 57);
    private static readonly Color Rose = Color.FromArgb(190, 18, 60);
    private static readonly Color Violet = Color.FromArgb(86, 66, 192);
    private static readonly Color Slate = Color.FromArgb(100, 116, 139);
    private const int WidthUnits = 720;
    private readonly Bitmap? _logoBitmap;

    internal ReturnReport(SalesReturnReceiptDto receipt, StoreSettingsDto store, Bitmap? logoBitmap = null)
    {
        _logoBitmap = logoBitmap;
        var symbol = store.CurrencySymbol;
        var arabic = Stokora.Desktop.Appearance.Arabic;

        DisplayName = Pick($"مرتجع {receipt.ReturnNumber}", $"İade {receipt.ReturnNumber}", $"Return {receipt.ReturnNumber}");
        PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        Margins = new DevExpress.Drawing.DXMargins(46, 46, 48, 48);
        if (arabic)
        {
            RightToLeft = DevExpress.XtraReports.UI.RightToLeft.Yes;
            RightToLeftLayout = DevExpress.XtraReports.UI.RightToLeftLayout.Yes;
        }

        DataSource = receipt.Lines.ToArray();

        var header = new ReportHeaderBand { HeightF = 178 };
        var colHeader = new PageHeaderBand { HeightF = 34 };
        var detail = new DetailBand { HeightF = 34, KeepTogether = true };
        var footerSummary = new ReportFooterBand { HeightF = 132 };
        var pageFooter = new PageFooterBand { HeightF = 36 };
        Bands.AddRange([header, colHeader, detail, footerSummary, pageFooter]);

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
        header.Controls.Add(MakeLabel(Pick("إيصال مرتجع مبيعات", "Satış İade Makbuzu", "Sales Return Receipt"), titleX, 34, 300, 22, 10, Rose, bold: true));
        header.Controls.Add(MakeLabel(receipt.ReturnNumber, 450, 4, 270, 26, 12, Rose, bold: true, end: true));
        header.Controls.Add(MakeLabel(receipt.CreatedAt.ToString("dd.MM.yyyy  HH:mm"), 450, 30, 270, 22, 9.5f, Slate, end: true));

        var metaBg = Color.FromArgb(254, 242, 242);
        var metaLine = Pick(
            $"الفاتورة الأصلية: {receipt.OriginalInvoiceNumber}    •    الموظف: {receipt.ProcessedByName}",
            $"Orijinal Fatura: {receipt.OriginalInvoiceNumber}    •    İşlemi Yapan: {receipt.ProcessedByName}",
            $"Original Invoice: {receipt.OriginalInvoiceNumber}    •    Processed by: {receipt.ProcessedByName}");
        var meta = MakeLabel(metaLine, 0, 74, WidthUnits, 34, 9.5f, Navy, bold: true);
        meta.BackColor = metaBg;
        header.Controls.Add(meta);

        if (!string.IsNullOrWhiteSpace(receipt.Reason))
        {
            var reasonText = Pick("سبب الإرجاع: ", "İade nedeni: ", "Return reason: ") + receipt.Reason.Trim();
            header.Controls.Add(MakeLabel(reasonText, 0, 116, WidthUnits, 26, 9.25f, Slate));
        }

        // Columns table (zero internal UnitCostSnapshot or RestoredCogs!)
        (string Field, string Caption, int Width, bool IsNumeric)[] cols =
        [
            (nameof(SalesReturnLineReceiptDto.ProductNameSnapshot), Pick("الصنف", "Ürün", "Product"), 256, false),
            (nameof(SalesReturnLineReceiptDto.ProductSkuSnapshot), "SKU", 104, false),
            (nameof(SalesReturnLineReceiptDto.Quantity), Pick("الكمية المرتجعة", "İade Adet", "Returned Qty"), 88, true),
            (nameof(SalesReturnLineReceiptDto.DiscountShareRefund), Pick("حصة الخصم", "İndirim Payı", "Discount Share"), 90, true),
            (nameof(SalesReturnLineReceiptDto.TaxShareRefund), Pick("حصة الضريبة", "KDV Payı", "Tax Share"), 84, true),
            (nameof(SalesReturnLineReceiptDto.LineRefundTotal), Pick("المبلغ المسترد", "İade Tutarı", "Refund Total"), 98, true)
        ];

        var headRow = new XRTableRow();
        var bodyRow = new XRTableRow();
        foreach (var col in cols)
        {
            headRow.Cells.Add(MakeCell(col.Caption, col.Width, heading: true, center: col.IsNumeric));
            var cell = MakeCell("", col.Width, heading: false, center: col.IsNumeric);
            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[{col.Field}]"));
            cell.TextFormatString = col.Field == nameof(SalesReturnLineReceiptDto.Quantity) ? "{0:N0}" : col.IsNumeric ? $"{{0:N2}} {symbol}" : "";
            bodyRow.Cells.Add(cell);
        }
        colHeader.Controls.Add(WrapTable(headRow, 34));
        detail.Controls.Add(WrapTable(bodyRow, 34));

        // Total Refund & official settlement breakdown (never includes internal COGS)
        footerSummary.HeightF = 168;
        footerSummary.Controls.Add(MakeLabel(Pick("إجمالي المبلغ المسترد", "Toplam İade Tutarı", "Total Refund Amount"), 330, 14, 230, 26, 11f, Rose, bold: true));
        footerSummary.Controls.Add(MakeLabel(StoreServices.Money(receipt.RefundTotal, symbol), 560, 14, 160, 26, 12.5f, Rose, bold: true, end: true));
        footerSummary.Controls.Add(MakeLabel(Pick("تخفيض المتبقي على الفاتورة", "Fatura Borcundan Düşülen", "Invoice Balance Reduced"), 330, 42, 230, 22, 9.25f, Slate, bold: true));
        footerSummary.Controls.Add(MakeLabel(StoreServices.Money(receipt.DebtReduction, symbol), 560, 42, 160, 22, 9.5f, Navy, bold: true, end: true));
        footerSummary.Controls.Add(MakeLabel(Pick("المبلغ المُرد للعميل", "Müşteriye Ödenen İade", "Refunded to Customer"), 330, 66, 230, 22, 9.25f, Slate, bold: true));
        footerSummary.Controls.Add(MakeLabel(StoreServices.Money(receipt.PayoutAmount, symbol), 560, 66, 160, 22, 9.5f, Navy, bold: true, end: true));

        if (!string.IsNullOrWhiteSpace(store.ReceiptFooter))
            footerSummary.Controls.Add(MakeLabel(store.ReceiptFooter, 0, 102, WidthUnits, 34, 9f, Slate, end: false));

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
