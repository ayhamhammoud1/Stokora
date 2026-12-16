using Microsoft.Data.Sqlite;
using Stokora.Core;
using Stokora.Core.Contracts;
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
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stokora");

            Diagnostics.Folder = folder;
            ThemeTokens.Configure(lightweight);
            Appearance.Load(folder);

            IAuthSessionService authSession = new AuthSessionService(folder);

            do
            {
                if (directDemo)
                {
                    authSession.StartDemoSessionAsync().GetAwaiter().GetResult();
                }
                else
                {
                    using var welcome = new WelcomeForm(folder, authSession);
                    if (welcome.ShowDialog() != DialogResult.OK || authSession.CurrentSession is null) return;
                    Appearance.Load(folder);
                }

                using var form = new MainForm(folder, authSession, StoreWorkspaceBridge.OpenForSession);
                Application.Run(form);
                if (!form.ReturnToLogin) return;
                directDemo = false;
            } while (true);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("startup", exception);
            MessageBox.Show(Words.Get("Stokora başlatılamadı. Veri klasörüne yazma iznini kontrol edin."),
                "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal static class StoreWorkspaceBridge
{
    /// <summary>
    /// Composition-root resolver translating an authenticated UserSessionDto into a store database workspace
    /// without accepting any user-supplied path from UI forms.
    /// </summary>
    public static InventoryStore OpenForSession(string folder, UserSessionDto session)
    {
        if (session.IsDemo)
        {
            var demoStore = new InventoryStore(Path.Combine(folder, "demo.db"));
            demoStore.Initialize(demo: true);
            return demoStore;
        }

        if (Directory.Exists(folder))
        {
            foreach (var candidate in Directory.EnumerateFiles(folder, "magaza*.db").OrderBy(Path.GetFileName, StringComparer.Ordinal))
            {
                var fileName = Path.GetFileName(candidate);
                if (fileName.Contains("pre-upgrade", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using var db = new InventoryDb(InventoryDb.Options(candidate));
                    var storeId = db.StoreSettings.Select(x => x.StoreId).SingleOrDefault();
                    if (storeId == session.StoreId)
                    {
                        var store = new InventoryStore(candidate);
                        store.Initialize(demo: false);
                        return store;
                    }
                }
                catch (SqliteException)
                {
                    // Skip unreadable/unmigrated candidate files.
                }
            }
        }

        throw new InvalidDataException("Store database could not be resolved for the active session.");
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
