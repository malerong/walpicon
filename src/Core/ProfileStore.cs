using System.Text.Json;

namespace Walpicon;

internal sealed record SavedProfile(string Path, LayoutProfile Data);

internal sealed class ProfileStore(string root)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public string Folder { get; } = Path.Combine(root, "Profiles");
    private readonly string _settings = Path.Combine(root, "settings.json");

    public static ProfileStore Open() => Open(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create), "Walpicon"),
        Path.Combine(AppContext.BaseDirectory, "Walpicon.Data"));

    public string? MigrationWarning { get; private set; }

    internal static ProfileStore Open(string root, string legacy)
    {
        var store = new ProfileStore(root);
        Directory.CreateDirectory(store.Folder);
        if (!Directory.Exists(legacy)) return store;
        try
        {
            if (IsLink(legacy)) throw new IOException();
            var oldProfiles = Path.Combine(legacy, "Profiles");
            if (Directory.Exists(oldProfiles))
            {
                if (IsLink(oldProfiles)) throw new IOException();
                foreach (var path in Directory.GetFiles(oldProfiles, "*.json"))
                    Import(path, Path.Combine(store.Folder, Path.GetFileName(path)));
                RemoveIfEmpty(oldProfiles);
            }
            var settings = Path.Combine(legacy, "settings.json");
            if (File.Exists(settings)) Import(settings, store._settings);
            RemoveIfEmpty(legacy);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            store.MigrationWarning = "Перенос не завершён. Оставшиеся файлы в Walpicon.Data будут перенесены при следующем запуске.";
        }
        return store;
    }

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static void RemoveIfEmpty(string folder)
    {
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    private static void Import(string source, string destination)
    {
        if (IsLink(source)) throw new IOException();
        string candidate = destination;
        // Never overwrite different data already in LocalAppData. An interrupted
        // transfer can resume without importing the same bytes a second time.
        for (int n = 1; File.Exists(candidate); n++)
        {
            if (!IsLink(candidate) && File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(candidate)))
            {
                File.Delete(source);
                return;
            }
            candidate = Path.Combine(Path.GetDirectoryName(destination)!,
                $"{Path.GetFileNameWithoutExtension(destination)}_import{n}.json");
        }
        File.Move(source, candidate);
    }

    public Settings ReadSettings() => !File.Exists(_settings) ? new() :
        JsonSerializer.Deserialize<Settings>(File.ReadAllText(_settings)) ?? new();

    public void SaveSettings(Settings value) => Write(_settings, value);

    public SavedProfile[] List(out int invalid)
    {
        invalid = 0;
        var profiles = new List<SavedProfile>();
        if (Directory.Exists(Folder))
        {
            foreach (var path in Directory.EnumerateFiles(Folder, "*.json"))
            {
                try { profiles.Add(new(path, Read(path))); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
                {
                    invalid++;
                }
            }
        }
        return profiles.OrderByDescending(p => p.Data.SavedAt).ToArray();
    }

    public LayoutProfile Read(string path)
    {
        using var stream = File.OpenRead(path);
        var profile = JsonSerializer.Deserialize<LayoutProfile>(stream);
        Validate(profile);
        return profile!;
    }

    private static void Validate(LayoutProfile? profile)
    {
        if (profile is not { Displays.Length: > 0, Icons.Length: > 0 } ||
            profile.SavedAt == default ||
            profile.Displays.Any(d => d is not { Width: > 0, Height: > 0 }) ||
            profile.Displays.Count(d => d.Primary) != 1 ||
            profile.Icons.Any(i => i == null || string.IsNullOrEmpty(i.Name)))
            throw new InvalidDataException("Профиль повреждён.");
        long width = profile.Displays.Max(d => (long)d.X + d.Width) - profile.Displays.Min(d => d.X);
        long height = profile.Displays.Max(d => (long)d.Y + d.Height) - profile.Displays.Min(d => d.Y);
        // Allow both virtual-origin and primary-origin coordinates, with a margin for icon cells.
        if (profile.Icons.Any(i => Math.Abs((long)i.X) > width + 512 || Math.Abs((long)i.Y) > height + 512))
            throw new InvalidDataException("Координаты значков выходят за пределы рабочего стола.");
    }

    public void Save(LayoutProfile profile)
    {
        if (profile.Icons.Length == 0) throw new InvalidDataException("Нет значков для сохранения.");
        Validate(profile);
        var existing = List(out _).FirstOrDefault(p => p.Data.Displays.SequenceEqual(profile.Displays));
        var key = Layout.Key(profile.Displays);
        var path = Path.Combine(Folder, key + ".json");
        // Preserve other monitor arrangements, including different primary displays.
        for (int i = 2; existing == null && File.Exists(path); i++)
            path = Path.Combine(Folder, $"{key}_{i}.json");
        Write(existing?.Path ?? path, profile);
    }

    private static void Write<T>(string path, T data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, Options);
                stream.Flush(true);
            }
            // Both names are in the same directory. Publish only after a durable flush.
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    break;
                }
                // A short-lived reader can prevent replacing the destination on Windows.
                catch (IOException ex) when (attempt < 4 && (ex.HResult & 0xFFFF) is 32 or 33 or 1175)
                {
                    Thread.Sleep(15 << attempt);
                }
            }
        }
        finally { File.Delete(temp); }
    }
}
