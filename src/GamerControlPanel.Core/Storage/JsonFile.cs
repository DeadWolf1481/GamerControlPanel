using System.Diagnostics.CodeAnalysis;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GamerControlPanel.Core.Diagnostics;

namespace GamerControlPanel.Core.Storage;

/// <summary>
/// Reads and writes the app's JSON files. Writes are atomic (temp file + rename) so a crash or
/// power loss never leaves a half-written file. A file that cannot be parsed is renamed to
/// "*.corrupt-&lt;time&gt;" (kept for inspection) and defaults are used instead.
/// </summary>
public static class JsonFile
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            // Keeps non-ASCII text (e.g. Turkish letters) readable in the files.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    public static bool TryLoad<T>(string path, [NotNullWhen(true)] out T? value)
        where T : class
    {
        value = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            value = JsonSerializer.Deserialize<T>(stream, Options);
            return value is not null;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            Log.Warn($"Could not parse {path}; using defaults.", ex);
            Quarantine(path);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not read {path}.", ex);
            return false;
        }
    }

    public static T LoadOrCreate<T>(string path, Func<T> factory)
        where T : class =>
        TryLoad<T>(path, out var value) ? value : factory();

    /// <summary>Atomically replaces <paramref name="path"/>. Throws on I/O failure.</summary>
    public static void Save<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, value, Options);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Deep copy through JSON.</summary>
    public static T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(value, Options), Options)!;

    private static void Quarantine(string path)
    {
        try
        {
            File.Move(path, $"{path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not quarantine {path}.", ex);
        }
    }
}
