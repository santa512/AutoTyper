using Microsoft.UI.Xaml;

namespace AutoTyper;

public partial class App : Application
{
    private Window? _window;
    private SingleInstance? _instance;
    internal static DesktopNotifications Notifications { get; } = new();

    public App()
    {
        StartupDiagnostics.Write("Starting application");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            StartupDiagnostics.Report(e.ExceptionObject as Exception ?? new Exception("Unhandled runtime failure"));
        UnhandledException += (_, e) => StartupDiagnostics.Report(e.Exception);
        try { InitializeComponent(); }
        catch (Exception e) { StartupDiagnostics.Report(e); throw; }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try { Launch(); }
        catch (Exception e)
        {
            StartupDiagnostics.Report(e);
            _instance?.Dispose();
            _instance = null;
            Environment.ExitCode = 1;
            Exit();
        }
    }

    private void Launch()
    {
        if (Environment.GetCommandLineArgs().Contains("--window-self-test"))
        {
            // Exercise the packaged XAML without loading user settings or registering shortcuts.
            try
            {
                var window = new MainWindow(new TypingSettings(), registerHotkeys: false);
                window.Close();
                Environment.ExitCode = 0;
            }
            catch (Exception e)
            {
                StartupDiagnostics.Write(e.ToString());
                Environment.ExitCode = 1;
            }
            Exit();
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--caption-self-test"))
        {
            try { CaptionSpeechRuntime.EnsureAvailable(); CaptionSpeechRuntime.EnsureWhisperAvailable(); Environment.ExitCode=0; }
            catch { Environment.ExitCode=1; }
            Exit(); return;
        }
        if (Environment.GetCommandLineArgs().Contains("--remove-startup"))
        {
            StartupRegistration.RemoveIfMatchingExecutable();
            Exit();
            return;
        }
        _instance = new SingleInstance();
        if (!_instance.EnterOrActivateExisting())
        {
            StartupDiagnostics.Write("Activated existing instance; closing duplicate launch");
            _instance.Dispose();
            _instance = null;
            Exit();
            return;
        }
        try
        {
            _window = new MainWindow();
            _instance.PublishWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        }
        catch
        {
            _instance.Dispose();
            _instance = null;
            throw;
        }
        Notifications.Initialize(() => _window.DispatcherQueue.TryEnqueue(() =>
        {
            if (_window is MainWindow main) main.ActivateFromNotification();
        }));
        _window.Closed += (_, _) =>
        {
            Notifications.Dispose();
            _instance?.Dispose();
            _instance = null;
        };
        _window.Activate();
        StartupDiagnostics.Write("Main window activated");
        if (Environment.GetCommandLineArgs().Contains("--startup") && _window is MainWindow main)
            _window.DispatcherQueue.TryEnqueue(main.StartFromWindowsLogin);
    }
}
