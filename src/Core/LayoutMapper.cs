namespace Walpicon;

internal sealed record MonitorArea(Display Screen, int X, int Y, int Width, int Height);

// Only manual switches across different configurations use this projection.
internal static class LayoutMapper
{
    private readonly record struct Cell(int X, int Y);

    public static List<(int Index, DesktopIcon Target)> Adapt(
        List<(int Index, DesktopIcon Target)> moves, DesktopIcon[] live,
        Display[] source, MonitorArea[] destination, (int X, int Y) spacing)
    {
        if (moves.Count == 0) return moves;
        var origin = Origin(source, moves.Select(m => m.Target));
        var targetOrigin = Origin(destination.Select(d => d.Screen), live);
        var targets = destination.OrderByDescending(a => a.Screen.Primary).ToArray();
        var sources = source.OrderByDescending(s => s.Primary).ToArray();
        var movable = moves.Select(m => m.Index).ToHashSet();
        var cells = targets.Select(area => Grid(area, targetOrigin, live, movable, spacing)).ToArray();
        var result = new List<(int, DesktopIcon)>();

        // Place the main screen first when several source monitors share one target.
        var mapped = moves.Select(m =>
        {
            long x = (long)m.Target.X + origin.X, y = (long)m.Target.Y + origin.Y;
            int index = Array.FindIndex(sources, d => x >= d.X && x < (long)d.X + d.Width &&
                y >= d.Y && y < (long)d.Y + d.Height);
            return (m.Index, m.Target, Source: Math.Max(index, 0), X: x, Y: y);
        });
        foreach (var m in mapped.OrderBy(m => m.Source))
        {
            int target = m.Source < targets.Length ? m.Source : 0;
            var from = sources[m.Source];
            var to = targets[target].Screen;
            double x = to.X - targetOrigin.X + (m.X - from.X) * (double)to.Width / from.Width;
            double y = to.Y - targetOrigin.Y + (m.Y - from.Y) * (double)to.Height / from.Height;
            var free = cells[target];
            if (free.Count == 0)
                throw new InvalidOperationException("На экране не хватает свободных мест. Раскладка не изменена.");
            var nearest = free.MinBy(c => (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y));
            free.Remove(nearest);
            result.Add((m.Index, m.Target with { X = nearest.X, Y = nearest.Y }));
        }
        return result;
    }

    // ListView coordinates normally start at the upper-left corner of the virtual desktop.
    // Accept signed coordinates from profiles relative to the primary monitor too.
    private static Cell Origin(IEnumerable<Display> screens, IEnumerable<DesktopIcon> icons) =>
        new(icons.Any(i => i.X < -16) ? 0 : screens.Min(d => d.X),
            icons.Any(i => i.Y < -16) ? 0 : screens.Min(d => d.Y));

    private static List<Cell> Grid(MonitorArea area, Cell origin, DesktopIcon[] live,
        HashSet<int> movable, (int X, int Y) spacing)
    {
        int left = area.X - origin.X, top = area.Y - origin.Y;
        var local = live.Where(i => i.X >= left && i.X < left + area.Width &&
            i.Y >= top && i.Y < top + area.Height).ToArray();
        var (dx, startX) = Axis(local.Select(i => i.X - left), spacing.X, 76, 14);
        var (dy, startY) = Axis(local.Select(i => i.Y - top), spacing.Y, 100, 2);
        var fixedIcons = live.Where((_, i) => !movable.Contains(i)).ToArray();
        var cells = new List<Cell>();
        for (int x = left + startX; x + dx * 0.65 <= left + area.Width; x += dx)
        for (int y = top + startY; y + dy * 0.75 <= top + area.Height; y += dy)
            if (!fixedIcons.Any(i => Math.Abs((long)i.X - x) < dx * 0.7 && Math.Abs((long)i.Y - y) < dy * 0.7))
                cells.Add(new(x, y));
        return cells;
    }

    private static (int Step, int Start) Axis(IEnumerable<int> offsets, int reported, int fallback, int margin)
    {
        var sorted = offsets.Distinct().Order().ToArray();
        int step = reported is >= 24 and <= 1024 ? reported : fallback;
        // Some Shell views report the default spacing instead of the scaled grid.
        var common = sorted.Zip(sorted.Skip(1), (a, b) => b - a)
            .Where(d => d >= step * 0.6 && d < step * 1.6)
            .GroupBy(d => d).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (common?.Count() >= 3) step = common.Key;
        var residue = sorted.GroupBy(p => p % step).OrderByDescending(g => g.Count()).FirstOrDefault();
        return (step, residue?.Key ?? margin);
    }
}
