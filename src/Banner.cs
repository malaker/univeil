using System.Reflection;

namespace Univeil;

/// <summary>
/// Renders the CLI opening ASCII art banner and tagline.
/// </summary>
internal static class Banner
{
    private static readonly string[] ArtLines =
    [
        "  ██╗   ██╗███╗   ██╗██╗██╗   ██╗███████╗██╗██╗     ",
        "  ██║   ██║████╗  ██║██║██║   ██║██╔════╝██║██║     ",
        "  ██║   ██║██╔██╗ ██║██║██║   ██║█████╗  ██║██║     ",
        "  ██║   ██║██║╚██╗██║██║╚██╗ ██╔╝██╔══╝  ██║██║     ",
        "  ╚██████╔╝██║ ╚████║██║ ╚████╔╝ ███████╗██║███████╗",
        "   ╚═════╝ ╚═╝  ╚═══╝╚═╝  ╚═══╝  ╚══════╝╚═╝╚══════╝"
    ];

    // Cyan-to-violet 256-color gradient across the 6 banner rows
    private static readonly int[] GradientColors = [51, 45, 39, 75, 111, 141];

    /// <summary>
    /// Writes the opening banner to stdout, using ANSI colors when supported.
    /// </summary>
    public static void Print()
    {
        bool useColor = !Console.IsOutputRedirected
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));

        string version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion?.Split('+')[0]
            ?? "1.0.0";

        Console.WriteLine();
        for (int i = 0; i < ArtLines.Length; i++)
        {
            if (useColor)
            {
                Console.WriteLine($"\x1b[38;5;{GradientColors[i]}m{ArtLines[i]}\x1b[0m");
            }
            else
            {
                Console.WriteLine(ArtLines[i]);
            }
        }

        string divider = "  ──────────────────────────────────────────────────";
        string tagline = $"  Invisible Unicode Tag Steganography  •  v{version}";

        if (useColor)
        {
            Console.WriteLine($"\x1b[90m{divider}\x1b[0m");
            Console.WriteLine($"\x1b[37m{tagline}\x1b[0m");
        }
        else
        {
            Console.WriteLine(divider);
            Console.WriteLine(tagline);
        }

        Console.WriteLine();
    }
}
