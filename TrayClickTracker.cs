namespace AutoTyper;

internal enum TraySelection { Ignore, Invoke, Defer }

internal sealed class TrayClickTracker
{
    private bool _pending, _suppressActivation, _invoked;
    internal void ButtonDown() => _suppressActivation = _invoked = false;

    internal TraySelection Select(string single, string doubleClick)
    {
        if (_suppressActivation) return TraySelection.Ignore;
        // Wait only if the second click could replace the first action.
        _pending = single != doubleClick && doubleClick != "None";
        _invoked = !_pending;
        return _pending ? TraySelection.Defer : TraySelection.Invoke;
    }

    internal bool DoubleClick()
    {
        _pending = false;
        _suppressActivation = true;
        return !_invoked;
    }

    internal bool TakeSingle() { bool result = _pending; _pending = false; return result; }
    internal void Cancel() { _pending = _suppressActivation = _invoked = false; }
}
