using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Stokora.Kurulum;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new KurulumFormu());
    }
}

// Kaynak koddan yerel kurulum. Çıktı klasörü her çalışmada yenidir.
internal sealed class KurulumFormu : Form
{
    readonly Label step = new(), heading = new(), info = new(), status = new();
    readonly Button next = new(), cancel = new(), open = new();
    readonly ProgressBar progress = new();
    readonly string source = AppContext.BaseDirectory;
    bool running, finished;
    string? exe;

    public KurulumFormu()
    {
        Text = "Stokora Kurulum";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96,96);
        ClientSize = new Size(630, 374);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.White;
        var purple = Color.FromArgb(80, 52, 184);
        var ink = Color.FromArgb(27, 27, 51);
        void Place(Control c, int x, int y, int width, int height, float size, bool bold = false)
        {
            c.SetBounds(x, y, width, height);
            c.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            c.ForeColor = ink;
            Controls.Add(c);
        }
        Place(step, 30, 24, 570, 28, 10, true);
        step.ForeColor = purple;
        Place(heading, 28, 65, 574, 50, 19, true);
        Place(info, 31, 122, 565, 92, 11);
        Place(progress, 32, 222, 566, 8, 9);
        Place(status, 30, 242, 570, 56, 10);
        Place(cancel, 271, 306, 126, 43, 10);
        Place(open, 31, 306, 147, 43, 10);
        open.Visible = false;
        open.Text = "Klasörü aç";
        open.FlatStyle = FlatStyle.Flat;
        Place(next, 409, 306, 189, 43, 10, true);
        next.FlatStyle = cancel.FlatStyle = FlatStyle.Flat;
        next.BackColor = purple;
        next.ForeColor = Color.White;
        cancel.FlatAppearance.BorderColor = Color.LightGray;
        cancel.Text = "Vazgeç";
        step.Text = "STOKORA     /     1   Hazırlık";
        heading.Text = "Stokora’yı bu bilgisayara kurun";
        info.Text = "Windows x64, .NET 10 SDK ve DevExpress WinForms 26.1.7 paketlerine erişim gerekir. İlk derlemede internet gerekebilir. Yalnızca güvendiğiniz proje kaynaklarını derleyin.";
        status.Text = "Uygulama kendi kullanıcı klasörünüze kurulur. Mevcut mağaza verilerine dokunulmaz.";
        next.Text = "Kurulumu başlat";
        cancel.Click += (_, _) => Close();
        next.Click += async (_, _) => await ContinueAsync();
        FormClosing += (_, e) => { if (running && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    private async Task ContinueAsync()
    {
        if (running) return;
        if (finished)
        {
            try { Process.Start(new ProcessStartInfo(exe!) { WorkingDirectory = Path.GetDirectoryName(exe)! }); Close(); }
            catch (Exception) { status.Text = "Başlatılamadı. Kurulum klasöründeki Stokora.exe dosyasını kontrol edin."; }
            return;
        }
        var project = Path.Combine(source, "src", "Stokora.Desktop", "Stokora.Desktop.csproj");
        if (!File.Exists(project) || !File.Exists(Path.Combine(source,"Stokora.slnx")))
        {
            status.Text = "Kaynak bulunamadı. Arşivi tamamen açın ve Setup.exe dosyasını Stokora.slnx ile aynı klasörde çalıştırın.";
            return;
        }
        running = true;
        next.Enabled = cancel.Enabled = false;
        heading.Text = "Uygulama derleniyor";
        step.Text = "STOKORA     /     2   Kurulum";
        info.Text = "Proje bağımlılıkları denetleniyor. Derleme bu bilgisayarda yapılır. Bu pencereyi işlem tamamlanana kadar açık tutun.";
        status.Text = "Kurulum sürüyor…";
        progress.Style = ProgressBarStyle.Marquee;
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Stokora", "NTP-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            var sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
            if (!File.Exists(sdk)) throw new InvalidOperationException();
            var start = new ProcessStartInfo(sdk) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = source };
            foreach (var a in new[] { "publish", project, "-c","Release","--no-self-contained","--artifacts-path",
                Path.Combine(target, ".build"), "-o", target }) start.ArgumentList.Add(a);
            using var build = Process.Start(start) ?? throw new InvalidOperationException();
            await build.WaitForExitAsync();
            exe = Path.Combine(target, "Stokora.exe");
            if (build.ExitCode != 0 || !File.Exists(exe)) throw new InvalidOperationException();
            // Only discard the freshly created, isolated intermediate build files.
            var buildFolder = Path.GetFullPath(Path.Combine(target, ".build"));
            if (Path.GetDirectoryName(buildFolder) == target && Directory.Exists(buildFolder))
                try { Directory.Delete(buildFolder, true); } catch (IOException) { }
            finished = true;
            progress.Value = 100;
            heading.Text = "Stokora kullanıma hazır";
            step.Text = "STOKORA     /     3   Tamamlandı";
            info.Text = "İlk açılışta TR seçeneğiyle Türkçe kullanabilirsiniz. Örnek verileri görmek için “Demo mağazayı keşfet” düğmesine tıklayın.";
            status.Text = "Sonraki açılışlar için kurulum klasöründeki Stokora.exe dosyasını kullanın.";
            open.Visible = true;
            open.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
                catch (Exception) { status.Text = "%LOCALAPPDATA%\\Programs\\Stokora\\" + Path.GetFileName(target); }
            };
            next.Text = "Stokora’yı aç";
            cancel.Text = "Kapat";
        }
        catch (Exception)
        {
            heading.Text = "Kurulum tamamlanamadı";
            info.Text = ".NET 10 SDK, internet ve DevExpress paket erişimini kontrol edin. Ayrıntılı hata için çözümü Visual Studio ile derleyin.";
            status.Text = "Mevcut kurulumlar ve mağaza verileri korunur.";
            next.Text = "Yeniden dene";
        }
        finally
        {
            progress.Style = ProgressBarStyle.Continuous;
            next.Enabled = cancel.Enabled = true;
            running = false;
        }
    }
}
