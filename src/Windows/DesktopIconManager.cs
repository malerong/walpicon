using System.ComponentModel;

namespace Walpicon;

public sealed class DesktopIconManager
{
    internal const string AutoArrangeWarning =
        "Отключите «Вид → Упорядочить значки автоматически» в меню рабочего стола.";

    public DesktopIcon[] Capture()
    {
        DesktopIcon[]? list = null;
        try
        {
            using var view = new DesktopListView();
            list = view.Read();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Some Explorer versions or access policies only expose the Shell interface.
        }

        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) && list != null) return list;
        using var shell = new ShellDesktop();
        // Keep stable parsing names for duplicate captions and hidden extensions.
        // Explorer may use a different coordinate space than its internal ListView.
        if (list == null || list.Length != shell.Icons.Length) return shell.Icons;
        for (int i = 0; i < list.Length; i++)
        {
            var item = shell.Icons[i];
            if (list[i].Name != item.Name || list[i].X != item.X || list[i].Y != item.Y)
                return shell.Icons;
            list[i] = list[i] with { Id = item.Id };
        }
        return list;
    }

    public int Restore(DesktopIcon[] saved, CancellationToken token = default) =>
        Restore(saved, null, null, token);

    internal int Restore(DesktopIcon[] saved, Display[]? adaptFrom, MonitorArea[]? target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (DesktopListView.AutoArrangeEnabled()) throw new InvalidOperationException(AutoArrangeWarning);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            using var shell = new ShellDesktop();
            var moves = Match(saved, shell.Icons);
            if (adaptFrom != null && target != null)
                moves = LayoutMapper.Adapt(moves, shell.Icons, adaptFrom, target, shell.Spacing());
            token.ThrowIfCancellationRequested();
            return moves.Count == 0 ? 0 : shell.Position(moves);
        }

        using var list = new DesktopListView();
        var live = list.Read();
        var plan = Match(saved, live);
        if (adaptFrom != null && target != null)
            plan = LayoutMapper.Adapt(plan, live, adaptFrom, target, default);
        foreach (var (index, icon) in plan)
        {
            token.ThrowIfCancellationRequested();
            list.SetPosition(index, icon);
        }
        var actual = list.Read();
        return plan.Count(m => m.Index < actual.Length && actual[m.Index] == m.Target);
    }

    internal static List<(int Index, DesktopIcon Target)> Match(DesktopIcon[] saved, DesktopIcon[] current)
    {
        // Never guess between duplicate names, or move a new file with the same caption.
        static string Key(DesktopIcon i) => string.IsNullOrEmpty(i.Id) ? "name:" + i.Name : "id:" + i.Id;
        var targets = saved.ToLookup(Key, StringComparer.OrdinalIgnoreCase);
        var live = current.Select((icon, index) => (icon, index)).ToLookup(p => Key(p.icon), StringComparer.OrdinalIgnoreCase);
        var result = new List<(int, DesktopIcon)>();
        foreach (var group in live)
            if (group.Count() == 1 && targets[group.Key].Count() == 1)
                result.Add((group.First().index, targets[group.Key].First()));
        return result;
    }
}
