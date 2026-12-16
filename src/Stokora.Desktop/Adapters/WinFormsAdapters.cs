namespace Stokora.Desktop.Adapters;

internal sealed class WinFormsGridHost<TRow> : IDataGridHost<TRow> where TRow : class
{
    private readonly DataGridView _grid;

    public WinFormsGridHost(DataGridView grid) => _grid = grid;

    public Control View => _grid;

    public TRow? SelectedRow => _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Tag as TRow : null;

    public event EventHandler? SelectionChanged
    {
        add => _grid.SelectionChanged += value;
        remove => _grid.SelectionChanged -= value;
    }

    public event EventHandler? RowActivated;

    public void AttachActivation() =>
        _grid.CellDoubleClick += (_, args) => { if (args.RowIndex >= 0) RowActivated?.Invoke(this, EventArgs.Empty); };

    public void ConfigureColumns(IReadOnlyList<GridColumnSpec> columns)
    {
        _grid.Columns.Clear();
        foreach (var col in columns)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = col.Name,
                HeaderText = col.Header,
                FillWeight = col.Weight,
                MinimumWidth = col.MinimumWidth,
                SortMode = DataGridViewColumnSortMode.Automatic,
                ValueType = col.IsNumeric ? typeof(long) : typeof(string),
                DefaultCellStyle = col.IsNumeric ? new DataGridViewCellStyle { Format = "N0" } : new DataGridViewCellStyle()
            });
        }
    }

    public void BindRows(IReadOnlyList<TRow> rows, Func<TRow, object[]> mapper)
    {
        _grid.Rows.Clear();
        foreach (var row in rows)
        {
            var index = _grid.Rows.Add(mapper(row));
            _grid.Rows[index].Tag = row;
        }
        _grid.ClearSelection();
    }
}

internal sealed class WinFormsChartHost : IChartHost
{
    private readonly StockChart _chart = new();
    public Control View => _chart;

    public void SetSeries(string[] labels, PlotSeries[] series, bool bars = false, int separateAt = -1) =>
        _chart.Set(labels, series, bars, separateAt);
}

internal sealed class WinFormsButtonHost(string text, int width, string icon = "", string kind = "secondary") : IButtonHost
{
    private readonly ActionButton _button = new(text, width, icon, kind);
    public Control View => _button;
    public string Caption { get => _button.Text; set => _button.Text = value; }
    public bool Enabled { get => _button.Enabled; set => _button.Enabled = value; }
    public event EventHandler? Clicked
    {
        add => _button.Click += value;
        remove => _button.Click -= value;
    }
}

internal sealed class WinFormsTextInputHost(string initial = "", int maxLength = 100) : ITextInputHost
{
    private readonly TextBox _box = EditDialog.TextInput(initial, maxLength);
    public Control View => _box;
    public string Value { get => _box.Text; set => _box.Text = value; }
    public string Placeholder { get => _box.PlaceholderText; set => _box.PlaceholderText = value; }
    public event EventHandler? ValueChanged
    {
        add => _box.TextChanged += value;
        remove => _box.TextChanged -= value;
    }
}

internal sealed class WinFormsLookupHost<TItem> : ILookupInputHost<TItem> where TItem : class
{
    private readonly ComboBox _combo;
    public WinFormsLookupHost(IEnumerable<TItem> items) => _combo = EditDialog.Select(items);
    public Control View => _combo;
    public TItem? SelectedItem => _combo.SelectedItem as TItem;

    public void SetItems(IReadOnlyList<TItem> items, TItem? selected = null)
    {
        _combo.DataSource = items.ToList();
        if (selected is not null) _combo.SelectedItem = selected;
    }

    public event EventHandler? SelectedChanged
    {
        add => _combo.SelectedIndexChanged += value;
        remove => _combo.SelectedIndexChanged -= value;
    }
}

internal sealed class WinFormsDateInputHost(DateOnly initial) : IDateInputHost
{
    private readonly DateTimePicker _picker = EditDialog.DayPicker(initial);
    public Control View => _picker;

    public DateOnly? SelectedDate
    {
        get => _picker.Checked ? DateOnly.FromDateTime(_picker.Value) : null;
        set
        {
            _picker.Checked = value.HasValue;
            if (value.HasValue) _picker.Value = value.Value.ToDateTime(TimeOnly.MinValue);
        }
    }

    public event EventHandler? DateChanged
    {
        add => _picker.ValueChanged += value;
        remove => _picker.ValueChanged -= value;
    }
}
