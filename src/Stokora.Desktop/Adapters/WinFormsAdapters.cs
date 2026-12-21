namespace Stokora.Desktop.Adapters;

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
