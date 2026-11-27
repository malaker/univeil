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
    private const int ReplacementCharacter = 0xFFFD;

    /// <summary>
    /// Encodes printable ASCII characters (32–126) into invisible Unicode Tag characters.
    /// Other characters are skipped and their code points returned in <paramref name="skipped"/>.
    /// </summary>
    public static string Encode(string text, out IReadOnlyList<int> skipped)
    {
        var sb = new StringBuilder();
        var skippedCodePoints = new List<int>();

        foreach (int codePoint in EnumerateCodePoints(text))
        {
            if (codePoint is >= MinAscii and <= MaxAscii)
            {
                sb.Append(char.ConvertFromUtf32(TagOffset + codePoint));
            }
            else
            {
                skippedCodePoints.Add(codePoint);
            }
        }

        skipped = skippedCodePoints;
        return sb.ToString();
    }

    /// <summary>
    /// Decodes Unicode Tag characters (U+E0020–U+E007E) back into printable ASCII text.
    /// Other characters in the input are ignored.
    /// </summary>
    public static string Decode(string invisibleText)
    {
        var sb = new StringBuilder();

        foreach (int codePoint in EnumerateCodePoints(invisibleText))
        {
            if (codePoint is >= MinTag and <= MaxTag)
            {
                sb.Append((char)(codePoint - TagOffset));
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Yields the Unicode code points of a UTF-16 string. An unpaired surrogate yields U+FFFD.
    /// Written by hand because System.Text.Rune is not available on .NET Framework.
    /// </summary>
    private static IEnumerable<int> EnumerateCodePoints(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!char.IsSurrogate(c))
            {
                yield return c;
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                yield return char.ConvertToUtf32(c, text[i + 1]);
                i++;
            }
            else
            {
                yield return ReplacementCharacter;
            }
        }
    }
}
