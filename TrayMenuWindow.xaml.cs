using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Runtime.InteropServices;
using Windows.Graphics;
using Windows.System;

namespace AutoTyper;

public sealed partial class TrayMenuWindow : Window
{
    private sealed record MenuRow(TrayCommand Command, Button Button, TextBlock Label, TextBlock Shortcut);

    private readonly List<MenuRow> _rows = [];
    private readonly Action<string> _invoke;
    private int _logicalHeight;
    private (int Width, int Height, int Diameter) _clip;
    private bool _activated;

    internal TrayMenuWindow(Action<string> invoke)
    {
        InitializeComponent();
        _invoke = invoke;
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.IsShownInSwitchers = false;
        IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        RemoveNativeFrame(handle);
        int noFrameBorder = unchecked((int)0xfffffffe);
        DwmSetWindowAttribute(handle, 34, ref noFrameBorder, sizeof(int));
        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated) _activated = true;
            else if (_activated) HideMenu();
        };
        Closed += (_, _) => _activated = false;
        MenuSurface.Loaded += (_, _) => { if (_activated) FocusFirst(); };
    }

    private void RefreshCommands(IReadOnlyList<TrayCommand> commands)
    {
        // Keep the controls and their click handlers unless the menu structure changes.
        if (_rows.Count == commands.Count)
        {
            for (int i = 0; i < commands.Count; i++)
            {
                var row = _rows[i];
                var command = commands[i];
                if (row.Command == command) continue;
                if (row.Command.Id != command.Id || row.Command.Glyph != command.Glyph ||
                    row.Command.SeparatorBefore != command.SeparatorBefore)
                {
                    BuildRows(commands);
                    return;
                }
                row.Label.Text = command.Title;
                row.Shortcut.Text = command.Hotkey ?? "";
                row.Button.IsEnabled = command.Enabled;
                SetAccessibleName(row.Button, command);
                _rows[i] = row with { Command = command };
            }
            return;
        }
        BuildRows(commands);
    }

    private static void SetAccessibleName(Button button, TrayCommand command) =>
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, command.Title
            + (command.Hotkey is null ? "" : ", " + command.Hotkey));

    private void BuildRows(IReadOnlyList<TrayCommand> commands)
    {
        MenuRows.Children.Clear();
        _rows.Clear();
        _logicalHeight = 14 + commands.Count * 36 + commands.Count(c => c.SeparatorBefore) * 9;
        foreach (var command in commands)
        {
            if (command.SeparatorBefore)
                MenuRows.Children.Add(new Border { Style = (Style)MenuSurface.Resources["TraySeparatorStyle"] });
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new FontIcon { Glyph = command.Glyph, FontSize = 16, FontFamily = new FontFamily("Segoe MDL2 Assets") });
            var label = new TextBlock { Text = command.Title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(label, 1); row.Children.Add(label);
            var shortcut = new TextBlock { Text = command.Hotkey ?? "", FontSize = 12, Opacity = 0.7,
                VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(shortcut, 2); row.Children.Add(shortcut);
            var button = new Button { Content = row, IsEnabled = command.Enabled,
                Style = (Style)MenuSurface.Resources["TrayMenuButtonStyle"] };
            SetAccessibleName(button, command);
            button.Click += (_, _) => { HideMenu(); _invoke(command.Id); };
            _rows.Add(new MenuRow(command, button, label, shortcut));
            MenuRows.Children.Add(button);
        }
    }

    private void FocusFirst() =>
        _rows.FirstOrDefault(row => row.Button.IsEnabled)?.Button.Focus(FocusState.Programmatic);

    private void RefreshMenu(IReadOnlyList<TrayCommand> commands, ElementTheme theme)
    {
        if (MenuSurface.RequestedTheme != theme) MenuSurface.RequestedTheme = theme;
        RefreshCommands(commands);
    }

    internal void Prepare(IReadOnlyList<TrayCommand> commands, ElementTheme theme)
    {
        RefreshMenu(commands, theme);
        // Build the templates and lay out the rows before the first click.
        MenuSurface.Measure(new Windows.Foundation.Size(352, _logicalHeight));
        MenuSurface.Arrange(new Windows.Foundation.Rect(0, 0, 352, _logicalHeight));

        // Windows defers some initialization until the first show. An empty
        // window region prevents a flash, and Show(false) preserves focus.
        IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        if (!ApplyRegion(handle, CreateRectRgn(0, 0, 0, 0))) return;
        try { AppWindow.Show(false); }
        finally
        {
            AppWindow.Hide();
            SetWindowRgn(handle, IntPtr.Zero, false);
        }
    }

    private static bool ApplyRegion(IntPtr handle, IntPtr region)
    {
        if (region == IntPtr.Zero) return false;
        if (SetWindowRgn(handle, region, false) != 0) return true; // Windows owns it now.
        DeleteObject(region);
        return false;
    }

    internal void ShowAt(int x, int y, IReadOnlyList<TrayCommand> commands, ElementTheme theme)
    {
        RefreshMenu(commands, theme);
        IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        IntPtr target = MonitorFromPoint(new NativePoint { X = x, Y = y }, 2);
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(target, ref monitor))
            throw new System.ComponentModel.Win32Exception();
        var work = monitor.Work;
        var area = new RectInt32(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top);
        // Move to the target monitor before converting logical menu dimensions to physical pixels.
        if (MonitorFromWindow(handle, 2) != target)
            AppWindow.Move(new PointInt32(area.X, area.Y));
        double scale = Math.Max(96, GetDpiForWindow(handle)) / 96.0;
        var bounds = TrayMenuPlacement.Calculate(x, y, new(area.X, area.Y, area.Width, area.Height),
            (int)Math.Ceiling(352 * scale), (int)Math.Ceiling(_logicalHeight * scale), (int)Math.Ceiling(8 * scale));
        AppWindow.MoveAndResize(new RectInt32(bounds.X, bounds.Y, bounds.Width, bounds.Height));
        // Fill the entire client surface and clip the window itself. Rounding only
        // the XAML background leaves black pixels in the square window corners.
        int diameter = (int)Math.Round(16 * scale);
        if (_clip != (bounds.Width, bounds.Height, diameter))
        {
            IntPtr region = CreateRoundRectRgn(0, 0, bounds.Width + 1, bounds.Height + 1, diameter, diameter);
            if (ApplyRegion(handle, region)) _clip = (bounds.Width, bounds.Height, diameter);
        }
        Activate();
        SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0043);
        SetForegroundWindow(handle);
        FocusFirst();
    }

    private static void RemoveNativeFrame(IntPtr handle)
    {
        // The fixed-size presenter can leave WS_DLGFRAME and WS_EX_WINDOWEDGE
        // on the window even with its border disabled. Clear them before sizing.
        const int style = -16, extendedStyle = -20;
        const uint popup = 0x80000000, caption = 0x00C00000, thickFrame = 0x00040000;
        const uint windowEdge = 0x00000100;
        SetWindowLong(handle, style, (GetWindowLong(handle, style) & ~(caption | thickFrame)) | popup);
        SetWindowLong(handle, extendedStyle, GetWindowLong(handle, extendedStyle) & ~windowEdge);
        const uint frameChanged = 0x0020, noMove = 0x0002, noSize = 0x0001, noZOrder = 0x0004, noActivate = 0x0010;
        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, frameChanged | noMove | noSize | noZOrder | noActivate);
    }

    internal void HideMenu()
    {
        _activated = false;
        if (AppWindow.IsVisible) AppWindow.Hide();
    }

    private void MenuSurface_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape) { e.Handled = true; HideMenu(); return; }
        if (e.Key is not (VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End)) return;
        e.Handled = true;
        var enabled = _rows.Select(row => row.Button).Where(button => button.IsEnabled).ToList();
        if (enabled.Count == 0) return;
        int current = enabled.FindIndex(button => button.FocusState != FocusState.Unfocused);
        int next = e.Key switch
        {
            VirtualKey.Home => 0, VirtualKey.End => enabled.Count - 1,
            VirtualKey.Up => (current - 1 + enabled.Count) % enabled.Count,
            _ => (current + 1) % enabled.Count
        };
        enabled[next].Focus(FocusState.Keyboard);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern uint GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern uint SetWindowLong(IntPtr window, int index, uint value);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, uint attribute, ref int value, int size);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
