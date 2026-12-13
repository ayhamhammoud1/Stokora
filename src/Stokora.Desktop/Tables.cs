using System.Drawing.Drawing2D;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private static DataGridView Table(bool compact = false)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None, GridColor = Theme.Line, RowHeadersVisible = false,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = compact ? 31 : 39,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ReadOnly = true, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, ScrollBars = ScrollBars.Both,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.Canvas, ForeColor = Theme.Muted, Font = Theme.Font(9, true),
                SelectionBackColor = Theme.Canvas, SelectionForeColor = Theme.Muted, Padding = new Padding(8, 0, 0, 0)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.Surface, ForeColor = Theme.Ink, Font = Theme.Font(compact ? 9 : 10),
                SelectionBackColor = Theme.VioletTint, SelectionForeColor = Theme.Ink, Padding = new Padding(8, 0, 0, 0)
            }
        };
        grid.RowTemplate.Height = compact ? 34 : 45;
        return grid;
    }

    private static void Column(DataGridView table, string name, string label, int weight, int minimum = 44,
        bool number = false)
    {
        table.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = name, HeaderText = label, FillWeight = weight, MinimumWidth = minimum,
            SortMode = DataGridViewColumnSortMode.Automatic,
            ValueType = number ? typeof(long) : typeof(string),
            DefaultCellStyle = number ? new DataGridViewCellStyle { Format = "N0" } : new DataGridViewCellStyle()
        });
    }

    private static void Pill(DataGridView grid, string column, Func<string, (Color Ink, Color Tint)> colors)
    {
        grid.CellPainting += (_, args) =>
        {
            if (args.RowIndex < 0 || args.ColumnIndex != grid.Columns[column]!.Index || args.Value is not string text ||
                args.Graphics is not Graphics graphics) return;
            args.Paint(args.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border |
                DataGridViewPaintParts.SelectionBackground);
            var (ink, tint) = colors(text);
            var scale = grid.DeviceDpi / 96f;
            var h = (int)(22 * scale);
            var width = TextRenderer.MeasureText(text, Theme.Font(8.5f, true)).Width + (int)(16 * scale);
            var pill = new Rectangle(args.CellBounds.Left + (int)(9 * scale),
                args.CellBounds.Top + (args.CellBounds.Height - h) / 2,
                Math.Max(1, Math.Min(args.CellBounds.Width - (int)(17 * scale), width)), h);
            var previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Fill(graphics, pill, 6 * scale, tint);
            graphics.SmoothingMode = previous;
            Theme.Text(graphics, text, Theme.Font(8.5f, true), pill, ink, TextFormatFlags.HorizontalCenter);
            args.Handled = true;
        };
    }

    private static Panel WithEmpty(DataGridView grid, int count, string emptyText)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Surface };
        var empty = Theme.Label(emptyText, 11, color: Theme.Muted);
        empty.Dock = DockStyle.Fill;
        empty.AutoSize = false;
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.Visible = count == 0;
        grid.Visible = count != 0;
        panel.Controls.Add(empty);
        panel.Controls.Add(grid);
        return panel;
    }

    private static void UpdateEmpty(Panel panel, DataGridView grid)
    {
        grid.Visible = grid.Rows.Count > 0;
        panel.Controls.OfType<Label>().Single().Visible = grid.Rows.Count == 0;
    }

    private static DataGridView MovementGrid(bool compact = false)
    {
        var grid = Table(compact);
        grid.AccessibleName = Words.Get("Stok hareketleri tablosu");
        Column(grid, "day", Words.Get("TARİH"), 16, 92);
        Column(grid, "product", Words.Get("Header.ÜRÜN"), 30, 145);
        if (!compact) Column(grid, "sku", Words.Get("SKU"), 12, 80);
        Column(grid, "type", Words.Get("Header.HAREKET TÜRÜ"), 19, 99);
        Column(grid, "quantity", Words.Get("Header.ADET"), 10, 57, number: true);
        Column(grid, "note", Words.Get("Header.İŞLEM NOTU"), 26, 98);
        Pill(grid, "type", value => value switch
        {
            var kind when kind == Words.Get("Satış") || kind == Words.Get("Sayım azalışı") => (Theme.Amber, Theme.AmberTint),
            var kind when kind == Words.Get("Açılış") || kind == Words.Get("Sayım artışı") => (Theme.Primary, Theme.VioletTint),
            _ => (Theme.Teal, Theme.TealTint)
        });
        grid.Columns["day"]!.ValueType = typeof(DateOnly);
        grid.Columns["day"]!.DefaultCellStyle.Format = "dd.MM.yyyy";
        grid.Columns["quantity"]!.DefaultCellStyle.Format = "+#,##0;-#,##0;0";
        return grid;
    }

    private void FillMovements(DataGridView grid, IReadOnlyList<MovementView> items)
    {
        grid.Rows.Clear();
        foreach (var item in items)
        {
            object[] cells = grid.Columns.Contains("sku")
                ? [item.Day, SampleName(item.Product), item.Sku, InventoryRules.MovementLabel(item.Kind), (long)item.Delta, DisplayNote(item)]
                : [item.Day, SampleName(item.Product), InventoryRules.MovementLabel(item.Kind), (long)item.Delta, DisplayNote(item)];
            grid.Rows.Add(cells);
        }
        grid.ClearSelection();
    }
}
