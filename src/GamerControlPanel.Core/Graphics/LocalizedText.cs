using System.Text.Json;
using System.Text.Json.Serialization;

namespace GamerControlPanel.Core.Graphics;

/// <summary>
/// Text in the data files: either one string for every language (a setting name or value as
/// it appears in the game's English menu) or an object with one string per language:
/// <c>{ "tr": "...", "en": "..." }</c>.
/// </summary>
[JsonConverter(typeof(LocalizedTextConverter))]
public sealed class LocalizedText
{
    private const string AnyLanguage = "";
    private readonly Dictionary<string, string> _values;

    public LocalizedText(string text)
    {
        _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(text))
        {
            _values[AnyLanguage] = text;
        }
    }

    public LocalizedText(IReadOnlyDictionary<string, string> values)
    {
        _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (language, text) in values)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                _values[language] = text;
            }
        }
    }

    /// <summary>One text for every language.</summary>
    public bool IsLanguageNeutral => _values.ContainsKey(AnyLanguage);

    public bool IsEmpty => _values.Count == 0;

    public IEnumerable<string> Languages => _values.Keys.Where(k => k != AnyLanguage);

    /// <summary>The text in <paramref name="language"/>; else English; else any text there is.</summary>
    public string Get(string language)
    {
        if (_values.TryGetValue(AnyLanguage, out var neutral))
        {
            return neutral;
        }

        if (_values.TryGetValue(language, out var text) || _values.TryGetValue("en", out text))
        {
            return text;
        }

        return _values.Values.FirstOrDefault() ?? "";
    }

    /// <summary>True if there is a text written for this language (or one text for all).</summary>
    public bool Has(string language) => _values.ContainsKey(AnyLanguage) || _values.ContainsKey(language);

    public override string ToString() => Get("en");

    internal void Write(Utf8JsonWriter writer)
    {
        if (_values.TryGetValue(AnyLanguage, out var neutral))
        {
            writer.WriteStringValue(neutral);
            return;
        }

        writer.WriteStartObject();
        foreach (var (language, text) in _values)
        {
            writer.WriteString(language, text);
        }

        writer.WriteEndObject();
    }
}

internal sealed class LocalizedTextConverter : JsonConverter<LocalizedText>
{
    public override LocalizedText? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.String:
                return new LocalizedText(reader.GetString() ?? "");
            case JsonTokenType.StartObject:
                var values = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options) ?? [];
                return new LocalizedText(values);
            default:
                throw new JsonException($"Expected a text or an object with one text per language, got {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options) => value.Write(writer);
}
