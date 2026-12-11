using Attention.Core;

namespace Attention;

internal static class Program
{
    private const string MutexName = @"Local\Attention.SingleInstance.7d3f1c2a";
    private const string ShowEventName = @"Local\Attention.ShowMain.7d3f1c2a";

    [STAThread]
    private static void Main(string[] args)
    {
        // Bitta nusxa: ikkinchisi faqat birinchisiga "oynani ko'rsat" signalini yuboradi
        using var mutex = new Mutex(true, MutexName, out bool isFirst);
        if (!isFirst)
        {
            try { using var ev = EventWaitHandle.OpenExisting(ShowEventName); ev.Set(); } catch { }
            return;
        }
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        AppPaths.Ensure();
        AppLog.Cleanup();
        AppLog.Info($"Start v{Application.ProductVersion} args=[{string.Join(' ', args)}]");

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => AppLog.Error(e.Exception, "UI thread");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Error((Exception)e.ExceptionObject, "Domain");
        TaskScheduler.UnobservedTaskException += (_, e) => { AppLog.Error(e.Exception, "Task"); e.SetObserved(); };

        ApplicationConfiguration.Initialize();
        bool minimized = args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);
        Application.Run(new TrayContext(showEvent, minimized));
    }
}
