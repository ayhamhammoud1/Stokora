using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using DevExpress.XtraEditors;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class WelcomeForm : XtraForm
{
    private readonly string _folder;
    private readonly IAuthSessionService _authSession;
    private readonly Func<MainForm> _prepareDashboard;
    private readonly LoginSurface _face = new();
    private readonly MarketScene _scene;
    private readonly TextEdit _user, _password, _confirm;
    private readonly LoginButton _eye = new("Eye",3), _submit = new("Submit",4),
        _toggle = new("Toggle",5), _demo = new("Demo",6), _mode = new("Mode",7);
    private readonly LoginButton[] _langs = [new("ar",8),new("tr",9),new("en",10)];
    private bool _busy, _register;

    internal WelcomeForm(string folder, IAuthSessionService authSession, Func<MainForm> prepareDashboard)
    {
        _folder = folder;
        _authSession = authSession;
        _prepareDashboard = prepareDashboard;
        var windowIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon = windowIcon;
        Disposed += (_, _) => windowIcon?.Dispose();
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200,730);
        MinimumSize = new Size(780,530);
        WindowState = FormWindowState.Maximized;
        _user = _face.AddField("Username",0);
        _password = _face.AddField("Password",1);
        _confirm = _face.AddField("Confirm",2);
        _face.Controls.AddRange([_eye,_submit,_toggle,_demo,_mode,.._langs]);
        _scene = new MarketScene(_face);
        Controls.Add(_scene);
        _face.SizeChanged += (_,_) => Arrange();
        _mode.Click += (_,_) => Change(Desktop.Appearance.Current with { Dark = !LoginPalette.Dark });
        foreach (var button in _langs)
        {
            button.Text = button.Name == "ar" ? "ع" : button.Name.ToUpperInvariant();
            button.Click += (_,_) => Change(Desktop.Appearance.Current with { Language = button.Name });
        }
        _eye.Click += (_,_) => { Mask(!_password.Properties.UseSystemPasswordChar); _password.Focus(); };
        _toggle.Click += (_,_) =>
        {
            _register = !_register;
            _password.Text = _confirm.Text = _face.Message = "";
            Mask(true);
            Arrange();
            _user.Focus();
        };
        _submit.Click += async (_,_) => await EnterStore(false);
        _demo.Click += async (_,_) => await EnterStore(true);
        AcceptButton = _submit;
        KeyPreview = true;
        Arrange();
        _scene.Start();
        Shown += (_,_) => { _scene.Play(); if (_face.Visible) _user.Focus(); };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Consume only the key press that skips the opening intro so Enter never submits an empty form.
        if (_scene.SkipIntro()) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Mask(bool hide)
    {
        _password.Properties.UseSystemPasswordChar = hide;
        _confirm.Properties.UseSystemPasswordChar = hide;
        _eye.Tag = !hide;
        _eye.AccessibleName = hide ? Pick("إظهار كلمة المرور","Parolayı göster","Show password")
            : Pick("إخفاء كلمة المرور","Parolayı gizle","Hide password");
        _eye.Invalidate();
    }

    private void Change(Appearance next)
    {
        if (_busy || next == Desktop.Appearance.Current) return;
        Mask(true);
        using var wave = next.Dark != LoginPalette.Dark && ThemeTokens.AnimationsEnabled ? ThemeWave.Capture(_mode) : null;
        try
        {
            Desktop.Appearance.Save(_folder,next);
            Desktop.Appearance.EnsureSkin();
            _face.Message = "";
            Arrange();
            wave?.Reveal(next.Dark);
        }
        catch(Exception ex)
        {
            Diagnostics.Write("preferences",ex);
            ShowError(Pick("تعذر حفظ الإعدادات","Ayarlar kaydedilemedi","Could not save preferences"));
        }
    }

    private void Arrange()
    {
        int w = _face.Width, h = _face.Height;
        if (w < 150 || h < 150) return;
        Text = Words.Get("Stokora | Envanter Yönetimi");
        _face.SuspendLayout();
        _face.BackColor = _scene.BackColor = LoginPalette.Canvas;
        using var shape = Theme.Rounded(_face.ClientRectangle,h*.025f);
        var previousRegion = _face.Region;
        _face.Region = new Region(shape);
        previousRegion?.Dispose();
        float s = Math.Min(h/578f,w/620f);
        int P(float value) => (int)Math.Round(value*s);
        int width = Math.Min(w-P(54),Math.Max(P(442),(int)(w*.535)));
        int offset = (h-P(578))/2;
        Rectangle Row(int y,int height) => new((w-width)/2,offset+P(y),width,P(height));
        var body = LoginPalette.Pixels(this,Math.Max(13,18*s));
        var bold = LoginPalette.Pixels(this,Math.Max(13,17*s),true);
        _face.Font = body;
        int key = Math.Max(29,P(42));
        _mode.Bounds = new(P(15),P(12),key,key);
        _mode.AccessibleName = Words.Get(LoginPalette.Dark ? "Gündüz" : "Gece");
        for (int i=0;i<3;i++)
        {
            _langs[i].Bounds = new(w-P(15)-(3-i)*key,P(12),key,key);
            _langs[i].Font = LoginPalette.Pixels(this,Math.Max(12,15*s),true);
        }
        _face.Brand = Row(_register ? 73 : 126,47);
        _face.Motto = Row(_register ? 125 : 174,32);
        _face.Caption = _register ? Pick("إنشاء حساب على هذا الكمبيوتر","Bu bilgisayarda hesap aç","Create an account on this computer")
            : Pick("مخزونك ومبيعاتك وأرباحك في مكان واحد","Stok, satış ve kâr tek yerde","Stock, sales and profit in one place");
        int start = _register ? 168 : 216;
        var password = Row(start+58,46);
        _face.Place(_user,Row(start,46),Words.Get("Kullanıcı adı"),body);
        _face.Place(_password,password,Words.Get("Parola"),body);
        _confirm.Visible = _register;
        if (_register) _face.Place(_confirm,Row(start+116,46),Words.Get("Parolayı doğrula"),body);
        else _confirm.Tag = null;
        int eye = P(39);
        _eye.Bounds = new(Desktop.Appearance.Arabic ? password.Left+P(10) : password.Right-eye-P(10),password.Top+P(4),eye,eye);
        _eye.BackColor = LoginPalette.Well;
        Mask(_password.Properties.UseSystemPasswordChar);
        int y = _register ? 348 : 335;
        _submit.Bounds = Row(y,49);
        _submit.Text = Words.Get(_register ? "Hesap aç" : "Giriş yap");
        _submit.Font = LoginPalette.Pixels(this,Math.Max(14,20*s),true);
        _toggle.Bounds = Row(y+55,39);
        _toggle.Text = _register ? Words.Get("Giriş yap") : Pick("إنشاء حساب","Yeni hesap","Create account");
        _toggle.Font = _demo.Font = bold;
        _face.Divider = Row(y+96,1).Top;
        _demo.Bounds = Row(y+98,42);
        _demo.Text = Pick("استكشف متجر التدريب","Demo mağazayı keşfet","Explore the demo store");
        _face.Error = new(5,Row(y+144,28).Y,w-10,P(30));
        _face.ResumeLayout();
        _scene.Invalidate(true);
    }

    private void ShowError(string text)
    {
        _face.Message = text;
        _face.Invalidate();
    }

    private async Task EnterStore(bool demo)
    {
        if (_busy) return;
        Mask(true);
        if (!demo && _register && _password.Text != _confirm.Text)
        {
            ShowError(Words.Get("Parolalar eşleşmiyor."));
            return;
        }
        _busy = UseWaitCursor = true;
        _face.Enabled = false;
        try
        {
            if (demo) await _authSession.StartDemoSessionAsync();
            else if (_register) await _authSession.RegisterAsync(_user.Text,_password.Text,_user.Text);
            else await _authSession.SignInAsync(_user.Text,_password.Text);
            _password.Text = _confirm.Text = "";
            await OpenMarketAsync();
            DialogResult = DialogResult.OK;
        }
        catch (RuleException ex) { ShowError(ex.Message); }
        catch (UnauthorizedAccessException) { ShowError(UiCopy.UnauthorizedLogin); }
        catch (Exception ex) { Diagnostics.Write("account",ex); ShowError(Words.Get("Hesap açılamadı. Tekrar deneyin.")); }
        finally { _busy = UseWaitCursor = false; _face.Enabled = true; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy) e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_face.IsDisposed)
        {
            _face.Region = null;
        }
        base.Dispose(disposing);
    }
    // Build the authorized dashboard only once. The transition uses the current
    // role's actual client area, in memory, without capturing any other window.
    private async Task OpenMarketAsync()
    {

        await Task.Yield();
        Desktop.Appearance.Load(_folder);
        MainForm? dashboard = null;
        try
        {
            dashboard = _prepareDashboard();
            dashboard.StartPosition = FormStartPosition.Manual;
            dashboard.Bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            dashboard.WindowState = WindowState == FormWindowState.Minimized ? FormWindowState.Normal : WindowState;
            if (!ThemeTokens.AnimationsEnabled || WindowState == FormWindowState.Minimized) return;
            dashboard.Opacity = 0;
            dashboard.Show();
            await Task.WhenAny(dashboard.FirstOverview, Task.Delay(700));
            if (dashboard.IsDisposed) return;
            using var image = ThemeWave.Snapshot(dashboard);
            if (image is null) return;
            await _scene.OpenAsync(image);
        }
        catch (Exception ex)
        {
            // Failure to render the transition never invalidates an authorized session.
            Diagnostics.Write("market-transition", ex);
        }
        finally
        {

            if (dashboard is { IsDisposed: false })
            {
                dashboard.Hide();
                dashboard.Opacity = 1;
            }
        }
    }
}
