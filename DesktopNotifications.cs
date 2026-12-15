using System.Diagnostics;
using System.IO;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace AutoTyper;

internal sealed class DesktopNotifications : IDisposable
{
    private bool _registered;
    internal string UnavailableReason { get; private set; } = "Windows notification unavailable";
    internal void Initialize(Action activate)
    {
        try
        {
            if (!AppNotificationManager.IsSupported())
            {
                UnavailableReason = "Windows notifications require running without administrator privileges";
                return;
            }
            AppNotificationManager.Default.NotificationInvoked += (_, _) => activate();
            AppNotificationManager.Default.Register();
            _registered = true;
            CleanOldPreviews();
        }
        catch (Exception exception)
        {
            UnavailableReason = "Windows notification registration failed";
            Debug.WriteLine($"Windows notifications unavailable: {exception}");
        }
    }

    private static string PreviewDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoTyper", "NotificationPreviews");

    internal Task<bool> ShowScreenshotAsync(string title, string detail, CapturedScreen capture) =>
        ShowAsync(title, detail, "screenshot", "capture", capture);

    internal async Task<string?> ShowTypingAsync(TrayIcon? tray, bool test = false)
    {
        string title = test ? "Auto Typer notification test" : "Typing complete";
        string text = test ? "This is how Auto Typer will notify you when typing finishes." : "Auto Typer finished typing.";
        // Elevated sessions cannot register App SDK notifications. Use the existing
        // tray icon only when registration is unavailable, respecting user settings.
        if (!_registered)
        {
            if (tray?.IsVisible != true)
                return "Enable Minimize to tray in General and save, or run Auto Typer without administrator privileges.";
            return tray.ShowNotification(title, text) ? null : "Windows could not send the tray notification.";
        }
        return await ShowAsync(title, text, test ? "test" : "complete", "typing") ? null : UnavailableReason;
    }

    private async Task<bool> ShowAsync(string title, string detail, string tag, string group, CapturedScreen? capture = null)
    {
        if (!_registered) return false;
        try
        {
            if (AppNotificationManager.Default.Setting != AppNotificationSetting.Enabled)
            {
                UnavailableReason = "Windows notifications are disabled";
                return false;
            }
            AppNotificationBuilder builder = new AppNotificationBuilder().AddText(title).AddText(detail);
            if (capture is { } screen) await AddPreviewAsync(builder, screen);
            if (!_registered) return false;
            AppNotification notification = builder.BuildNotification();
            notification.Expiration = DateTimeOffset.Now.AddDays(1);
            notification.Tag = tag;
            notification.Group = group;
            AppNotificationManager.Default.Show(notification);
            if (notification.Id == 0) UnavailableReason = "Windows did not accept the notification";
            return notification.Id != 0;
        }
        catch (Exception exception)
        {
            UnavailableReason = "Windows could not send the notification";
            Debug.WriteLine($"Windows notification failed: {exception}");
            return false;
        }
    }

    private static async Task AddPreviewAsync(AppNotificationBuilder builder, CapturedScreen capture)
    {
        try
        {
            CleanOldPreviews();
            byte[] preview = await ScreenshotPng.EncodeAsync(capture, 480);
            Directory.CreateDirectory(PreviewDirectory);
            string path = Path.Combine(PreviewDirectory, $"screenshot-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(path, preview);
            builder.SetInlineImage(new Uri(path));
        }
        catch (Exception exception)
        {
            // A preview failure must still allow a text-only Windows notification.
            Debug.WriteLine($"Notification preview unavailable: {exception}");
        }
    }

    private static void CleanOldPreviews()
    {
        try
        {
            if (!Directory.Exists(PreviewDirectory)) return;
            foreach (string file in Directory.EnumerateFiles(PreviewDirectory, "screenshot-*.png"))
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1)) File.Delete(file);
        }
        catch (Exception exception) { Debug.WriteLine(exception); }
    }

    public void Dispose()
    {
        if (!_registered) return;
        try { AppNotificationManager.Default.Unregister(); }
        catch (Exception exception) { Debug.WriteLine(exception); }
        _registered = false;
    }
}
