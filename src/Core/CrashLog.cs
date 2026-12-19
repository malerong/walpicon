namespace Walpicon;

internal static class CrashLog
{
    private static readonly object Gate = new();

    // Logging must never replace the original exception, even on a full disk.
    internal static void Write(string source, Exception error, string? directory = null)
    {
        try
        {
            directory ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Walpicon");
            var cause = error.GetBaseException();
            var message = cause.Message.ReplaceLineEndings(" ").Replace('\t', ' ');
            var version = typeof(CrashLog).Assembly.GetName().Version;
            var line = $"{DateTimeOffset.Now:O} v{version} {source} {cause.GetType().Name} " +
                $"0x{cause.HResult:X8} {cause.TargetSite?.Name} {message[..Math.Min(message.Length, 400)]}";
            lock (Gate)
            {
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, "crash.log");
                if (File.Exists(path) && new FileInfo(path).Length >= 512 * 1024)
                    File.Move(path, path + ".1", overwrite: true);
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }
        catch (Exception) { /* Best effort only. */ }
    }
}
