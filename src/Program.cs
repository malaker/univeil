using System.CommandLine;
using System.Text;

namespace Univeil;

/// <summary>
/// CLI entry point for encoding and decoding invisible Unicode Tag text.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Configures CLI options, validates arguments, and dispatches execution.
    /// </summary>
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        // Define CLI options and positional text argument
        var decodeOption = new Option<bool>("--decode", "-d")
        {
            Description = "Decode invisible Unicode Tag characters back to ASCII text."
        };

        var encodeOption = new Option<bool>("--encode", "-e")
        {
            Description = "Encode ASCII text into invisible Unicode Tag characters (default)."
        };

        var inputOption = new Option<FileInfo?>("--input", "-i")
        {
            Description = "Read input text from a file."
        };

        var outputOption = new Option<FileInfo?>("--output", "-o")
        {
            Description = "Write output text to a file (UTF-8 without BOM)."
        };

        var quietOption = new Option<bool>("--quiet", "-q")
        {
            Description = "Suppress informational and skipped-character messages on stderr."
        };

        var textArgument = new Argument<string[]>("text")
        {
            Description = "Text to encode or decode (when not reading from --input or stdin).",
            Arity = ArgumentArity.ZeroOrMore
        };

        var rootCommand = new RootCommand("Encode and decode text using invisible Unicode Tag characters.")
        {
            decodeOption,
            encodeOption,
            inputOption,
            outputOption,
            quietOption,
            textArgument
        };

        /*
         * System.CommandLine strips '--' from CommandResult.Tokens and binds any
         * unrecognized '-...' tokens to a ZeroOrMore string[] argument. Capture '--'
         * from raw args so we still reject unknown flags while allowing '-- -text'.
         */
        int doubleDashIndex = Array.IndexOf(args, "--");

        rootCommand.Validators.Add(result =>
        {
            var textTokens = result.GetResult(textArgument)?.Tokens;
            if (textTokens is not null)
            {
                // Everything after '--' is literal text, so only the tokens before it are checked
                int literalCount = doubleDashIndex >= 0 ? args.Length - doubleDashIndex - 1 : 0;
                int checkedCount = Math.Max(0, textTokens.Count - literalCount);
                for (int i = 0; i < checkedCount; i++)
                {
                    string value = textTokens[i].Value;
                    if (value.Length > 0 && value[0] == '-')
                    {
                        result.AddError($"Unrecognized option '{value}'. Use '--' before text starting with '-'.");
                        break;
                    }
                }
            }

            if (result.GetValue(decodeOption) && result.GetValue(encodeOption))
            {
                result.AddError("Cannot specify both --decode (-d) and --encode (-e).");
            }

            if (result.GetValue(inputOption) is not null && result.GetValue(textArgument) is { Length: > 0 })
            {
                result.AddError("Cannot combine --input (-i) with positional text arguments.");
            }
        });

        rootCommand.SetAction(parseResult =>
        {
            bool decodeMode = parseResult.GetValue(decodeOption);
            FileInfo? inputFile = parseResult.GetValue(inputOption);
            FileInfo? outputFile = parseResult.GetValue(outputOption);
            bool quiet = parseResult.GetValue(quietOption);
            string[] textParts = parseResult.GetValue(textArgument) ?? [];

            return Execute(decodeMode, inputFile, outputFile, quiet, textParts);
        });

        // Show opening banner and help when invoked with no arguments and no piped stdin
        if (args.Length == 0 && !Console.IsInputRedirected)
        {
            Banner.Print();
            rootCommand.Parse(["--help"]).Invoke();
            return 1;
        }

        var optionArgs = doubleDashIndex >= 0 ? args.Take(doubleDashIndex).ToArray() : args;
        bool helpRequested = Array.Exists(optionArgs, static a => a is "--help" or "-h" or "-?");
        bool quietRequested = Array.Exists(optionArgs, static a => a is "--quiet" or "-q");
        if (helpRequested && !quietRequested)
        {
            Banner.Print();
        }

        return rootCommand.Parse(args).Invoke();
    }

    /// <summary>
    /// Reads input, runs the encode/decode transform, and writes the result to a file or stdout.
    /// </summary>
    private static int Execute(
        bool decodeMode,
        FileInfo? inputFile,
        FileInfo? outputFile,
        bool quiet,
        string[] textParts)
    {
        if (!TryReadInput(inputFile, textParts, out string inputText, out string? readError))
        {
            Console.Error.WriteLine($"Error: {readError}");
            return 1;
        }

        string result;
        if (decodeMode)
        {
            result = UnicodeTagCodec.Decode(inputText);
        }
        else
        {
            result = UnicodeTagCodec.Encode(inputText, out IReadOnlyList<int> skipped);
            if (!quiet)
            {
                foreach (int codePoint in skipped)
                {
                    // Never echo control characters raw: they break the message and can carry terminal escapes
                    bool isControl = codePoint <= char.MaxValue && char.IsControl((char)codePoint);
                    string shown = isControl ? "control character" : $"Character '{char.ConvertFromUtf32(codePoint)}'";
                    Console.Error.WriteLine($"[Skipped] {shown} (U+{codePoint:X4}) is outside printable ASCII.");
                }
            }
        }

        if (outputFile is not null)
        {
            try
            {
                // Write clean UTF-8 without a BOM header
                File.WriteAllText(outputFile.FullName, result, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                if (!quiet)
                {
                    Console.Error.WriteLine($"Success: Output saved to '{outputFile.FullName}'.");
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error writing output file: {ex.Message}");
                return 1;
            }
        }
        else
        {
            Console.Write(result);
        }

        return 0;
    }

    /// <summary>
    /// Resolves input text in priority order: --input file, positional CLI arguments, then redirected stdin.
    /// </summary>
    private static bool TryReadInput(
        FileInfo? inputFile,
        string[] textParts,
        out string inputText,
        out string? error)
    {
        if (inputFile is not null)
        {
            try
            {
                inputText = File.ReadAllText(inputFile.FullName, Encoding.UTF8);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                inputText = string.Empty;
                error = $"Cannot read input file: {ex.Message}";
                return false;
            }
        }

        if (textParts.Length > 0)
        {
            inputText = string.Join(" ", textParts);
            error = null;
            return true;
        }

        if (Console.IsInputRedirected)
        {
            inputText = Console.In.ReadToEnd();

            // Drop the single trailing newline that shells append to piped text (e.g. 'echo hi | univeil')
            if (inputText.EndsWith("\n", StringComparison.Ordinal))
            {
                inputText = inputText.Substring(0, inputText.Length - 1);
                if (inputText.EndsWith("\r", StringComparison.Ordinal))
                {
                    inputText = inputText.Substring(0, inputText.Length - 1);
                }
            }

            error = null;
            return true;
        }

        inputText = string.Empty;
        error = "No input text, --input file, or piped stdin provided.";
        return false;
    }
}
