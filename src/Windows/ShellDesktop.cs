using System.Runtime.InteropServices;

namespace Walpicon;

internal sealed class ShellDesktop : IDisposable
{
    private readonly List<object> _objects = [];
    private readonly List<nint> _pidls = [];
    private readonly IFolderView _view;
    public DesktopIcon[] Icons { get; }

    public ShellDesktop()
    {
        try
        {
            var clsid = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
            var windows = (IShellWindows)Keep(Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true)!)!);
            object location = 0, root = null!;
            var desktop = (IServiceProvider)Keep(windows.FindWindowSW(ref location, ref root, 8, out _, 1));
            Guid service = new("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid = typeof(IShellBrowser).GUID;
            var browser = (IShellBrowser)Keep(desktop.QueryService(ref service, ref iid));
            _view = (IFolderView)Keep(browser.QueryActiveShellView());
            _view.ItemCount(2, out int count); // SVGIO_ALLVIEW
            Icons = new DesktopIcon[count];
            for (int i = 0; i < count; i++)
            {
                _view.Item(i, out var pidl);
                if (pidl == 0) throw new InvalidOperationException("Состав рабочего стола изменился.");
                _pidls.Add(pidl);
                _view.GetItemPosition(pidl, out var point);
                Marshal.ThrowExceptionForHR(SHGetNameFromIDList(pidl, 0, out var name));
                SHGetNameFromIDList(pidl, 0x80028000, out var id); // SIGDN_DESKTOPABSOLUTEPARSING
                Icons[i] = new(name, point.X, point.Y, id);
            }
            _view.ItemCount(2, out int now);
            if (count != now) throw new InvalidOperationException("Состав рабочего стола изменился.");
        }
        catch { Dispose(); throw; }
    }

    private object Keep(object obj)
    {
        if (obj == null) throw new InvalidOperationException("Рабочий стол пока недоступен.");
        _objects.Add(obj);
        return obj;
    }

    public (int X, int Y) Spacing()
    {
        return _view.GetSpacing(out var size) >= 0 ? (size.X, size.Y) : default;
    }

    public int Position(List<(int Index, DesktopIcon Target)> moves)
    {
        int hr = _view.GetAutoArrange();
        Marshal.ThrowExceptionForHR(hr);
        if (hr == 0) throw new InvalidOperationException(DesktopIconManager.AutoArrangeWarning);
        var ids = moves.Select(m => _pidls[m.Index]).ToArray();
        var points = moves.Select(m => new Point { X = m.Target.X, Y = m.Target.Y }).ToArray();
        _view.SelectAndPositionItems(ids.Length, ids, points, 0x80); // SVSI_POSITIONITEM
        int placed = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            _view.GetItemPosition(ids[i], out var actual);
            if (points[i].X == actual.X && points[i].Y == actual.Y) placed++;
        }
        return placed;
    }

    public void Dispose()
    {
        foreach (var pidl in _pidls) Marshal.FreeCoTaskMem(pidl);
        _pidls.Clear();
        for (int i = _objects.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(_objects[i]);
        _objects.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("shell32.dll")]
    private static extern int SHGetNameFromIDList(nint pidl, uint type, [MarshalAs(UnmanagedType.LPWStr)] out string name);

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    private interface IShellWindows
    {
        [DispId(0x60020008)]
        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([MarshalAs(UnmanagedType.Struct)] ref object location,
            [MarshalAs(UnmanagedType.Struct)] ref object root, int windowClass, out int hwnd, int options);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object QueryService(ref Guid service, ref Guid iid);
    }

    // Unused slots preserve the binary order specified by shobjidl_core.h.
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB();
        void RemoveMenusSB(); void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB();
        void BrowseObject(); void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object QueryActiveShellView();
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder();
        void Item(int index, out nint pidl);
        void ItemCount(uint flags, out int count);
        void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
        void GetItemPosition(nint pidl, out Point point);
        [PreserveSig] int GetSpacing(out Point spacing);
        void GetDefaultSpacing();
        [PreserveSig] int GetAutoArrange();
        void SelectItem();
        void SelectAndPositionItems(int count,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] nint[] pidls,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Point[] points, uint flags);
    }
}
