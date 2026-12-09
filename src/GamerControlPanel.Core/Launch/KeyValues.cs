using System.Text;

namespace GamerControlPanel.Core.Launch;

/// <summary>
/// Reads Valve's text KeyValues format (libraryfolders.vdf, appmanifest_*.acf):
/// <c>"key" "value"</c> pairs and <c>"key" { ... }</c> blocks, with // comments.
/// Keys are compared case-insensitively, as Steam does.
/// </summary>
public sealed class KeyValues
{
    private KeyValues(string? value, Dictionary<string, KeyValues>? children)
    {
        Value = value;
        Children = children ?? new Dictionary<string, KeyValues>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The text of a "key" "value" pair; null for a block.</summary>
    public string? Value { get; }

    public IReadOnlyDictionary<string, KeyValues> Children { get; }

    public KeyValues? this[string key] => Children.TryGetValue(key, out var child) ? child : null;

    /// <summary>The value of a child pair, or null.</summary>
    public string? Get(string key) => this[key]?.Value;

    /// <summary>Parses a file's text. Returns the root block (its children are the top-level keys).</summary>
    public static KeyValues Parse(string text)
    {
        var position = 0;
        return ReadBlock(text, ref position, topLevel: true);
    }

    private static KeyValues ReadBlock(string text, ref int position, bool topLevel)
    {
        var children = new Dictionary<string, KeyValues>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var key = NextToken(text, ref position, out var keyKind);
            if (keyKind == TokenKind.End || keyKind == TokenKind.Close)
            {
                if (keyKind == TokenKind.End && !topLevel)
                {
                    throw new FormatException("Unexpected end of file in a block.");
                }

                return new KeyValues(null, children);
            }

            if (keyKind != TokenKind.String)
            {
                throw new FormatException($"Expected a key at {position}.");
            }

            var value = NextToken(text, ref position, out var valueKind);
            switch (valueKind)
            {
                case TokenKind.String:
                    children[key!] = new KeyValues(value, null);
                    break;
                case TokenKind.Open:
                    children[key!] = ReadBlock(text, ref position, topLevel: false);
                    break;
                default:
                    throw new FormatException($"Expected a value for \"{key}\".");
            }
        }
    }

    private enum TokenKind { String, Open, Close, End }

    private static string? NextToken(string text, ref int position, out TokenKind kind)
    {
        while (position < text.Length)
        {
            var c = text[position];
            if (char.IsWhiteSpace(c))
            {
                position++;
            }
            else if (c == '/' && position + 1 < text.Length && text[position + 1] == '/')
            {
                while (position < text.Length && text[position] != '\n')
                {
                    position++;
                }
            }
            else if (c == '[')
            {
                // Conditions such as [$WIN32]: not used in these files; skipped.
                while (position < text.Length && text[position] != ']')
                {
                    position++;
                }

                position++;
            }
            else
            {
                break;
            }
        }

        if (position >= text.Length)
        {
            kind = TokenKind.End;
            return null;
        }

        var first = text[position];
        if (first == '{')
        {
            position++;
            kind = TokenKind.Open;
            return null;
        }

        if (first == '}')
        {
            position++;
            kind = TokenKind.Close;
            return null;
        }

        var builder = new StringBuilder();
        if (first == '"')
        {
            position++;
            while (position < text.Length && text[position] != '"')
            {
                var c = text[position++];
                if (c == '\\' && position < text.Length)
                {
                    var escaped = text[position++];
                    builder.Append(escaped switch { 'n' => '\n', 't' => '\t', _ => escaped });
                }
                else
                {
                    builder.Append(c);
                }
            }

            position++; // closing quote
        }
        else
        {
            while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not ('{' or '}' or '"'))
            {
                builder.Append(text[position++]);
            }
        }

        kind = TokenKind.String;
        return builder.ToString();
    }
}
