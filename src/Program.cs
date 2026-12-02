using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    const long MaxCrashLogBytes = 256 * 1024;

    // Per-monitor v2 DPI awareness is declared in assets\DisplayControl.manifest.
    [STAThread]
    static void Main(string[] args)
    {
        bool showWindow = !args.Contains(AppInfo.BackgroundArgument, StringComparer.OrdinalIgnoreCase);
        bool isFirstInstance;
        using (new Mutex(true, AppInfo.Name + ".SingleInstance", out isFirstInstance))
        using (var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, AppInfo.Name + ".ShowWindow"))
        {
            // Launching the app again (Start menu, desktop shortcut) brings the running copy's window forward.
            if (!isFirstInstance)
            {
                if (showWindow) showSignal.Set();
                return;
            }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) { ReportCrash(e.Exception, false); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e) { ReportCrash(e.ExceptionObject as Exception, true); };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.AddMessageFilter(new MouseWheelRedirect());
            // The monitor worker reports back through this context, so it must exist before the first refresh.
            var uiContext = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(uiContext);

            var context = new TrayApplicationContext(showWindow);
            RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(showSignal,
                delegate { uiContext.Post(delegate { context.ShowMainWindow(); }, null); }, null, Timeout.Infinite, false);
            Application.Run(context);
            wait.Unregister(null);
        }
    }

    // A tray app that dies silently just vanishes, so every unexpected error is logged and shown.
    static void ReportCrash(Exception error, bool isFatal)
    {
        string details = error == null ? "Unknown error" : error.ToString();
        try
        {
            Directory.CreateDirectory(AppInfo.SettingsFolder);
            var log = new FileInfo(AppInfo.CrashLogPath);
            if (log.Exists && log.Length > MaxCrashLogBytes) log.Delete();
            File.AppendAllText(AppInfo.CrashLogPath, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1} {2} on {3}{4}{5}{4}{4}",
                DateTime.Now, AppInfo.Name, AppInfo.Version, Environment.OSVersion.VersionString, Environment.NewLine, details));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        string message = string.Format(Loc.T(isFatal ? "crash.fatal" : "crash.recovered"), error == null ? string.Empty : error.Message, AppInfo.CrashLogPath, AppInfo.RepositoryUrl + "/issues");
        MessageBox.Show(message, AppInfo.Name, MessageBoxButtons.OK, isFatal ? MessageBoxIcon.Error : MessageBoxIcon.Warning);
    }
}
