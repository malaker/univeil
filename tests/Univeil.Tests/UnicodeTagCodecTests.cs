using System.Text;

namespace Univeil.Tests;

public class UnicodeTagCodecTests
{
    private static string PrintableAscii()
    {
        var sb = new StringBuilder();
        for (int c = 32; c <= 126; c++)
        {
            sb.Append((char)c);
        }

        return sb.ToString();
    }

    [Fact]
    public void Encode_MapsEachAsciiCharacterToItsTagCodePoint()
    {
        string encoded = UnicodeTagCodec.Encode("A~ ", out var skipped);

        int[] codePoints = encoded.EnumerateRunes().Select(r => r.Value).ToArray();
        Assert.Equal([0xE0041, 0xE007E, 0xE0020], codePoints);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Encode_ProducesOnlyTagCharacters()
    {
        string encoded = UnicodeTagCodec.Encode(PrintableAscii(), out _);

        Assert.All(encoded.EnumerateRunes(), r => Assert.InRange(r.Value, 0xE0020, 0xE007E));
    }

    [Fact]
    public void EncodeThenDecode_RoundTripsAllPrintableAscii()
    {
        string original = PrintableAscii();

        string decoded = UnicodeTagCodec.Decode(UnicodeTagCodec.Encode(original, out var skipped));

        Assert.Equal(original, decoded);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Encode_EmptyInput_ReturnsEmptyStringAndNoSkips()
    {
        string encoded = UnicodeTagCodec.Encode(string.Empty, out var skipped);

        Assert.Equal(string.Empty, encoded);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Encode_SkipsNonAsciiAndReportsThemInOrder()
    {
        string encoded = UnicodeTagCodec.Encode("zażółć", out var skipped);

        Assert.Equal("za", UnicodeTagCodec.Decode(encoded));
        Assert.Equal([0x017C, 0x00F3, 0x0142, 0x0107], skipped);
    }

    [Theory]
    [InlineData(0x09)] // tab
    [InlineData(0x0A)] // line feed
    [InlineData(0x0D)] // carriage return
    [InlineData(0x1F)] // just below the printable range
    [InlineData(0x7F)] // DEL, just above the printable range
    public void Encode_SkipsCharactersOutsidePrintableRange(int codePoint)
    {
        string input = "a" + (char)codePoint + "b";

        string encoded = UnicodeTagCodec.Encode(input, out var skipped);

        Assert.Equal("ab", UnicodeTagCodec.Decode(encoded));
        Assert.Equal([codePoint], skipped);
    }

    [Fact]
    public void Encode_ReportsSupplementaryCharacterAsSingleCodePoint()
    {
        string encoded = UnicodeTagCodec.Encode("a😀b", out var skipped);

        Assert.Equal("ab", UnicodeTagCodec.Decode(encoded));
        Assert.Equal([0x1F600], skipped);
    }

    // The surrogate is passed as a number: a lone surrogate cannot be stored in attribute metadata
    [Theory]
    [InlineData(0xD83D, false)] // lone high surrogate
    [InlineData(0xDE00, false)] // lone low surrogate
    [InlineData(0xD83D, true)] // high surrogate at end of input
    public void Encode_ReportsUnpairedSurrogateAsReplacementCharacter(int surrogate, bool atEnd)
    {
        string input = atEnd ? "ab" + (char)surrogate : "a" + (char)surrogate + "b";

        string encoded = UnicodeTagCodec.Encode(input, out var skipped);

        Assert.Equal("ab", UnicodeTagCodec.Decode(encoded));
        Assert.Equal([0xFFFD], skipped);
    }

    [Fact]
    public void Decode_IgnoresEverythingThatIsNotATagCharacter()
    {
        string hidden = UnicodeTagCodec.Encode("secret", out _);
        string mixed = "visible " + hidden + " text 😀\n";

        Assert.Equal("secret", UnicodeTagCodec.Decode(mixed));
    }

    [Fact]
    public void Decode_PlainTextWithoutTags_ReturnsEmptyString()
    {
        Assert.Equal(string.Empty, UnicodeTagCodec.Decode("nothing hidden here"));
    }

    [Theory]
    [InlineData(0xE0001)] // LANGUAGE TAG
    [InlineData(0xE001F)] // just below the mapped range
    [InlineData(0xE007F)] // CANCEL TAG, just above the mapped range
    public void Decode_IgnoresTagBlockCodePointsOutsideMappedRange(int codePoint)
    {
        string input = new Rune(codePoint).ToString();

        Assert.Equal(string.Empty, UnicodeTagCodec.Decode(input));
    }
}
