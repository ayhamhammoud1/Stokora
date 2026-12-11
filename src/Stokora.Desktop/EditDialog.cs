using Stokora.Core;
using Stokora.Data;

namespace Stokora.Desktop;

internal sealed class EditDialog : Form
{
    private readonly TableLayoutPanel _layout;
    private readonly Label _warning;
    private readonly ErrorProvider _errors;
    private readonly Dictionary<string, Control> _fields = [];
    private int _row = 1;

    private EditDialog(string heading, string description, int fields)
    {
        Text = heading + " | Stokora";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.White;
        ClientSize = new Size(470, 184 + fields * 56);
        _errors = new ErrorProvider(this) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        _layout = Theme.Layout(1, fields + 3);
        _layout.Padding = new Padding(24, 20, 24, 16);
        Theme.Columns(_layout, -100);
        Theme.Rows(_layout, [64, .. Enumerable.Repeat(56, fields), -100, 45]);

        var header = Theme.Layout(1, 2);
        Theme.Rows(header, 31, -100);
        header.Controls.Add(Theme.Label(heading, 17, true), 0, 0);
        var subtitle = Theme.Label(description, 9, color: Theme.Muted);
        subtitle.AutoSize = false;
        subtitle.Dock = DockStyle.Fill;
        header.Controls.Add(subtitle, 0, 1);
        _layout.Controls.Add(header, 0, 0);
        _warning = Theme.Label("", 9.5f, true, Theme.Red);
        _warning.AutoSize = false;
        _warning.Dock = DockStyle.Fill;
        _warning.TextAlign = ContentAlignment.MiddleLeft;
        _layout.Controls.Add(_warning, 0, fields + 1);
        Controls.Add(_layout);
    }

    private void Add(string name, Control input)
    {
        var group = Theme.Layout(1, 2);
        group.Margin = new Padding(0, 0, 19, 0);
        Theme.Rows(group, 22, -100);
        group.Controls.Add(Theme.Label(name, 9.5f, true), 0, 0);
        input.Margin = Padding.Empty;
        input.Dock = DockStyle.Fill;
        input.AccessibleName = name;
        group.Controls.Add(input, 0, 1);
        _layout.Controls.Add(group, 0, _row++);
        _fields.Add(name, input);
        _errors.SetIconPadding(input, 4);
    }

    private void Finish(Action save)
    {
        var buttons = Theme.Flow(reverse: true);
        var apply = new ActionButton("Kaydet", 105, "check", "primary");
        var cancel = new ActionButton("Vazgeç", 96) { DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(apply);
        buttons.Controls.Add(cancel);
        _layout.Controls.Add(buttons, 0, _layout.RowCount - 1);
        AcceptButton = apply;
        CancelButton = cancel;
        apply.Click += (_, _) =>
        {
            apply.Enabled = false;
            _warning.Text = "";
            _errors.Clear();
            try
            {
                save();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException exception)
            {
                _warning.Text = exception.Message;
                if (exception.Field is not null && _fields.TryGetValue(exception.Field, out var field))
                {
                    _errors.SetError(field, exception.Message);
                    field.Focus();
                }
            }
            catch (Exception exception)
            {
                Diagnostics.Write("save", exception);
                _warning.Text = "İşlem kaydedilemedi. Biraz sonra tekrar deneyin.";
            }
            finally { apply.Enabled = true; }
        };
    }

    public static EditDialog Category(InventoryStore store, CategoryView? category)
    {
        var dialog = new EditDialog(category is null ? "Yeni kategori" : "Kategoriyi düzenle",
            "Ürünleri aynı stok grubu altında toplayın.", 1);
        var name = TextInput(category?.Name ?? "", 60);
        dialog.Add("Kategori adı", name);
        dialog.Finish(() => store.SaveCategory(category?.Id, name.Text));
        return dialog;
    }

    public static EditDialog Product(InventoryStore store, IReadOnlyList<CategoryView> categories, ProductView? product)
    {
        var dialog = new EditDialog(product is null ? "Yeni ürün" : "Ürünü düzenle",
            "Ürün kimliği, kategori ve stok eşikleri.", product is null ? 6 : 5);
        var name = TextInput(product?.Name ?? "", 100);
        var sku = TextInput(product?.Sku ?? "", 48);
        var category = Select(categories);
        if (product is not null)
            category.SelectedItem = categories.FirstOrDefault(item => item.Id == product.CategoryId);
        var limit = Number(product?.LowLimit ?? 5);
        var safety = Number(product?.SafetyStock ?? 0);
        dialog.Add("Ürün adı", name);
        dialog.Add("SKU", sku);
        dialog.Add("Kategori", category);
        dialog.Add("Alt sınır", limit);
        dialog.Add("Güvenlik stoku", safety);
        NumericUpDown? opening = null;
        if (product is null)
        {
            opening = Number(0);
            dialog.Add("Açılış stoku", opening);
        }
        dialog.Finish(() => store.SaveProduct(product?.Id, new ProductInput(name.Text, sku.Text,
            (category.SelectedItem as CategoryView)?.Id ?? 0, (int)limit.Value, (int)safety.Value, (int)(opening?.Value ?? 0))));
        return dialog;
    }

    public static EditDialog Movement(InventoryStore store, IReadOnlyList<ProductView> products, int? initial)
    {
        var request = Guid.NewGuid();
        var dialog = new EditDialog("Yeni stok hareketi", "Mal kabul, satış, iade veya sayım düzeltmesi kaydedin.", 5);
        var product = Select(products.Where(item => !item.Archived).ToArray());
        if (initial.HasValue && products.FirstOrDefault(item => item.Id == initial && !item.Archived) is { } selected)
            product.SelectedItem = selected;
        MovementKind[] kinds = [MovementKind.Receipt, MovementKind.Sale, MovementKind.Return, MovementKind.Increase, MovementKind.Decrease];
        var kind = Select(kinds.Select(item => InventoryRules.MovementLabel(item)).ToArray());
        var quantity = Number(1);
        var date = DayPicker(store.Today);
        date.MaxDate = date.Value;
        var note = TextInput("", 240);
        dialog.Add("Ürün", product);
        dialog.Add("Hareket türü", kind);
        dialog.Add("Adet", quantity);
        dialog.Add("Tarih", date);
        dialog.Add("İşlem notu", note);
        dialog.Finish(() => store.Record(new MovementInput(
            (product.SelectedItem as ProductView)?.Id ?? throw new RuleException("Bir ürün seçin.", "Ürün"),
            kinds[kind.SelectedIndex], (int)quantity.Value, DateOnly.FromDateTime(date.Value), note.Text, request)));
        return dialog;
    }

    public static TextBox TextInput(string value, int length) => new()
    {
        Text = value, MaxLength = length, Font = Theme.Font(10.5f), BorderStyle = BorderStyle.FixedSingle,
        Margin = new Padding(0, 5, 8, 0)
    };

    public static ComboBox Select<T>(IEnumerable<T> items)
    {
        var input = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Font(10),
            Margin = new Padding(0, 5, 8, 0), IntegralHeight = false, MaxDropDownItems = 12
        };
        input.Items.AddRange(items.Cast<object>().ToArray());
        if (input.Items.Count > 0) input.SelectedIndex = 0;
        return input;
    }

    public static DateTimePicker DayPicker(DateOnly day) => new()
    {
        Value = day.ToDateTime(TimeOnly.MinValue), Format = DateTimePickerFormat.Custom,
        CustomFormat = "dd.MM.yyyy", Font = Theme.Font(10), Margin = new Padding(0, 5, 8, 0)
    };

    private static NumericUpDown Number(int value) => new()
    {
        Font = Theme.Font(10.5f), Minimum = 0, Maximum = InventoryRules.MaxQuantity,
        Value = value, ThousandsSeparator = true, TextAlign = HorizontalAlignment.Left
    };

    protected override void Dispose(bool disposing) { if (disposing) _errors.Dispose(); base.Dispose(disposing); }
}
