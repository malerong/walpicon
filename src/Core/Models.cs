using System.Text.Json.Serialization;

namespace Walpicon;

public sealed record DesktopIcon(string Name, [property: JsonRequired] int X,
    [property: JsonRequired] int Y, string? Id = null);

public sealed record Display([property: JsonRequired] int X, [property: JsonRequired] int Y,
    int Width, int Height, [property: JsonRequired] bool Primary);

internal sealed record LayoutProfile(Display[] Displays, DateTimeOffset SavedAt, DesktopIcon[] Icons);
internal sealed record Settings(bool AutoRestore = true);

internal static class Layout
{
    public static Display[] Order(IEnumerable<Display> displays) =>
        displays.OrderBy(d => d.X).ThenBy(d => d.Y).ThenByDescending(d => d.Primary)
            .ThenBy(d => d.Width).ThenBy(d => d.Height).ToArray();

    public static string Key(Display[] displays) =>
        string.Join("_", Order(displays).Select(d => $"{d.Width}x{d.Height}"));

    public static string Caption(Display[] displays) =>
        string.Join("  +  ", displays.Select(d => $"{d.Width} × {d.Height}"));

    public static string Details(Display[] displays) =>
        string.Join(Environment.NewLine, displays.Select((d, i) =>
            $"Экран {i+1}   {d.Width} × {d.Height}   ({d.X}, {d.Y}){(d.Primary ? "   Основной" : "")}"));

    public static string Count(int n, string one, string few, string many) =>
        $"{n} {(n % 100 is >= 11 and <= 14 ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many })}";
}
