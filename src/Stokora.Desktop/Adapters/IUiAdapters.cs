namespace Stokora.Desktop.Adapters;

/// <summary>
/// UI toolkit abstraction layer isolating desktop screens from WinForms concrete controls
/// so DevExpress controls (GridControl, ChartControl, TextEdit, LookUpEdit, DateEdit, SimpleButton,
/// AccordionControl, XtraForm, XtraReports) can replace them cleanly later.
/// </summary>
internal interface IStokoraFormHost
{
    void ApplyRightToLeft(bool rtl);
    void ApplyThemePalette();
}

internal interface INavigationItem
{
    string Key { get; }
    string Title { get; set; }
    string Icon { get; }
    bool Selected { get; set; }
    bool Visible { get; set; }
}

internal interface INavigationHost
{
    void SetCollapsed(bool collapsed);
    void SetSelected(string key);
}

internal sealed record GridColumnSpec(string Name, string Header, int Weight, int MinimumWidth = 44, bool IsNumeric = false);

internal interface IDataGridHost<TRow>
{
    Control View { get; }
    void ConfigureColumns(IReadOnlyList<GridColumnSpec> columns);
    void BindRows(IReadOnlyList<TRow> rows, Func<TRow, object[]> mapper);
    TRow? SelectedRow { get; }
    event EventHandler? SelectionChanged;
    event EventHandler? RowActivated;
}

internal interface IChartHost
{
    Control View { get; }
    void SetSeries(string[] labels, PlotSeries[] series, bool bars = false, int separateAt = -1);
}

internal interface IButtonHost
{
    Control View { get; }
    string Caption { get; set; }
    bool Enabled { get; set; }
    event EventHandler? Clicked;
}

internal interface ITextInputHost
{
    Control View { get; }
    string Value { get; set; }
    string Placeholder { get; set; }
    event EventHandler? ValueChanged;
}

internal interface ILookupInputHost<TItem> where TItem : class
{
    Control View { get; }
    void SetItems(IReadOnlyList<TItem> items, TItem? selected = null);
    TItem? SelectedItem { get; }
    event EventHandler? SelectedChanged;
}

internal interface IDateInputHost
{
    Control View { get; }
    DateOnly? SelectedDate { get; set; }
    event EventHandler? DateChanged;
}

internal interface IReportPreviewHost
{
    void ShowPreview(IWin32Window owner, string title, string htmlContent);
}
