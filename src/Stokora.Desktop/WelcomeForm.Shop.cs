using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Stokora.Core;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal sealed partial class WelcomeForm
{
    private static readonly string[] Scenes = ["counter.jpg", "shop.jpg", "stock.jpg"];
    private static bool _playedIntro;
    private readonly bool _classic = Environment.GetCommandLineArgs().Contains("--classic-shop", StringComparer.Ordinal);
    private WebView2? _shop;
    private bool _shown, _fallingBack;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class Request
    {
        public string? Type { get; set; }
        public string? Language { get; set; }
        public bool Dark { get; set; }
        public string Name { get; set; } = "";
        public string Password { get; set; } = "";
        public int Scene { get; set; }
        public bool Matches { get; set; }
    }

    private async void StartShop(object? sender, EventArgs e)
    {
        try
        {
            var view = _shop = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Theme.Canvas,
                CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(_folder, "LoginView"),
                    IsInPrivateModeEnabled = true
                }
            };
            Controls.Add(view);
            WatchStartup();
            await view.EnsureCoreWebView2Async();
            if (IsDisposed || _fallingBack) return;
            var browser = view.CoreWebView2;
            var settings = browser.Settings;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.AreHostObjectsAllowed = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.IsGeneralAutofillEnabled = false;
            settings.IsPasswordAutosaveEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsPinchZoomEnabled = false;
            // NavigateToString can report the initial document as a data URI.
            // Only the single host-initiated load is allowed.
            bool initial = true;
            browser.NavigationStarting += (_, args) =>
            {
                args.Cancel = !initial || args.IsUserInitiated || args.IsRedirected ||
                    !(args.Uri == "about:blank" || args.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase));
                initial = false;
            };
            browser.NewWindowRequested += (_, args) => args.Handled = true;
            browser.ProcessFailed += (_, args) =>
            {
                if (args.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                    or CoreWebView2ProcessFailedKind.RenderProcessExited)
                    UseNative(new InvalidOperationException());
            };
            browser.WebMessageReceived += Receive;
            if (!_classic)
            {
                browser.NavigateToString(ReadResource("Atelier.html")
                    .Replace("__BACK__", ColorTranslator.ToHtml(Theme.Canvas)));
                return;
            }
            if (!Environment.GetCommandLineArgs().Contains("--lightweight", StringComparer.Ordinal))
            {
                try { await browser.AddScriptToExecuteOnDocumentCreatedAsync(ReadResource("three.min.js")); }
                catch (Exception ex) { Diagnostics.Write("shop-3d", ex); }
            }
            if (IsDisposed || _fallingBack) return;
            browser.NavigateToString(ReadResource("Login.html")
                .Replace("/*__CLASSIC_SHOP__*/", ReadResource("ClassicShop.js"))
                .Replace("/*__THREE_SHOP__*/", ReadResource("ThreeShop.js"))
                .Replace("__BACK__", ColorTranslator.ToHtml(Theme.Canvas)));
        }
        catch (Exception ex) { UseNative(ex); }
    }

    private static string ReadResource(string name)
    {
        using var stream = typeof(WelcomeForm).Assembly.GetManifestResourceStream("Stokora." + name);
        using var reader = new StreamReader(stream!);
        return reader.ReadToEnd();
    }

    private static byte[] Photo(string name)
    {
        using var stream = typeof(WelcomeForm).Assembly.GetManifestResourceStream("Stokora." + name)
            ?? throw new InvalidOperationException("Missing login image.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private int SavedScene()
    {
        var path = Path.Combine(_folder, "login-scene.txt");
        try
        {
            if (File.Exists(path) && int.TryParse(File.ReadAllText(path), out var index)
                && (uint)index < Scenes.Length) return index;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Diagnostics.Write("scene-load", ex); }
        return 0;
    }

    private async void WatchStartup()
    {
        await Task.Delay(TimeSpan.FromSeconds(10));
        if (!_shown) UseNative(new TimeoutException());
    }

    private void UseNative(Exception error)
    {
        if (_fallingBack || IsDisposed || Disposing || !IsHandleCreated || DialogResult != DialogResult.None) return;
        _fallingBack = true;
        Diagnostics.Write("login-view", error);
        // Leave the WebView callback before disposing its controller.
        BeginInvoke(async () =>
        {
            while (_busy && !IsDisposed) await Task.Delay(50);
            if (IsDisposed || DialogResult != DialogResult.None) return;
            _shop?.Dispose();
            _shop = null;
            Appearance.Load(_folder);
            Redraw();
        });
    }

    private void Send(object reply) =>
        _shop!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(reply));

    private async void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_busy || _fallingBack || IsDisposed || e.Source != "about:blank" || DialogResult != DialogResult.None) return;
        try
        {
            var request = JsonSerializer.Deserialize<Request>(e.WebMessageAsJson, JsonOptions);
            if (request == null) return;
            var current = Appearance.Current;
            switch (request.Type)
            {
                case "ready":
                    Send(new { type = "init", language = current.Language, dark = current.Dark,
                        existing = File.Exists(Path.Combine(_folder, "magaza.db")),
                        animate = ThemeTokens.AnimationsEnabled, intro = !_playedIntro, scene = SavedScene(),
                        photos = _classic ? null : Scenes.Select(Photo).ToArray() });
                    return;
                case "scene" when _shown && !_classic && (uint)request.Scene < Scenes.Length:
                    try
                    {
                        Directory.CreateDirectory(_folder);
                        File.WriteAllText(Path.Combine(_folder, "login-scene.txt"), request.Scene.ToString());
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { Diagnostics.Write("scene-save", ex); }
                    return;
                case "shown":
                    _shown = true;
                    _playedIntro = true;
                    return;
                case "style" when request.Language != null && Appearance.Languages.Contains(request.Language):
                    try
                    {
                        Appearance.Save(_folder, new(request.Language, request.Dark));
                        Text = Words.Get("Stokora | Envanter Yönetimi");
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Diagnostics.Write("preferences-save", ex);
                        Send(new { type = "styleError", language = current.Language, dark = current.Dark,
                            message = Words.Get("Tercihler kaydedilemedi.") });
                    }
                    return;
                case "demo" when _shown:
                    await StartDemoFromShopAsync();
                    return;
                case "register" or "signin" when _shown:
                    await Authenticate(request);
                    return;
            }
        }
        catch (Exception ex) { UseNative(ex); }
    }

    private async Task StartDemoFromShopAsync()
    {
        _busy = true;
        try
        {
            await _authSession.StartDemoSessionAsync();
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Diagnostics.Write("demo-start", ex);
            Send(new { type = "error", message = Words.Get("Hesap açılamadı. Tekrar deneyin.") });
        }
        finally { _busy = false; }
    }

    private async Task Authenticate(Request request)
    {
        // WebView callbacks may run under the culture captured at startup.
        Appearance.Load(_folder);
        _register = request.Type == "register";
        _name = request.Name;
        if (_register && !request.Matches)
        {
            Send(new { type = "error", message = Words.Get("Parolalar eşleşmiyor.") });
            return;
        }
        _busy = true;
        try
        {
            await (_register
                ? _authSession.RegisterAsync(_name, request.Password, _name)
                : _authSession.SignInAsync(_name, request.Password));
            DialogResult = DialogResult.OK;
        }
        catch (RuleException ex) { Send(new { type = "error", message = ex.Message }); }
        catch (UnauthorizedAccessException) { Send(new { type = "error", message = UiCopy.UnauthorizedLogin }); }
        catch (Exception ex)
        {
            Diagnostics.Write("account", ex);
            Send(new { type = "error", message = Words.Get("Hesap açılamadı. Tekrar deneyin.") });
        }
        finally { _busy = false; }
    }
}
