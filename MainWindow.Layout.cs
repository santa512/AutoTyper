using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Graphics;

namespace AutoTyper;

public sealed partial class MainWindow
{
    private bool _compactMode, _restoreMaximized;
    private RectInt32 _fullBounds;
    private Visibility _historyVisibility, _summaryVisibility;

    private void CompactMode_Click(object sender, RoutedEventArgs e) => SetCompactMode(!_compactMode);

    private void SetCompactMode(bool enabled)
    {
        if (_compactMode == enabled || AppWindow.Presenter is not OverlappedPresenter presenter) return;

        if (enabled)
        {
            _restoreMaximized = presenter.State == OverlappedPresenterState.Maximized;
            if (_restoreMaximized) presenter.Restore();
            _fullBounds = new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
            _historyVisibility = HistoryPanel.Visibility;
            _summaryVisibility = MainSummaryPanel.Visibility;
        }

        _compactMode = enabled;
        if (!enabled && presenter.State == OverlappedPresenterState.Maximized) presenter.Restore();
        var full = enabled ? Visibility.Collapsed : Visibility.Visible;
        WindowHeader.Visibility = EditorHeader.Visibility = RegionSelectionText.Visibility = full;
        RegionTools.Visibility = CopyResultToggle.Visibility = full;
        HistoryPanel.Visibility = enabled ? Visibility.Collapsed : _historyVisibility;
        MainSummaryPanel.Visibility = enabled ? Visibility.Collapsed : _summaryVisibility;
        CompactActions.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        Footer.ColumnSpacing = enabled ? 6 : 12;
        EditorCard.BorderThickness = new Thickness(enabled ? 0 : 1);
        TypingStatus.Spacing = enabled ? 3 : 8;
        TypingActions.Spacing = enabled ? 6 : 10;
        EditorViewport.ChangeView(null, 0, null, true);

        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        double scale = Math.Max(96u, GetDpiForWindow(_windowHandle)) / 96d;
        int width = Math.Min(work.Width, enabled ? (int)Math.Ceiling(300 * scale) : _fullBounds.Width);
        int height = Math.Min(work.Height, enabled ? (int)Math.Ceiling(480 * scale) : _fullBounds.Height);
        AppWindow.MoveAndResize(new RectInt32(
            Math.Clamp(_fullBounds.X, work.X, work.X + work.Width - width),
            Math.Clamp(_fullBounds.Y, work.Y, work.Y + work.Height - height), width, height));
        if (!enabled && _restoreMaximized) presenter.Maximize();
        UpdateTitleBarTheme();
        ArrangeWindow(AppSurface.ActualWidth);
        (enabled ? ExpandButton : CompactButton).Focus(FocusState.Programmatic);
    }

    private void InitializeResponsiveLayout()
    {
        SettingsPicker.ItemsSource = SettingsTabs.Children.OfType<ToggleButton>().Select(tab => tab.Content).ToArray();
        SettingsPicker.SelectedIndex = 0;
        AppSurface.SizeChanged += (_, e) => ArrangeWindow(e.NewSize.Width);
        SettingsSections.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width != e.PreviousSize.Width && e.NewSize.Width > 0)
                ArrangeForm(e.NewSize.Width - SettingsSections.Padding.Right);
        };
        SummarySettingsSection.SizeChanged += (_, _) => UpdateSettingsEndPadding();
        MainSummaryPanel.Expanding += (_, _) => SetSummaryWidth(true);
        MainSummaryPanel.Collapsed += (_, _) => SetSummaryWidth(false);
        EditorViewport.SizeChanged += (_, _) => SizeEditor();
        foreach (var panel in new FrameworkElement[] { HistoryPanel, MainSummaryPanel })
        {
            panel.SizeChanged += (_, _) => SizeEditor();
            panel.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => SizeEditor());
        }
    }

    private void ArrangeWindow(double width)
    {
        if (width <= 0) return;
        bool compact = _compactMode || width < 800;
        bool narrow = _compactMode || width < 520;
        AppSurface.Padding = new Thickness(_compactMode ? 8 : compact ? 12 : 24);
        EditorCard.Padding = new Thickness(_compactMode ? 0 : compact ? 12 : 22);
        EditorLayout.RowSpacing = _compactMode ? 4 : compact ? 10 : 14;
        WindowHeader.Margin = new Thickness(0, 0, 0, compact ? 12 : 24);
        Brand.Spacing = narrow ? 7 : 12;
        BrandIcon.Width = BrandIcon.Height = narrow ? 24 : 32;
        BrandTitle.FontSize = narrow ? 22 : 30;
        EditorHeading.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumn(EditorTools, narrow ? 0 : 1);
        Grid.SetColumnSpan(EditorTools, narrow ? 2 : 1);
        TranslationLanguage.Width = narrow ? double.NaN : 154;

        Footer.Margin = new Thickness(0, _compactMode ? 6 : compact ? 12 : 20, 0, 0);
        Grid.SetColumnSpan(RegionTools, compact ? 3 : 1);
        Grid.SetRow(RegionTools, compact ? 1 : 3);
        Grid.SetColumn(CopyResultToggle, compact ? 0 : 1);
        CopyResultToggle.OnContent = CopyResultToggle.OffContent = narrow ? "Copy result" : "Copy result to clipboard";
        RegionTools.Margin = new Thickness(0, 0, 0, compact && !_compactMode ? 8 : 0);
        StopButton.MinWidth = narrow ? 72 : 88;
        StartPauseButton.MinWidth = narrow ? 80 : 100;

        bool stack = width < 660;
        Grid.SetColumnSpan(CharacterMessage, stack ? 2 : 1);
        Grid.SetRow(CharacterActions, stack ? 1 : 0);
        CharacterNotice.RowSpacing = stack ? 5 : 0;
        Grid.SetRow(MainSummaryPanel, stack ? 1 : 0);
        Grid.SetColumn(MainSummaryPanel, stack ? 0 : 1);
        MainSummaryPanel.Margin = stack ? new Thickness(0, 12, 0, 0) : new Thickness(12, 0, 0, 0);
        SetSummaryWidth(MainSummaryPanel.IsExpanded);
        SizeEditor();

        SettingsTabs.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SettingsPicker.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        SettingsLayout.ColumnSpacing = compact ? 0 : 24;
        SettingsLayout.RowSpacing = compact ? 12 : 20;
    }

    private void SetSummaryWidth(bool expanded) =>
        MainSummaryPanel.Width = Grid.GetRow(MainSummaryPanel) == 1 ? double.NaN : expanded ? 300 : 160;

    // Preserve an editable area when both optional panels are open. The viewport
    // scrolls only when the panels plus the minimum editor height no longer fit.
    private void SizeEditor()
    {
        double height = EditorViewport.ActualHeight;
        if (HistoryPanel.Visibility == Visibility.Visible)
            height -= HistoryPanel.ActualHeight + HistoryPanel.Margin.Top;
        if (Grid.GetRow(MainSummaryPanel) == 1 && MainSummaryPanel.Visibility == Visibility.Visible)
            height -= MainSummaryPanel.ActualHeight + MainSummaryPanel.Margin.Top;
        SourceBox.Height = Math.Max(SourceBox.MinHeight, height);
    }

    private void SettingsPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Scrolling also selects a section. Only navigate for a new user selection.
        if (SettingsPicker.SelectedIndex >= 0 &&
            SettingsTabs.Children[SettingsPicker.SelectedIndex] is ToggleButton { IsChecked: false } tab)
            ScrollToSettingsSection((string)tab.Tag);
    }

    private void ArrangeForm(double width)
    {
        bool singleColumn = width < 440;
        TraySelectors.RowSpacing = singleColumn ? 12 : 0;
        Grid.SetColumnSpan(TrayClickSelector, singleColumn ? 2 : 1);
        Grid.SetColumnSpan(TrayDoubleClickSelector, singleColumn ? 2 : 1);
        Grid.SetColumn(TrayDoubleClickSelector, singleColumn ? 0 : 1);
        Grid.SetRow(TrayDoubleClickSelector, singleColumn ? 1 : 0);

        bool stackSliders = width < 540;
        TypingSliders.RowSpacing = stackSliders ? 8 : 0;
        for (int i = 0; i < TypingSliders.Children.Count; i++)
        {
            var slider = (FrameworkElement)TypingSliders.Children[i];
            Grid.SetColumn(slider, stackSliders ? 0 : i);
            Grid.SetColumnSpan(slider, stackSliders ? 3 : 1);
            Grid.SetRow(slider, stackSliders ? i : 0);
        }

        foreach (var row in HotkeysSettingsSection.Children.OfType<Grid>())
        {
            if (row.Children.Count != 3 || row.Children[0] is not TextBlock label ||
                row.Children[1] is not TextBox input || row.Children[2] is not Button button) continue;
            row.RowSpacing = singleColumn ? 6 : 0;
            Grid.SetColumnSpan(label, singleColumn ? 3 : 1);
            Grid.SetColumn(input, singleColumn ? 0 : 1);
            Grid.SetColumnSpan(input, singleColumn ? 2 : 1);
            Grid.SetRow(input, singleColumn ? 1 : 0);
            input.Width = singleColumn ? double.NaN : 220;
            Grid.SetRow(button, singleColumn ? 1 : 0);
        }
    }
}
