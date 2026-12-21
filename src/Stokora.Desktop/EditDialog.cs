using Stokora.Desktop.Design;
using ComboBox = System.Windows.Forms.ComboBox;
using DevExpress.XtraEditors;
using LookUpColumnInfo = DevExpress.XtraEditors.Controls.LookUpColumnInfo;
using Stokora.Core;
using Stokora.Data;

namespace Stokora.Desktop;

internal sealed class EditDialog : XtraForm
{
    private readonly TableLayoutPanel _layout;
    private readonly Label _warning;
    private readonly ErrorProvider _errors;
    private readonly Dictionary<string, Control> _fields = [];
    private int _row = 1;

    private EditDialog(string heading, string description, int fields)
    {
        Text = heading + " | " + Words.Get("Stokora");
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        RightToLeft = Stokora.Desktop.Appearance.Direction;
        RightToLeftLayout = Stokora.Desktop.Appearance.Arabic;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        ClientSize = new Size(530, 206 + fields * 62);
        _errors = new ErrorProvider(this) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        _layout = Theme.Layout(1, fields + 3);
        _layout.Padding = new Padding(24, 20, 24, 16);
        Theme.Columns(_layout, -100);
        Theme.Rows(_layout, [82, .. Enumerable.Repeat(62, fields), -100, 45]);

        var header = new WorkspaceBanner(heading, description);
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
        var apply = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 100) { DialogResult = DialogResult.Cancel };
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
                if (exception.Field is not null && _fields.TryGetValue(Words.Get(exception.Field), out var field))
                {
                    _errors.SetError(field, exception.Message);
                    field.Focus();
                }
            }
            catch (Exception exception)
            {
                Diagnostics.Write("save", exception);
                _warning.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin.");
            }
            finally { apply.Enabled = true; }
        };
    }

    public static EditDialog Category(InventoryStore store, CategoryView? category, string? original = null)
    {
        var dialog = new EditDialog(category is null ? Words.Get("Yeni kategori") : Words.Get("Kategoriyi düzenle"),
            Words.Get("Ürünleri aynı stok grubu altında toplayın."), 1);
        var name = Editor(category?.Name ?? "", 60);
        dialog.Add(Words.Get("Kategori adı"), name);
        dialog.Finish(() => store.SaveCategory(category?.Id, name.Text == category?.Name ? original ?? name.Text : name.Text));
        return dialog;
    }

    public static EditDialog Product(InventoryStore store, IReadOnlyList<CategoryView> categories, ProductView? product, string? original = null)
    {
        var dialog = new EditDialog(product is null ? Words.Get("Yeni ürün") : Words.Get("Ürünü düzenle"),
            Words.Get("Ürün kimliği, kategori ve stok eşikleri."), product is null ? 6 : 5);
        var name = Editor(product?.Name ?? "", 100);
        var sku = Editor(product?.Sku ?? "", 48);
        var category = new LookUpEdit();
        category.Properties.AutoHeight = false;
        category.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        category.Properties.Appearance.ForeColor = Theme.Ink;
        category.Properties.Appearance.Options.UseBackColor = true;
        category.Properties.Appearance.Options.UseForeColor = true;
        category.Properties.AppearanceDropDown.BackColor = Theme.Surface;
        category.Properties.AppearanceDropDown.ForeColor = Theme.Ink;
        category.Properties.AppearanceDropDown.Options.UseBackColor = true;
        category.Properties.AppearanceDropDown.Options.UseForeColor = true;
        category.Properties.DataSource = categories.ToArray();
        category.Properties.DisplayMember = nameof(CategoryView.Name);
        category.Properties.ValueMember = nameof(CategoryView.Id);
        category.Properties.Columns.Add(new LookUpColumnInfo(nameof(CategoryView.Name), Words.Get("Kategori")));
        category.Properties.ShowHeader = false;
        category.Properties.ShowFooter = false;
        category.Properties.NullText = Words.Get("Kategori");
        category.EditValue = product?.CategoryId ?? categories.FirstOrDefault()?.Id;
        var limit = Number(product?.LowLimit ?? 5);
        var safety = Number(product?.SafetyStock ?? 0);
        dialog.Add(Words.Get("Ürün adı"), name);
        dialog.Add(Words.Get("SKU"), sku);
        dialog.Add(Words.Get("Kategori"), category);
        dialog.Add(Words.Get("Alt sınır"), limit);
        dialog.Add(Words.Get("Güvenlik stoku"), safety);
        SpinEdit? opening = null;
        if (product is null)
        {
            opening = Number(0);
            dialog.Add(Words.Get("Açılış stoku"), opening);
        }
        dialog.Finish(() => store.SaveProduct(product?.Id, new ProductInput(name.Text == product?.Name ? original ?? name.Text : name.Text, sku.Text,
            category.EditValue as int? ?? 0, (int)limit.Value, (int)safety.Value, (int)(opening?.Value ?? 0))));
        return dialog;
    }

    public static EditDialog Movement(InventoryStore store, IReadOnlyList<ProductView> products, int? initial, MovementKind? preferred = null)
    {
        var request = Guid.NewGuid();
        var dialog = new EditDialog(Words.Get("Yeni stok hareketi"), Words.Get("Mal kabul, satış, iade veya sayım düzeltmesi kaydedin."), 5);
        var product = Choices(products.Where(item => !item.Archived).ToArray());
        if (initial.HasValue && products.FirstOrDefault(item => item.Id == initial && !item.Archived) is { } selected)
            product.SelectedItem = selected;
        var kinds = Enum.GetValues<MovementKind>().Where(store.Allows).ToArray();
        if (kinds.Length == 0 || (preferred.HasValue && !kinds.Contains(preferred.Value)))
            throw new UnauthorizedAccessException();
        var kind = Choices(kinds.Select(item => InventoryRules.MovementLabel(item)).ToArray());
        if (preferred.HasValue) kind.SelectedIndex = Array.IndexOf(kinds, preferred.Value);
        var quantity = Number(1);
        var date = new DateEdit { DateTime = store.Today.ToDateTime(TimeOnly.MinValue) };
        date.Properties.MaxValue = date.DateTime;
        date.Properties.AutoHeight = false;
        date.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        date.Properties.ShowClear = false;
        date.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        date.Properties.Appearance.ForeColor = Theme.Ink;
        date.Properties.Appearance.Options.UseBackColor = true;
        date.Properties.Appearance.Options.UseForeColor = true;
        var note = Editor("", 240);
        dialog.Add(Words.Get("Ürün"), product);
        dialog.Add(Words.Get("Hareket türü"), kind);
        dialog.Add(Words.Get("Adet"), quantity);
        dialog.Add(Words.Get("Tarih"), date);
        dialog.Add(Words.Get("İşlem notu"), note);
        dialog.Finish(() => store.Record(new MovementInput(
            (product.SelectedItem as ProductView)?.Id ?? throw new RuleException(Words.Get("Bir ürün seçin."), Words.Get("Ürün")),
            kinds[kind.SelectedIndex], (int)quantity.Value, DateOnly.FromDateTime(date.DateTime), note.Text, request)));
        return dialog;
    }

    internal static ComboBoxEdit Choices<T>(IEnumerable<T> items) where T : notnull
    {
        var input = new ComboBoxEdit { Margin = new Padding(0, 4, 8, 0) };
        input.Properties.AutoHeight = false;
        input.Height = 34;
        input.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        input.Properties.Appearance.Font = Theme.Font(9.5f);
        input.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        input.Properties.Appearance.ForeColor = Theme.Ink;
        input.Properties.Items.AddRange(items.Cast<object>().ToArray());
        if (input.Properties.Items.Count > 0) input.SelectedIndex = 0;
        return input;
    }

    internal static TextEdit Editor(string text, int length)
    {
        var input = new TextEdit { Text = text, Margin = new Padding(0, 4, 8, 0), Height = 32 };
        input.Properties.MaxLength = length;
        input.Properties.AutoHeight = false;
        input.Height = 34;
        input.Properties.Appearance.Font = Theme.Font();
        input.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        input.Properties.Appearance.ForeColor = Theme.Ink;
        return input;
    }

    public static TextBox TextInput(string value, int length) => new()
    {
        ForeColor = Theme.Ink, BackColor = Theme.Surface, Text = value, MaxLength = length, Font = Theme.Font(10.5f), BorderStyle = BorderStyle.FixedSingle,
        Margin = new Padding(0, 5, 8, 0)
    };

    public static ComboBox Select<T>(IEnumerable<T> items)
    {
        var input = new ComboBox
        {
            ForeColor = Theme.Ink, BackColor = Theme.Surface, FlatStyle = FlatStyle.Flat, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Font(10),
            Margin = new Padding(0, 5, 8, 0), IntegralHeight = false, MaxDropDownItems = 12
        };
        input.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawFixed;
        input.ItemHeight = input.Font.Height + 4;
        input.DrawItem += (_, args) =>
        {
            if (args.Index < 0) return;
            bool selected = args.State.HasFlag(DrawItemState.Selected);
            using var fill = new SolidBrush(selected ? Theme.VioletTint : Theme.Surface);
            args.Graphics.FillRectangle(fill, args.Bounds);
            var bounds = Rectangle.Inflate(args.Bounds, -3, 0);
            Theme.Text(args.Graphics, input.GetItemText(input.Items[args.Index]) ?? "", input.Font, bounds, Theme.Ink,
                Stokora.Desktop.Appearance.Arabic ? TextFormatFlags.Right : TextFormatFlags.Left);
        };
        input.Items.AddRange(items.Cast<object>().ToArray());
        if (input.Items.Count > 0) input.SelectedIndex = 0;
        return input;
    }

    private static SpinEdit Number(int value)
    {
        var input = new SpinEdit();
        input.Properties.AutoHeight = false;
        input.Properties.IsFloatValue = false;
        input.Properties.MinValue = 0;
        input.Properties.MaxValue = InventoryRules.MaxQuantity;
        input.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        input.Properties.Appearance.Font = Theme.Font(10);
        input.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        input.Properties.Appearance.ForeColor = Theme.Ink;
        input.Properties.Appearance.Options.UseBackColor = true;
        input.Properties.Appearance.Options.UseForeColor = true;
        input.Value = value;
        return input;
    }

    protected override void Dispose(bool disposing) { if (disposing) _errors.Dispose(); base.Dispose(disposing); }
}
