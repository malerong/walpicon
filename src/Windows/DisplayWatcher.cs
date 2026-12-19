using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Walpicon;

internal sealed class DisplayWatcher : IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
    private bool _disposed;
    public event Action? Settled;
    public event Action? Changing;

    public DisplayWatcher()
    {
        _timer.Tick += OnTick;
        SystemEvents.DisplaySettingsChanged += OnChange;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    internal void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) _timer.Dispatcher.InvokeAsync(Schedule);
    }

    private void OnChange(object? sender, EventArgs e) => _timer.Dispatcher.InvokeAsync(Schedule);

    public void Schedule()
    {
        if (_disposed) return;
        _timer.Stop();
        Changing?.Invoke();
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _timer.Stop();
        Settled?.Invoke();
    }

    public void Dispose()
    {
        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnChange;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    // Read fresh virtual-desktop coordinates, including negative origins.
    public static Display[] Current() => Areas().Select(a => a.Screen).ToArray();

    public static MonitorArea[] Areas()
    {
        var screens = new List<MonitorArea>();
        if (!EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(monitor, ref info)) return false;
            var r = info.Monitor;
            var w = info.Work;
            screens.Add(new(new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, (info.Flags & 1) != 0),
                w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top));
            return true;
        }, 0) || screens.Count == 0 || screens.Count(d => d.Screen.Primary) != 1)
            throw new Win32Exception("Не удалось определить конфигурацию экранов.");
        return screens.OrderBy(a => a.Screen.X).ThenBy(a => a.Screen.Y).ToArray();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
    private delegate bool MonitorCallback(nint handle, nint hdc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
}
