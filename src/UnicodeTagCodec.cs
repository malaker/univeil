using System.Text;

namespace Univeil;

/// <summary>
/// Encodes and decodes printable ASCII text using Unicode Plane 14 Tag characters (U+E0020–U+E007E).
/// </summary>
public static class UnicodeTagCodec
{
    private const int TagOffset = 0xE0000;
    private const int MinAscii = 32;
    private const int MaxAscii = 126;
    private const int MinTag = TagOffset + MinAscii;
    private const int MaxTag = TagOffset + MaxAscii;

    /// <summary>
    /// Encodes printable ASCII runes (32–126) into invisible Unicode Tag characters.
    /// Non-printable or non-ASCII runes are skipped and returned in <paramref name="skipped"/>.
    /// </summary>
    public static string Encode(string text, out IReadOnlyList<Rune> skipped)
    {
        var sb = new StringBuilder();
        var skippedRunes = new List<Rune>();
        Span<char> utf16Buffer = stackalloc char[2];

        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value is >= MinAscii and <= MaxAscii)
            {
                var tagRune = new Rune(TagOffset + rune.Value);
                int written = tagRune.EncodeToUtf16(utf16Buffer);
                sb.Append(utf16Buffer[..written]);
            }
            else
            {
                skippedRunes.Add(rune);
            }
        }

        skipped = skippedRunes;
        return sb.ToString();
    }

    /// <summary>
    /// Decodes Unicode Tag characters (U+E0020–U+E007E) back into printable ASCII text.
    /// Other characters in the input are ignored.
    /// </summary>
    public static string Decode(string invisibleText)
    {
        var sb = new StringBuilder();

        foreach (Rune rune in invisibleText.EnumerateRunes())
        {
            if (rune.Value is >= MinTag and <= MaxTag)
            {
                sb.Append((char)(rune.Value - TagOffset));
            }
        }

        return sb.ToString();
    }
}
