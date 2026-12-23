using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace AutoTyper;

public sealed partial class MainWindow
{
    private List<KeyboardIssue> _keyboardIssues = [];
    private string? _warnedText;
    private bool _drawQueued;
    private string? _checkedText;
    private IntPtr _checkedLayout;
    private ScrollViewer? _sourceScroller;

    private void InitializeCharacterCheck()
    {
        SourceBox.SizeChanged += (_, _) => QueueCharacterMarks();
        SourceBox.Loaded += (_, _) =>
        {
            if (_sourceScroller is not null) _sourceScroller.ViewChanged -= SourceScrolled;
            _sourceScroller = FindScrollViewer(SourceBox);
            if (_sourceScroller is not null) _sourceScroller.ViewChanged += SourceScrolled;
            if (!_isRunning && _warnedText is null) RefreshCharacterCheck();
            else QueueCharacterMarks();
        };
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject parent)
    {
        if (parent is ScrollViewer viewer) return viewer;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(parent, i)) is { } child) return child;
        return null;
    }

    private void SourceScrolled(object? sender, ScrollViewerViewChangedEventArgs args) => QueueCharacterMarks();

    private void HideCharacterNotice()
    {
        _warnedText = null;
        _keyboardIssues.Clear();
        _checkedText = null;
        CharacterNotice.Visibility = TypeAnyway.Visibility = Visibility.Collapsed;
        CharacterHighlights.Data = null;
    }

    private void RefreshCharacterCheck() => CheckCharacters(NativeKeyboard.TargetLayout(), false);

    private bool WarnAboutCharacters(IntPtr layout)
    {
        if (!CheckCharacters(layout, true)) return false;
        ActivateExistingWindow();
        if (FixAllCharacters.IsEnabled) FixAllCharacters.Focus(FocusState.Programmatic);
        else SourceBox.Focus(FocusState.Programmatic);
        return true;
    }

    private bool CheckCharacters(IntPtr layout, bool beforeStart)
    {
        HideCharacterNotice();
        string text = SourceBox.Text;
        _keyboardIssues = KeyboardTextCheck.Find(text, c => NativeKeyboard.HasPhysicalKey(c, layout));
        int count = _keyboardIssues.Count;
        if (count == 0) return false;

        _checkedText = text;
        _checkedLayout = layout;
        int fixable = _keyboardIssues.Count(issue => issue.Replacement is not null);
        string label = count == 1 ? "1 special character" : $"{count} special characters";
        CharacterWarning.Text = fixable == 0 ? $"{label} to edit manually" : label;
        FixAllCharacters.IsEnabled = fixable > 0;
        ToolTipService.SetToolTip(FixAllCharacters, fixable == 0
            ? "No keyboard equivalent available"
            : $"Replace {fixable} of {count} with keyboard equivalents. Keep other text unchanged.");
        CharacterNotice.Visibility = Visibility.Visible;
        if (beforeStart)
        {
            _warnedText = text;
            CharacterWarning.Text = $"The target app may skip or change {label}."
                + (ReadyDelayBox.Value == 0 ? " Type anyway gives you 3 seconds to switch apps." : "");
            TypeAnyway.Visibility = Visibility.Visible;
        }
        QueueCharacterMarks();
        return true;
    }

    private void FixAllCharacters_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning || _isReadingClipboard || _isSelectingRegion || _isClosing ||
            SourceBox.IsReadOnly || _checkedText is null || _checkedText != SourceBox.Text) return;
        string fixedText = KeyboardTextCheck.FixAll(_checkedText, _keyboardIssues);
        if (fixedText == _checkedText) return;
        // Use a single undoable edit. Keep the same layout if the target app triggered the warning.
        bool beforeStart = _warnedText is not null;
        IntPtr layout = _checkedLayout;
        SourceBox.Focus(FocusState.Programmatic);
        SourceBox.SelectAll();
        SourceBox.SelectedText = fixedText;
        if (CheckCharacters(layout, beforeStart))
            SourceBox.Select(_keyboardIssues[0].Start, _keyboardIssues[0].Length);
        else SourceBox.Select(0, 0);
    }

    private void QueueCharacterMarks()
    {
        if (_drawQueued || _keyboardIssues.Count == 0 || _isClosing) return;
        _drawQueued = DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _drawQueued = false;
            if (!_isClosing && SourceBox.IsLoaded && _keyboardIssues.Count != 0) DrawCharacterMarks();
        });
    }

    private void DrawCharacterMarks()
    {
        // Paint above the native text without changing its selection, formatting or undo history.
        double height = SourceBox.ActualHeight, width = SourceBox.ActualWidth;
        if (height <= 0 || width <= 0 || _checkedText != SourceBox.Text) return;
        // WinUI reports positions relative to unscrolled text content.
        double x = SourceBox.BorderThickness.Left + SourceBox.Padding.Left - (_sourceScroller?.HorizontalOffset ?? 0);
        double y = SourceBox.BorderThickness.Top + SourceBox.Padding.Top - (_sourceScroller?.VerticalOffset ?? 0);
        CharacterMarks.Clip = new RectangleGeometry { Rect = new Rect(0, 1, width, Math.Max(0, height - 3)) };
        var marks = new GeometryGroup { FillRule = FillRule.Nonzero };
        // Only measure the visible lines, even for long pasted documents.
        int low = 0, high = _keyboardIssues.Count;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (SourceBox.GetRectFromCharacterIndex(_keyboardIssues[mid].Start, false).Bottom + y <= 0)
                low = mid + 1;
            else high = mid;
        }
        for (int i = low; i < _keyboardIssues.Count; i++)
        {
            var issue = _keyboardIssues[i];
            var start = SourceBox.GetRectFromCharacterIndex(issue.Start, false);
            if (start.Top + y >= height) break;
            if (start.Height <= 0) continue;
            // WinUI measures the whole glyph from its first code unit. Starting inside
            // an emoji can advance the trailing edge into the following character.
            var end = SourceBox.GetRectFromCharacterIndex(issue.Start, true);
            double left = Math.Min(start.X, end.X);
            double span = Math.Max(4, Math.Abs(end.X - start.X));
            marks.Children.Add(new RectangleGeometry { Rect = new Rect(left + x, start.Y + y, span, start.Height) });
        }
        CharacterHighlights.Data = marks;
    }
}
