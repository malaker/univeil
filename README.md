# univeil

A small command-line tool that encodes ASCII text into invisible Unicode Tag characters and decodes it back.

Each printable ASCII character (U+0020–U+007E) maps to the Tag character at the same offset in Unicode Plane 14 (U+E0020–U+E007E). Most terminals, editors and web pages render these characters as nothing at all, so the encoded text is present in the data but not visible.

Typical uses are testing how applications, filters and LLM pipelines handle hidden Unicode content, and revealing hidden text in something you were sent.

## Build

Requires the [.NET 10 or .NET 11 SDK](https://dotnet.microsoft.com/download). The .NET 11 SDK builds for .NET 11, .NET 10 and .NET Framework 4.8; the .NET 10 SDK builds for .NET 10 and .NET Framework 4.8.

The .NET Framework build (`bin/Release/net48/univeil.exe`) runs on Windows without installing a .NET runtime, since .NET Framework 4.8 ships with Windows 10 and 11.

```sh
git clone https://github.com/malaker/univeil.git
cd univeil
dotnet build -c Release
```

The executable is written to `bin/Release/<framework>/`, for example `bin/Release/net10.0/`. You can also run it without a separate build step:

```sh
dotnet run -f net10.0 -- "Hello world"
```

## Tests

```sh
dotnet test tests/Univeil.Tests
```

The suite covers the codec directly and runs the built CLI end to end. The test project targets modern .NET only; to run the CLI tests against the .NET Framework executable, set `UNIVEIL_TEST_EXE` to its absolute path (PowerShell):

```powershell
dotnet build
$env:UNIVEIL_TEST_EXE = "$PWD\bin\Debug\net48\univeil.exe"
dotnet test tests/Univeil.Tests -f net10.0
```

## Usage

```
univeil [<text>...] [options]

Options:
  -d, --decode           Decode invisible Unicode Tag characters back to ASCII text.
  -e, --encode           Encode ASCII text into invisible Unicode Tag characters (default).
  -i, --input <input>    Read input text from a file.
  -o, --output <output>  Write output text to a file (UTF-8 without BOM).
  -q, --quiet            Suppress informational and skipped-character messages on stderr.
  -?, -h, --help         Show help and usage information
  --version              Show version information
```

Input is taken from the first of these that is present: `--input` file, positional text, piped stdin.

## Examples

Encode text (the output looks empty, but it is not):

```sh
univeil "Hello world"
```

Round trip through a pipe:

```sh
univeil "Hello world" | univeil -d
# Hello world
```

Encode from stdin:

```sh
echo "secret note" | univeil > hidden.txt
```

Encode to a file and decode from it:

```sh
univeil -o hidden.txt "File test"
univeil -d -i hidden.txt
# File test
```

Reveal hidden text in a file that mixes visible and invisible characters (everything that is not a Tag character is ignored when decoding):

```sh
univeil -d -i suspicious.txt
```

Text that starts with a dash must come after `--`:

```sh
univeil -- -hello | univeil -d
# -hello
```

Several positional arguments are joined with single spaces:

```sh
univeil Hello world | univeil -d
# Hello world
```

## Limitations

- Only printable ASCII (32–126) can be encoded. Other characters, including newlines, tabs and non-ASCII letters, are skipped, and each one is reported on stderr unless `--quiet` is set. Multi-line input therefore decodes to a single line.
- One trailing newline is removed from piped stdin, so `echo text | univeil` encodes just `text`.
- `--output` overwrites an existing file without asking.

## Responsible use

Invisible text can be used to hide instructions or data from a human reader. Use this tool on systems and content you own or are authorized to test.

## License

[MIT](LICENSE)
