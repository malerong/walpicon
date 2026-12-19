using System.Windows.Threading;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using Walpicon;

internal static class Program
{
    [DllImport("user32.dll")] private static extern nint GetThreadDpiAwarenessContext();
    [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--desktop"))
        {
            Console.WriteLine("Displays = " + Layout.Key(DisplayWatcher.Current()));
            Console.WriteLine("Icons hidden = " + new DesktopVisibility().IsHidden);
            Console.WriteLine("LVS_AUTOARRANGE = " + DesktopListView.AutoArrangeEnabled());
            Check(AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), -4), "PerMonitorV2 thread DPI");
            using var view = new DesktopListView();
            var items = view.Read();
            Console.WriteLine("ListView count = " + items.Length);
            using var shell = new ShellDesktop();
            Console.WriteLine("Shell count = " + shell.Icons.Length);
            Console.WriteLine("IDs = " + shell.Icons.Count(i => !string.IsNullOrEmpty(i.Id)));
            Console.WriteLine("Same names & coordinates = " + items.Intersect(shell.Icons.Select(i => i with { Id = null })).Count());
            var captured = new DesktopIconManager().Capture();
            int matchCount = DesktopIconManager.Match(captured, shell.Icons).Count;
            Check(captured.Length == shell.Icons.Length && matchCount == captured.Length, $"Shell roundtrip ({matchCount} icons)");
            Console.WriteLine("Shell spacing = " + shell.Spacing());
            if (args.Contains("--preview-profiles"))
            {
                var areas = DisplayWatcher.Areas();
                var local = new ProfileStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Walpicon"));
                foreach (var profile in local.List(out _))
                {
                    var matched = DesktopIconManager.Match(profile.Data.Icons, shell.Icons);
                    var projected = LayoutMapper.Adapt(matched, shell.Icons, profile.Data.Displays, areas, shell.Spacing());
                    Check(projected.Count == matched.Count && projected.Count > 0 &&
                        projected.Select(m => (m.Target.X, m.Target.Y)).Distinct().Count() == matched.Count,
                        $"preview {Layout.Key(profile.Data.Displays)}, {projected.Count} unique positions");
                }
            }
        }

        foreach (var (x,y) in new[] { (-1920, -1080), (-1, 0), (0, -1), (-32768, 32767), (32767, -32768) })
        {
            long packed = DesktopListView.PackPosition(x, y).ToInt64();
            Check((short)packed == x && (packed >> 16) == y, $"signed LPARAM {x}, {y}");
        }
        var left = new Display(-1920, -120, 1920, 1080, false);
        var main = new Display(0, 0, 2560, 1440, true);
        var screens = Layout.Order([main, left]);
        Check(Layout.Key(screens) == "1920x1080_2560x1440", "stable display order");
        DesktopIcon[] icons = [new("Документ", -40000, 50, "a"), new("Документ", 80, 90, "b")];
        var plan = DesktopIconManager.Match(icons, [icons[1], new("Новый", 0, 0), icons[0]]);
        Check(plan.Count == 2 && plan[1].Index == 2 && plan[1].Target.X == -40000, "duplicate labels and signed positions");
        Check(DesktopIconManager.Match(icons, [new("Документ", 0, 0, "c")]).Count == 0, "unknown icons");
        TestSwitch();
        var root = Path.Combine(Path.GetTempPath(), "Walpicon.Tests." + Guid.NewGuid().ToString("N"));
        var store = new ProfileStore(root);
        try
        {
            store.SaveSettings(new(false));
            Check(!store.ReadSettings().AutoRestore, "settings");
            TestPersistence(root, store);
            var data = new LayoutProfile(screens, DateTimeOffset.UtcNow, [icons[0] with { X = -1200 }, icons[1]]);
            store.Save(data);
            store.Save(data with { Icons = [icons[1]] });
            Check(store.List(out _).Single().Data.Icons.Single() == icons[1], "update and JSON roundtrip");
            store.Save(data with { Displays = [left with { Y = 0 }, main] });
            File.WriteAllText(Path.Combine(store.Folder, "broken.json"), "{");
            string valid = File.ReadAllText(Path.Combine(store.Folder, Layout.Key(screens) + ".json"));
            File.WriteAllText(Path.Combine(store.Folder, "incomplete.json"), valid.Replace("\"X\": 80,", ""));
            File.WriteAllText(Path.Combine(store.Folder, "overflow.json"), valid.Replace("\"Y\": 90", "\"Y\": -2147483648"));
            Check(store.List(out int invalid).Length == 2 && invalid == 3, "different layouts, malformed or missing coordinates");
            TestMigration(root, data);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

        using var watcher = new DisplayWatcher();
        int calls = 0;
        var frame = new DispatcherFrame();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        watcher.Settled += () => calls++;
        var restart = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        restart.Tick += (_, _) =>
        {
            restart.Stop();
            watcher.OnPowerModeChanged(null, new PowerModeChangedEventArgs(PowerModes.Resume));
        };
        var finish = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2300) };
        finish.Tick += (_, _) => { finish.Stop(); frame.Continue = false; };
        long elapsed = 0;
        watcher.Settled += () => elapsed = stopwatch.ElapsedMilliseconds;
        watcher.Schedule();
        restart.Start();
        finish.Start();
        Dispatcher.PushFrame(frame);
        Check(calls == 1 && elapsed >= 1850, "display and resume coalesced 1500 ms after last event");
    }

    static void TestPersistence(string root, ProfileStore store)
    {
        var path = Path.Combine(root, "settings.json");
        bool failed = false;
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            try { store.SaveSettings(new(true)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed = true; }
        }
        Check(failed && !store.ReadSettings().AutoRestore && !Directory.EnumerateFiles(root, "*.tmp").Any(),
            "locked target preserves settings and cleans up temporary file");
        using (var locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var unlock = Task.Run(() => { Thread.Sleep(50); locked.Dispose(); });
            store.SaveSettings(new(true));
            unlock.GetAwaiter().GetResult();
        }
        Check(store.ReadSettings().AutoRestore, "atomic replacement after a transient lock");
        CrashLog.Write("test", new InvalidOperationException("line one\nline two"), root);
        var line = File.ReadAllLines(Path.Combine(root, "crash.log")).Single();
        Check(line.Contains("InvalidOperationException") && line.Contains("line one line two"), "single-line crash log");
        CrashLog.Write("test", new IOException(), path);
        Check(store.ReadSettings().AutoRestore, "unwritable log directory is harmless");
    }

    static void TestMigration(string root, LayoutProfile data)
    {
        var old = Path.Combine(root, "portable", "Walpicon.Data");
        var appData = Path.Combine(root, "AppData", "Walpicon");
        var legacy = new ProfileStore(old);
        legacy.Save(data);
        legacy.SaveSettings(new(false));
        var imported = ProfileStore.Open(appData, old);
        Check(imported.MigrationWarning == null && !Directory.Exists(old) &&
            !imported.ReadSettings().AutoRestore && imported.List(out _).Single().Data.Icons.SequenceEqual(data.Icons),
            "first run migrates profiles and settings and removes empty directories");
        Check(ProfileStore.Open(appData, old).List(out _).Length == 1 && !Directory.Exists(old),
            "repeat launch creates nothing near executable");
        legacy.Save(data);
        legacy.SaveSettings(new(true));
        Check(ProfileStore.Open(appData, old).List(out _).Length == 1 && !imported.ReadSettings().AutoRestore &&
            File.Exists(Path.Combine(appData, "settings_import1.json")), "deduplicate files and preserve conflicting settings");
        legacy.Save(data with { Icons = [data.Icons[1]] });
        File.WriteAllText(Path.Combine(old, "personal.txt"), "keep");
        Check(ProfileStore.Open(appData, old).List(out _).Length == 2 &&
            File.Exists(Path.Combine(old, "personal.txt")), "preserve different profiles and unrelated files");
    }

    static void TestSwitch()
    {
        var shortScreen = new Display(0, 0, 1920, 1080, true);
        var tallScreen = shortScreen with { Height = 1200 };
        var target = new MonitorArea(shortScreen, 0, 0, 1920, 1032);
        DesktopIcon[] saved = [new("A", 17, 2), new("B", 112, 124), new("C", 1822, 978)];
        DesktopIcon[] live = [new("A", 166, 2), new("B", 242, 102), new("C", 318, 202), new("D", 14, 2)];
        var moves = DesktopIconManager.Match(saved, live);
        var adapted = LayoutMapper.Adapt(moves, live, [tallScreen], [target], (76, 100));
        Check(adapted.Count == 3 && adapted.All(m => m.Target.X >= 14 && m.Target.X < 1920 &&
            m.Target.Y >= 2 && m.Target.Y < 1032 && (m.Target.X - 14) % 76 == 0 &&
            (m.Target.Y - 2) % 100 == 0 && (m.Target.X, m.Target.Y) != (14, 2)) &&
            adapted.Select(m => (m.Target.X, m.Target.Y)).Distinct().Count() == 3, "switch grids, reserve unmatched and avoid collisions");
        Check(saved[2].Y == 978 && live[0].X == 166, "source and live snapshots unchanged");
        var left = new Display(-1920, 0, 1920, 1080, false);
        var dual = LayoutMapper.Adapt([(0, new("A", -1906, 2)), (1, new("B", 14, 2))],
            live[..2], [left, shortScreen], [target], (76, 100));
        Check(dual[0].Target.Name == "B" && dual[0].Target.X != dual[1].Target.X, "disconnected left screen");
        var added = LayoutMapper.Adapt(moves, live, [tallScreen],
            [new(left, -1920, 0, 1920, 1080), target], (76, 100));
        Check(added.All(m => m.Target.X >= 1920), "virtual origin with added left screen");
        bool rejected = false;
        try { LayoutMapper.Adapt(moves, live, [tallScreen], [target with { Width = 60, Height = 40 }], (76, 100)); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "abort before positioning if grid is full");
    }

    static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
}
