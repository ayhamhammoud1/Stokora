using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal sealed partial class WelcomeForm : Form
{
    private readonly string _folder;
    private readonly IAuthSessionService _authSession;
    private bool _register;
    private bool _busy;
    private string _name = "";

    internal WelcomeForm(string folder, IAuthSessionService authSession)
    {
        _folder = folder;
        _authSession = authSession;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200, 760);
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(780, 635);
        Text = Words.Get("Stokora | Envanter Yönetimi");
        BackColor = Theme.Canvas;
        Shown += StartShop;
    }

    private void Redraw()
    {
        SuspendLayout();
        foreach (var old in Controls.Cast<Control>().ToArray()) old.Dispose();
        Appearance.EnsureSkin();
        Text = Words.Get("Stokora | Envanter Yönetimi");
        BackColor = Theme.Canvas;
        var split = Theme.Layout(2, 1);
        split.RightToLeft = Appearance.Direction;
        Theme.Columns(split, -37, -63);
        var brand = Theme.Layout(1, 6);
        brand.BackColor = Theme.Night;
        brand.Padding = new Padding(30, 32, 30, 30);
        Theme.Rows(brand, -39, 92, 66, 64, 145, -61);
        var emblem = new InventoryMark { Width = 78, Height = 78, Margin = Padding.Empty };
        brand.Controls.Add(emblem, 0, 1);
        brand.Controls.Add(Theme.Label(Words.Get("Stokora"), 31, true, Color.White), 0, 2);
        brand.Controls.Add(Theme.Label(Words.Get("Envanter Yönetimi"), 13, false, Theme.NightMuted), 0, 3);
        var guide = Theme.Label(Words.Get("Günlük giriş ve satışları kaydedin. Eksilen ürünleri ve haftalık alım önerisini görün."), 12, color: Theme.NightMuted);
        guide.AutoSize = false;
        guide.Dock = DockStyle.Fill;
        brand.Controls.Add(guide, 0, 4);
        split.Controls.Add(brand, 0, 0);

        var outer = Theme.Layout(1, 3);
        outer.Padding = new Padding(35, 17, 35, 16);
        Theme.Rows(outer, 44, -100, 43);
        outer.Controls.Add(Appearance.Picker(_folder, Redraw), 0, 0);
        var card = new Card { Margin = new Padding(0, 10, 0, 5) };
        var panel = Theme.Layout(1, 10);
        Theme.Rows(panel, 49, 54, 26, 47, 26, 47, _register ? 65 : 0, -100, 45, 41);
        panel.Controls.Add(Theme.Label(Words.Get(_register ? "Hesap aç" : "Mağazana giriş yap"), 21, true), 0, 0);
        var summary = Theme.Label(Words.Get(_register && File.Exists(Path.Combine(_folder, "magaza.db"))
            ? "İlk hesabın mevcut mağaza verilerine erişir." : "Hesabın ve mağaza verilerin bu bilgisayarda saklanır."), 10, color: Theme.Muted);
        summary.AutoSize = false;
        summary.Dock = DockStyle.Fill;
        panel.Controls.Add(summary, 0, 1);
        var username = EditDialog.TextInput(_name, 40);
        username.Name = "Username";
        username.TextChanged += (_, _) => _name = username.Text;
        var password = EditDialog.TextInput("", 256);
        password.Name = "Password";
        password.UseSystemPasswordChar = true;
        AddField(2, "Kullanıcı adı", username);
        AddField(4, "Parola", password);
        var confirm = EditDialog.TextInput("", 256);
        confirm.Name = "Confirm";
        confirm.UseSystemPasswordChar = true;
        if (_register)
        {
            var group = Theme.Layout(1, 2);
            Theme.Rows(group, 26, -100);
            group.Controls.Add(Theme.Label(Words.Get("Parolayı doğrula"), 10, true), 0, 0);
            confirm.Dock = DockStyle.Top;
            confirm.AccessibleName = Words.Get("Parolayı doğrula");
            group.Controls.Add(confirm, 0, 1);
            panel.Controls.Add(group, 0, 6);
        }
        else confirm.Dispose();
        var error = Theme.Label("", 10, true, Theme.Red);
        error.Name = "Error";
        error.Dock = DockStyle.Fill;
        error.AutoSize = false;
        panel.Controls.Add(error, 0, 7);
        var submit = new Design.StoreCommand(Words.Get(_register ? "Hesap aç" : "Giriş yap"), 180, "right", "primary")
        { Name = "Submit", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 3) };
        submit.Click += async (_, _) =>
        {
            if (_busy) return;
            var name = username.Text;
            var secret = password.Text;
            if (_register && secret != confirm.Text) { error.Text = Words.Get("Parolalar eşleşmiyor."); return; }
            _busy = true;
            split.Enabled = false;
            UseWaitCursor = true;
            try
            {
                await (_register
                    ? _authSession.RegisterAsync(name, secret, name)
                    : _authSession.SignInAsync(name, secret));
                DialogResult = DialogResult.OK;
            }
            catch (RuleException ex) { error.Text = ex.Message; }
            catch (UnauthorizedAccessException) { error.Text = UiCopy.UnauthorizedLogin; }
            catch (Exception ex) { Diagnostics.Write("account", ex); error.Text = Words.Get("Hesap açılamadı. Tekrar deneyin."); }
            finally { _busy = false; split.Enabled = true; UseWaitCursor = false; }
        };
        panel.Controls.Add(submit, 0, 8);
        var toggle = new Design.StoreCommand(Words.Get(_register ? "Giriş yap" : "Yeni hesap"), 200, kind: "link")
        { Name = "Toggle", Dock = DockStyle.Fill };
        toggle.Click += (_, _) => { _register = !_register; Redraw(); };
        panel.Controls.Add(toggle, 0, 9);
        card.Controls.Add(panel);
        outer.Controls.Add(card, 0, 1);
        var demo = new Design.StoreCommand(Words.Get("Demoyu aç"), 240, "box") { Name = "Demo", Dock = DockStyle.Fill, Margin = Padding.Empty };
        demo.Click += async (_, _) =>
        {
            if (_busy) return;
            _busy = true;
            split.Enabled = false;
            UseWaitCursor = true;
            try
            {
                await _authSession.StartDemoSessionAsync();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { Diagnostics.Write("demo-start", ex); error.Text = Words.Get("Hesap açılamadı. Tekrar deneyin."); }
            finally { _busy = false; split.Enabled = true; UseWaitCursor = false; }
        };
        outer.Controls.Add(demo, 0, 2);
        split.Controls.Add(outer, 1, 0);
        Controls.Add(split);
        AcceptButton = submit;
        ResumeLayout(true);

        void AddField(int row, string key, TextBox input)
        {
            panel.Controls.Add(Theme.Label(Words.Get(key), 10, true), 0, row);
            input.Dock = DockStyle.Top;
            input.AccessibleName = Words.Get(key);
            panel.Controls.Add(input, 0, row + 1);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy) e.Cancel = true;
        base.OnFormClosing(e);
    }

    private sealed class InventoryMark : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var size = Math.Min(Width, Height);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Theme.Fill(e.Graphics, new Rectangle(0, 0, size, size), size * .22f, Theme.Primary);
            AtelierMark.Draw(e.Graphics, 0, 0, size);
        }
    }
}
