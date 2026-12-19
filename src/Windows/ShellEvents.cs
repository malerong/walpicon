using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Walpicon;

// TaskbarCreated is broadcast to top-level windows, including this hidden one in --tray mode.
internal sealed class ShellEvents : IDisposable
{
    private const int Id = 0x5741, WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
    private readonly HwndSource _source;
    private readonly Action _toggle;
    private readonly Action _taskbarReady;
    private readonly int _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    public bool Registered { get; }

    public ShellEvents(Action toggle, Action taskbarReady)
    {
        _toggle = toggle;
        _taskbarReady = taskbarReady;
        _source = new HwndSource(new HwndSourceParameters("Walpicon.ShellEvents")
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP without WS_VISIBLE
            ExtendedWindowStyle = 0x80, // WS_EX_TOOLWINDOW
            Width = 0, Height = 0
        });
        _source.AddHook(OnMessage);
        Registered = RegisterHotKey(_source.Handle, Id, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'H');
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (_taskbarCreated != 0 && message == _taskbarCreated)
        {
            _source.Dispatcher.InvokeAsync(_taskbarReady);
            handled = true;
        }
        if (message == WM_HOTKEY && wParam == Id)
        {
            handled = true;
            _toggle();
        }
        return 0;
    }

    public void Dispose()
    {
        if (Registered) UnregisterHotKey(_source.Handle, Id);
        _source.RemoveHook(OnMessage);
        _source.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegisterWindowMessageW(string message);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint window, int id);
}
