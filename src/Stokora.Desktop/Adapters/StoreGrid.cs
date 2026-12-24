using System.Data;
using DevExpress.Utils;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraEditors.Controls;

namespace Stokora.Desktop.Adapters;

/// <summary>Display values can be localized independently of the source entity used by commands.</summary>
internal sealed class StoreGrid : GridControl
{
    private readonly DataTable rows = new();
    private readonly Dictionary<DataRow, object> entities = [];
    internal GridView View { get; }
    public event EventHandler? RowActivated;
    public event EventHandler? SelectionChanged;
    public int RowCount => rows.Rows.Count;
    public bool HasColumn(string name) => rows.Columns.Contains(name);

    internal void ApplyPalette()
    {
        var style = View.Appearance;
        style.Empty.BackColor = Theme.Surface;
        style.Row.BackColor = Theme.Surface;
        style.Row.ForeColor = Theme.Ink;
        style.HorzLine.BackColor = Theme.Line;
        style.HeaderPanel.ForeColor = Theme.Muted;
        style.HeaderPanel.BackColor = Theme.Canvas;
        style.FocusedRow.BackColor = Theme.VioletTint;
        style.FocusedRow.ForeColor = Theme.Ink;
        style.SelectedRow.BackColor = Theme.VioletTint;
        style.SelectedRow.ForeColor = Theme.Ink;
        style.EvenRow.BackColor = Design.ThemeTokens.SurfaceSubtle;
        style.EvenRow.ForeColor = Theme.Ink;
    }

    public StoreGrid(bool compact)
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        RightToLeft = Appearance.Direction;
        View = new GridView(this);
        MainView = View;
        View.BorderStyle = BorderStyles.NoBorder;
        View.OptionsBehavior.Editable = false;
        View.OptionsBehavior.ReadOnly = true;
        View.OptionsBehavior.AutoPopulateColumns = false;
        View.OptionsView.ShowGroupPanel = false;
        View.OptionsView.ShowIndicator = false;
        View.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        View.OptionsView.ColumnAutoWidth = true;
        View.OptionsCustomization.AllowGroup = false;
        View.OptionsCustomization.AllowColumnMoving = false;
        View.OptionsMenu.EnableColumnMenu = false;
        View.OptionsSelection.EnableAppearanceFocusedCell = false;
        View.OptionsSelection.EnableAppearanceHideSelection = false;
        View.OptionsClipboard.AllowCopy = DefaultBoolean.False;
        View.RowHeight = compact ? 33 : 44;
        View.ColumnPanelRowHeight = 39;
        View.Appearance.Row.Font = Theme.Font(compact ? 9 : 10);
        View.Appearance.HeaderPanel.Font = Theme.Font(9, true);
        View.OptionsView.EnableAppearanceEvenRow = true;
        ApplyPalette();
        View.FocusRectStyle = DrawFocusRectStyle.None;
        View.FocusedRowChanged += (_, _) => SelectionChanged?.Invoke(this, EventArgs.Empty);
        View.DoubleClick += (_, _) =>
        {
            if (View.CalcHitInfo(PointToClient(MousePosition)).InRow)
                RowActivated?.Invoke(this, EventArgs.Empty);
        };
        DataSource = rows;
    }

    public void AddColumn(string name, string caption, int width, int minimum, Type type, string? format)
    {
        rows.Columns.Add(name, type);
        var column = View.Columns.AddVisible(name, caption);
        column.Width = width * 10;
        column.MinWidth = minimum;
        column.OptionsColumn.AllowEdit = false;
        column.OptionsColumn.AllowFocus = true;
        if (name is "name" or "product")
            column.AppearanceCell.Font = Theme.Font(9.5f, true);
        if (format is null)
        {
            var textAlign = Appearance.Arabic ? HorzAlignment.Far : HorzAlignment.Near;
            column.AppearanceCell.TextOptions.HAlignment = textAlign;
            column.AppearanceHeader.TextOptions.HAlignment = textAlign;
        }
        if (name == "quantity")
        {
            View.RowCellStyle += (_, args) =>
            {
                if (args.Column == column && args.CellValue is long delta && delta != 0)
                {
                    args.Appearance.ForeColor = delta > 0 ? Theme.Teal : Theme.Red;
                    args.Appearance.Font = Theme.Font(10, true);
                }
            };
        }
        if (format is null) return;
        column.DisplayFormat.FormatType = type == typeof(DateTime) ? FormatType.DateTime : FormatType.Numeric;
        column.DisplayFormat.FormatString = format;
        column.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
    }

    public void Tint(string field, Func<string, (Color Ink, Color Tint)> palette)
    {
        View.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName != field || e.RowHandle < 0) return;
            var colors = palette(e.DisplayText);
            var font = Theme.Font(9, true);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                (Appearance.Arabic ? TextFormatFlags.RightToLeft : 0) |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var width = Math.Min(e.Bounds.Width - 8, TextRenderer.MeasureText(e.DisplayText, font).Width + 20);
            var height = Math.Min(e.Bounds.Height - 4, font.Height + 9);
            if (width <= 0 || height <= 0) return;
            var badge = new Rectangle(e.Bounds.X + (e.Bounds.Width - width) / 2,
                e.Bounds.Y + (e.Bounds.Height - height) / 2, width, height);
            var g = e.Graphics;
            using var background = new SolidBrush(View.OptionsSelection.EnableAppearanceFocusedRow && View.IsRowSelected(e.RowHandle) ? Theme.VioletTint : e.Appearance.BackColor);
            g.FillRectangle(background, e.Bounds);
            var state = g.Save();
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Theme.Fill(g, badge, height / 2f, colors.Tint);
            g.Restore(state);
            TextRenderer.DrawText(g, e.DisplayText, font, badge, colors.Ink, flags);
            e.Handled = true;
        };
    }

    public T? Selected<T>() where T : class =>
        View.GetFocusedDataRow() is { } row && entities.TryGetValue(row, out var item) ? item as T : null;

    public T[] VisibleItems<T>() where T : class =>
        Enumerable.Range(0, View.DataRowCount)
            .Select(i => View.GetDataRow(View.GetVisibleRowHandle(i)))
            .Where(row => row is not null && entities.ContainsKey(row))
            .Select(row => entities[row]).OfType<T>().ToArray();

    public void LoadRows<T>(IEnumerable<T> items, Func<T, object[]> cells) where T : notnull
    {
        View.BeginDataUpdate();
        try
        {
            entities.Clear();
            rows.Clear();
            foreach (var item in items) entities.Add(rows.Rows.Add(cells(item)), item);
        }
        finally { View.EndDataUpdate(); }
        if (View.DataRowCount > 0) View.FocusedRowHandle = 0;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearRows()
    {
        entities.Clear();
        rows.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) rows?.Dispose();
    }
}
