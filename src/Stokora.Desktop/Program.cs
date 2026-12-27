global using System.IO;
using Stokora.Core;
using Stokora.Data;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        try
        {
            var directDemo = args.Contains("--demo", StringComparer.Ordinal) && !args.Contains("--store", StringComparer.Ordinal);
            var lightweight = args.Contains("--lightweight", StringComparer.Ordinal);
            var dataOption = Array.IndexOf(args, "--data-dir");
            if (dataOption >= 0 && dataOption + 1 >= args.Length)
                throw new ArgumentException("--data-dir için bir klasör belirtilmelidir.");

            var folder = dataOption >= 0
                ? Path.GetFullPath(args[dataOption + 1])
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stokora-Market-Evaluation");

            Diagnostics.Folder = folder;
            ThemeTokens.Configure(lightweight);
            Appearance.Load(folder);

            var authSession = new AuthSessionService(folder);

            do
            {
                MainForm? prepared = null;
                MainForm CreateDashboard() => new(folder, authSession, authSession.OpenCurrentStore);
                if (directDemo)
                {
                    authSession.StartDemoSessionAsync().GetAwaiter().GetResult();
                }
                else
                {
                    using var welcome = new WelcomeForm(folder, authSession, () => prepared = CreateDashboard());
                    if (welcome.ShowDialog() != DialogResult.OK || authSession.CurrentSession is null)
                    {
                        prepared?.Dispose();
                        return;
                    }
                    Appearance.Load(folder);
                }

                using var form = prepared ?? CreateDashboard();
                Application.Run(form);
                if (!form.ReturnToLogin) return;
                directDemo = false;
            } while (true);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("startup", exception);
            DevExpress.XtraEditors.XtraMessageBox.Show(Words.Get("Stokora başlatılamadı. Veri klasörüne yazma iznini kontrol edin."),
                "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal static class Diagnostics
{
    public static string? Folder { get; set; }

    public static void Write(string action, Exception exception)
    {
        if (Folder is not string folder) return;
        try
        {
            Directory.CreateDirectory(folder);
            // Exception messages may contain paths or business data. Log only the type and error code.
            var line = $"{DateTimeOffset.Now:O} {action} {exception.GetType().Name} 0x{exception.HResult:X8}";
            var source = new System.Diagnostics.StackTrace(exception).GetFrames();
            var frames = string.Join(" <- ", source.Take(8).Select(frame => frame.GetMethod()?.Name));
            File.AppendAllText(Path.Combine(folder, "stokora.log"), line + " " + frames + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
