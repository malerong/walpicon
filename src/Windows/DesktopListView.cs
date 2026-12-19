using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Walpicon;

// Explorer owns SysListView32. LVM_* messages with pointer parameters
// require buffers in that process. This adapter only accepts the desktop.
internal sealed class DesktopListView : IDisposable
{
    private const uint LvmGetItemCount = 0x1004, LvmGetItemPosition = 0x1010,
        LvmSetItemPosition = 0x100F, LvmSetItemPosition32 = 0x1031, LvmGetItemTextW = 0x1073;
    private const int TextLength = 1024, HeaderSize = 128;
    private const int GWL_STYLE = -16, LVS_AUTOARRANGE = 0x0100;
    private readonly nint _memory;
    private readonly SafeProcessHandle _process;
    private readonly uint _owner;

    public DesktopListView()
    {
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("Требуется Walpicon x64.");
        FindDesktop(out _owner);
        const uint vmOperation = 8, vmRead = 16, vmWrite = 32;
        _process = OpenProcess(vmOperation | vmRead | vmWrite, false, _owner);
        if (_process.IsInvalid)
        {
            var error = new Win32Exception();
            _process.Dispose();
            throw error;
        }
        _memory = VirtualAllocEx(_process, 0, HeaderSize + TextLength * 2, 0x3000, 0x04);
        if (_memory == 0)
        {
            var error = new Win32Exception();
            _process.Dispose();
            throw error;
        }
    }

    internal static nint FindDesktop(out uint owner)
    {
        var shell = GetShellWindow();
        GetWindowThreadProcessId(shell, out owner);
        if (shell == 0 || owner == 0) throw new InvalidOperationException("Проводник недоступен.");
        var list = FindList(shell, owner);
        if (list != 0) return list;
        foreach (var cls in new[] { "Progman", "WorkerW" })
        {
            nint host = 0;
            while ((host = FindWindowExW(0, host, cls, null)) != 0)
            {
                if (host == shell) continue;
                list = FindList(host, owner);
                if (list != 0) return list;
            }
        }
        throw new InvalidOperationException("Список значков рабочего стола недоступен.");
    }

    private static nint FindList(nint host, uint owner)
    {
        var view = FindWindowExW(host, 0, "SHELLDLL_DefView", null);
        if (view == 0) return 0;
        var list = FindWindowExW(view, 0, "SysListView32", null);
        return list != 0 && GetWindowThreadProcessId(list, out var pid) != 0 && pid == owner ? list : 0;
    }

    internal static bool AutoArrangeEnabled()
    {
        try { return (GetWindowLongW(FindDesktop(out _), GWL_STYLE) & LVS_AUTOARRANGE) != 0; }
        catch (InvalidOperationException) { return false; } // Shell still checks IFolderView.GetAutoArrange.
    }

    private nint Send(uint message, int index = 0, nint argument = 0)
    {
        // Never send a pointer allocated in the old Explorer to a replacement process.
        var window = FindDesktop(out var owner);
        if (owner != _owner) throw new InvalidOperationException("Проводник перезапущен. Повторите операцию.");
        if (SendMessageTimeoutW(window, message, index, argument, 0x23, 2000, out var result) == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Проводник не отвечает.");
        return result;
    }

    public DesktopIcon[] Read()
    {
        int count = checked((int)Send(LvmGetItemCount));
        var icons = new DesktopIcon[count];
        // LVITEMW offsets on x64: mask 0, iItem 4, pszText 24, cchTextMax 32.
        var header = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32LittleEndian(header, 1);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(24), _memory + HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(32), TextLength);
        var text = new byte[TextLength * 2];
        var point = new byte[8];
        for (int i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), i);
            Write(header);
            int length = checked((int)Send(LvmGetItemTextW, i, _memory));
            if (length <= 0 || length >= TextLength || Send(LvmGetItemPosition, i, _memory) == 0)
                throw new InvalidOperationException("Не удалось прочитать все значки.");
            ReadBytes(_memory + HeaderSize, text, length * 2);
            ReadBytes(_memory, point, 8);
            icons[i] = new(Encoding.Unicode.GetString(text, 0, length * 2),
                BitConverter.ToInt32(point), BitConverter.ToInt32(point, 4));
        }
        if (Send(LvmGetItemCount) != count) throw new InvalidOperationException("Состав рабочего стола изменился.");
        return icons;
    }

    internal static IntPtr PackPosition(int x, int y) =>
        unchecked((IntPtr)(((short)y << 16) | ((ushort)x)));

    // Only for Windows builds before 1809. Prefer IFolderView on modern Explorer.
    public void SetPosition(int index, DesktopIcon icon)
    {
        if (AutoArrangeEnabled())
            throw new InvalidOperationException(DesktopIconManager.AutoArrangeWarning);
        if (icon.X is >= short.MinValue and <= short.MaxValue && icon.Y is >= short.MinValue and <= short.MaxValue)
        {
            if (Send(LvmSetItemPosition, index, PackPosition(icon.X, icon.Y)) == 0)
                throw new InvalidOperationException("Не удалось переместить значок.");
        }
        else
        {
            var point = new byte[8];
            BitConverter.TryWriteBytes(point, icon.X);
            BitConverter.TryWriteBytes(point.AsSpan(4), icon.Y);
            Write(point);
            Send(LvmSetItemPosition32, index, _memory);
        }
    }

    private void Write(byte[] data)
    {
        if (!WriteProcessMemory(_process, _memory, data, (nuint)data.Length, out var bytes) || bytes != (nuint)data.Length)
            throw new Win32Exception();
    }

    private void ReadBytes(nint address, byte[] buffer, int size)
    {
        if (!ReadProcessMemory(_process, address, buffer, (nuint)size, out var bytes) || bytes != (nuint)size)
            throw new Win32Exception();
    }

    public void Dispose()
    {
        if (_process.IsClosed) return;
        VirtualFreeEx(_process, _memory, 0, 0x8000);
        _process.Dispose();
    }

    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wp, nint lp, uint flags, uint timeout, out nint result);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint VirtualAllocEx(SafeProcessHandle process, nint address, nuint size, uint type, uint protect);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFreeEx(SafeProcessHandle process, nint address, nuint size, uint type);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] buffer, nuint size, out nuint read);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(SafeProcessHandle process, nint address, byte[] buffer, nuint size, out nuint written);
}
