using System.Runtime.InteropServices;

namespace Walpicon;

internal sealed class DesktopVisibility
{
    private const int SW_HIDE = 0, SW_SHOW = 5, GWL_STYLE = -16, WS_VISIBLE = 0x10000000;
    private readonly object _gate = new();
    private bool _hiddenByUs;

    private static bool Visible(nint list) => (GetWindowLongW(list, GWL_STYLE) & WS_VISIBLE) != 0;

    public bool IsHidden => !Visible(DesktopListView.FindDesktop(out _));

    public bool Toggle()
    {
        lock (_gate)
        {
            var list = DesktopListView.FindDesktop(out _);
            bool hide = Visible(list);
            // ShowWindow returns the previous visibility, not success.
            if (hide) _hiddenByUs = true;
            ShowWindow(list, hide ? SW_HIDE : SW_SHOW);
            if (Visible(list) == hide)
                throw new InvalidOperationException("Проводник не изменил видимость значков. Повторите попытку.");
            _hiddenByUs = hide;
            return hide;
        }
    }

    public void Restore()
    {
        lock (_gate)
        {
            if (!_hiddenByUs) return;
            try
            {
                var list = DesktopListView.FindDesktop(out _);
                if (!Visible(list)) ShowWindow(list, SW_SHOW);
                _hiddenByUs = !Visible(list);
            }
            catch (InvalidOperationException) { /* Explorer may already be shutting down. */ }
        }
    }

    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
}
