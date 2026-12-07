namespace GamerControlPanel.Core.Diagnostics;

/// <summary>
/// Tiny size-capped file logger. Logging is rare (start-up, errors), so a lock and a
/// synchronous append are cheaper than a logging framework. It never throws.
/// </summary>
public static class Log
{
    private const long MaxBytes = 1_000_000;
    private static readonly object Gate = new();
    private static string? _file;

    public static string? FilePath => _file;

    public static void Initialize(string logsDirectory)
    {
        Directory.CreateDirectory(logsDirectory);
        _file = Path.Combine(logsDirectory, "app.log");
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message, Exception? exception = null) => Write("WARN", message, exception);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        var file = _file;
        if (file is null)
        {
            return;
        }

        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        if (exception is not null)
        {
            line += Environment.NewLine + exception;
        }

        lock (Gate)
        {
            try
            {
                var info = new FileInfo(file);
                if (info.Exists && info.Length > MaxBytes)
                {
                    File.Move(file, Path.ChangeExtension(file, ".old.log"), overwrite: true);
                }

                Append(file, line);
            }
            catch (Exception ex)
            {
                // Never lose the log silently: write to a per-process file, with the reason.
                try
                {
                    var fallback = Path.Combine(Path.GetDirectoryName(file)!, $"app-{Environment.ProcessId}.log");
                    if (!File.Exists(fallback))
                    {
                        Append(fallback, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [WARN] Could not write {file}: {ex.GetType().Name}: {ex.Message}");
                    }

                    Append(fallback, line);
                }
                catch
                {
                    // Logging must never take the app down.
                }
            }
        }
    }

    private static void Append(string path, string line)
    {
        // Shared access: a log viewer or another copy of the app must not make writes fail.
        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(line);
    }
}
