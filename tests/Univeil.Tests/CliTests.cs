using System.Diagnostics;
using System.Text;

namespace Univeil.Tests;

/// <summary>
/// End-to-end tests that run the built CLI as a child process.
/// </summary>
public class CliTests
{
    private sealed record CliResult(int ExitCode, string StdOut, string StdErr);

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Runs univeil with the given arguments. Stdin is always redirected; pass text to pipe it in.
    /// </summary>
    private static CliResult Run(string[] args, string? stdin = null)
    {
        // UNIVEIL_TEST_EXE points the suite at another build, e.g. the .NET Framework univeil.exe
        string? externalExe = Environment.GetEnvironmentVariable("UNIVEIL_TEST_EXE");
        bool useExternalExe = !string.IsNullOrEmpty(externalExe);
        string cliPath = useExternalExe
            ? Path.GetFullPath(externalExe!)
            : Path.Combine(AppContext.BaseDirectory, "univeil.dll");
        Assert.True(File.Exists(cliPath), $"CLI not found at '{cliPath}'.");

        var startInfo = new ProcessStartInfo(useExternalExe ? cliPath : "dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8NoBom,
            StandardOutputEncoding = Utf8NoBom,
            StandardErrorEncoding = Utf8NoBom,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (!useExternalExe)
        {
            startInfo.ArgumentList.Add(cliPath);
        }

        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();

        if (stdin is not null)
        {
            process.StandardInput.Write(stdin);
        }

        process.StandardInput.Close();

        Assert.True(process.WaitForExit(30_000), "univeil did not exit within 30 seconds.");
        return new CliResult(process.ExitCode, stdout.Result, stderr.Result);
    }

    private static string Hidden(string text) => UnicodeTagCodec.Encode(text, out _);

    [Fact]
    public void Encode_PositionalText_WritesTagCharactersToStdout()
    {
        CliResult result = Run(["Hello"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Hidden("Hello"), result.StdOut);
        Assert.Equal(string.Empty, result.StdErr);
    }

    [Fact]
    public void Encode_MultiplePositionalArguments_AreJoinedWithSpaces()
    {
        CliResult result = Run(["Hello", "world"]);

        Assert.Equal(Hidden("Hello world"), result.StdOut);
    }

    [Fact]
    public void Decode_PositionalText_WritesAsciiToStdout()
    {
        CliResult result = Run(["-d", Hidden("Hi there~")]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Hi there~", result.StdOut);
    }

    [Theory]
    [InlineData("hello\n")]
    [InlineData("hello\r\n")]
    [InlineData("hello")]
    public void Encode_PipedStdin_DropsOneTrailingNewlineSilently(string stdin)
    {
        CliResult result = Run([], stdin);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Hidden("hello"), result.StdOut);
        Assert.Equal(string.Empty, result.StdErr);
    }

    [Fact]
    public void Decode_PipedStdin_Works()
    {
        CliResult result = Run(["--decode"], "see " + Hidden("secret") + " here\n");

        Assert.Equal("secret", result.StdOut);
    }

    [Fact]
    public void Encode_SkippedCharacters_AreReportedOnStderr()
    {
        CliResult result = Run(["aób"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Hidden("ab"), result.StdOut);
        Assert.Contains("[Skipped] Character 'ó' (U+00F3)", result.StdErr);
    }

    [Fact]
    public void Encode_SkippedControlCharacters_AreNotEchoedRaw()
    {
        CliResult result = Run([], "a\u001b[31mb\n");

        Assert.Contains("[Skipped] control character (U+001B)", result.StdErr);
        Assert.DoesNotContain('\u001b', result.StdErr);
    }

    [Fact]
    public void Quiet_SuppressesSkippedMessages()
    {
        CliResult result = Run(["-q", "aób"]);

        Assert.Equal(Hidden("ab"), result.StdOut);
        Assert.Equal(string.Empty, result.StdErr);
    }

    [Theory]
    [InlineData("-hello")]
    [InlineData("--bogus")]
    public void DoubleDash_AllowsTextStartingWithDash(string text)
    {
        CliResult result = Run(["--", text]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Hidden(text), result.StdOut);
    }

    [Fact]
    public void DoubleDash_TextEqualToFlagUsedEarlier_IsTreatedAsText()
    {
        // Regression: '-q -- -q' used to be rejected as an unrecognized option
        CliResult result = Run(["-q", "--", "-q"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Hidden("-q"), result.StdOut);
    }

    [Theory]
    [InlineData("--bogus", "x")]
    [InlineData("x", "-y")]
    [InlineData("-x", "--", "-x")]
    public void UnknownOptionBeforeDoubleDash_IsRejected(params string[] args)
    {
        CliResult result = Run(args);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Unrecognized option", result.StdErr);

        // Help text is printed to stdout on a parse error, but nothing may be encoded
        Assert.Equal(string.Empty, UnicodeTagCodec.Decode(result.StdOut));
    }

    [Fact]
    public void DecodeAndEncodeTogether_IsRejected()
    {
        CliResult result = Run(["-d", "-e", "x"]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Cannot specify both", result.StdErr);
    }

    [Fact]
    public void InputFileWithPositionalText_IsRejected()
    {
        CliResult result = Run(["-i", "some.txt", "x"]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Cannot combine --input", result.StdErr);
    }

    [Fact]
    public void MissingInputFile_ReturnsErrorExitCode()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"univeil-missing-{Guid.NewGuid():N}.txt");

        CliResult result = Run(["-i", missing]);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("Error: Cannot read input file:", result.StdErr);
        Assert.Equal(string.Empty, result.StdOut);
    }

    [Fact]
    public void OutputAndInputFiles_RoundTripWithoutBom()
    {
        string path = Path.Combine(Path.GetTempPath(), $"univeil-test-{Guid.NewGuid():N}.txt");
        try
        {
            CliResult encode = Run(["-o", path, "File test"]);

            Assert.Equal(0, encode.ExitCode);
            Assert.Equal(string.Empty, encode.StdOut);
            Assert.Contains("Success: Output saved to", encode.StdErr);
            Assert.Equal(Utf8NoBom.GetBytes(Hidden("File test")), File.ReadAllBytes(path));

            CliResult decode = Run(["-d", "-i", path]);

            Assert.Equal(0, decode.ExitCode);
            Assert.Equal("File test", decode.StdOut);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Help_PrintsUsageAndSucceeds()
    {
        CliResult result = Run(["--help"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("--decode", result.StdOut);
        Assert.Contains("Usage:", result.StdOut);
    }
}
