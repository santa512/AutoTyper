using System.Reflection;
using System.Runtime.InteropServices;

namespace AutoTyper;

internal static class StartupDiagnostics
{
    private static int _reported;
    internal static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoTyper", "startup.log");

    internal static bool Write(string detail)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1_000_000)
                File.Move(LogPath, LogPath + ".previous", overwrite: true);
            string version = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
            File.AppendAllText(LogPath, $"{DateTimeOffset.Now:O} | PID {Environment.ProcessId} | {version} | {Environment.ProcessPath}\n{detail}\n\n");
            return true;
        }
        catch { return false; }
    }

    internal static void Report(Exception exception)
    {
        // WinUI and the CLR can both report the same fatal exception.
        if (Interlocked.Exchange(ref _reported, 1) != 0) return;
        bool logged = Write(exception.ToString());
        string detail = exception is TimeoutException ? exception.Message
            : $"Auto Typer could not continue ({exception.GetType().Name}, 0x{exception.HResult:X8}).";
        MessageBox(IntPtr.Zero, detail + (logged ? $"\n\nDetails saved to:\n{LogPath}" : "\n\nThe error log could not be written."),
            "Auto Typer — unable to open", 0x10 | 0x10000);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr window, string text, string caption, uint type);
}
