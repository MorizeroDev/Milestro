#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using Milestro.Model;

namespace MilestroDocsPreview
{
    internal static class Program
    {
        private static readonly System.Collections.Generic.HashSet<string> ReservedUnityCaptureNames =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "compare-tmp-vs-milestro.png",
                "compare-tmp-vs-milestro-zh.png",
                "preview-unity-game-first-text.png",
                "preview-unity-game-first-text-zh.png",
            };

        private static bool IsReservedUnityCapturePath(string path, out string fileName)
        {
            var normalized = System.IO.Path.GetFullPath(path);
            fileName = System.IO.Path.GetFileName(normalized);
            return ReservedUnityCaptureNames.Contains(fileName);
        }

        private static string? FindRepoRoot(string startDir)
        {
            var cur = new DirectoryInfo(System.IO.Path.GetFullPath(startDir));
            while (cur != null)
            {
                if (Directory.Exists(System.IO.Path.Combine(cur.FullName, "tests", "data", "font")) &&
                    File.Exists(System.IO.Path.Combine(cur.FullName, "ext", "icu-cmake", "common", "icudtl.dat")))
                {
                    return cur.FullName;
                }
                cur = cur.Parent;
            }
            return null;
        }

        private static string? FindNativeLib(string repoRoot)
        {
            var envLib = Environment.GetEnvironmentVariable("MILESTRO_NATIVE_LIB");
            if (!string.IsNullOrWhiteSpace(envLib) && File.Exists(envLib)) return envLib;

            string[] candidates = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new[]
                {
                    System.IO.Path.Combine(repoRoot, "build", "bin", "libMilestro.dll"),
                    System.IO.Path.Combine(repoRoot, "build", "bin", "Release", "libMilestro.dll"),
                    System.IO.Path.Combine(repoRoot, "apps", "unity-plugins", "Milestro", "Plugins", "Win64", "libMilestro.dll"),
                }
                : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                    ? new[]
                    {
                        System.IO.Path.Combine(repoRoot, "build", "lib", "libMilestro.dylib"),
                        System.IO.Path.Combine(repoRoot, "apps", "unity-plugins", "Milestro", "Plugins", "MacOS", "Aarch64", "libMilestro.dylib"),
                    }
                    : new[]
                    {
                        System.IO.Path.Combine(repoRoot, "build", "lib", "libMilestro.so"),
                        System.IO.Path.Combine(repoRoot, "apps", "unity-plugins", "Milestro", "Plugins", "Linux", "x86_64", "libMilestro.so"),
                    };

            foreach (var c in candidates)
                if (File.Exists(c)) return c;
            return null;
        }

        private static void PrintUsage()
        {
            Console.WriteLine(
                "Usage: dotnet run --project apps/docs-preview-csharp -p:ParaPartyUtilDir=<path> -- [options]\n" +
                "  --out <dir>         Output directory (default: build/docs-preview-out)\n" +
                "  --only <target>     all | chat | hero | opentype | ruby | horizontal | vertical | xml (default: all)\n" +
                "  --lib <path>        Path to libMilestro.{so,dylib,dll} (or set MILESTRO_NATIVE_LIB)\n" +
                "  --repo-root <dir>   Repository root (auto-detected by walking up from cwd)\n" +
                "  --fonts <dir>       Override font directory (default: <repo-root>/tests/data/font)\n" +
                "  --icu <path>        Override ICU data file (default: <repo-root>/ext/icu-cmake/common/icudtl.dat)\n" +
                "  --xml <file>        Input XML file when --only xml\n" +
                "  --out-file <png>    Output PNG path when --only xml\n" +
                "  --mode <mode>       horizontal | vertical-rl | vertical-lr (for --only xml)\n" +
                "  --locale <bcp47>    Locale for --only xml (default: en-US)\n" +
                "  --width <px>        Canvas width for --only xml (default: 960; 0 = auto in vertical)\n" +
                "  --height <px>       Canvas height for --only xml (default: 0 = auto in horizontal)\n" +
                "  --font-size <px>    Base font size for --only xml (default: 26)\n" +
                "  --bg <hex>          Background hex color for --only xml (default: #0f172a)\n" +
                "  -h, --help          Show this help");
        }

        public static int Main(string[] args)
        {
            string outDir = System.IO.Path.Combine("build", "docs-preview-out");
            string only = "all";
            string? libPath = null;
            string? repoRoot = null;
            string? fontsDir = null;
            string? icuPath = null;

            string? xmlFile = null;
            string? outFile = null;
            string modeStr = "horizontal";
            string locale = "en-US";
            int width = 960;
            int height = 0;
            float fontSize = 26f;
            string bgHex = "#0f172a";

            for (int i = 0; i < args.Length; i++)
            {
                string Need(string flag)
                {
                    if (i + 1 >= args.Length)
                    {
                        Console.Error.WriteLine($"Missing value for {flag}");
                        Environment.Exit(2);
                    }
                    return args[++i];
                }

                switch (args[i])
                {
                    case "-h":
                    case "--help":
                        PrintUsage();
                        return 0;
                    case "--out": outDir = Need("--out"); break;
                    case "--only": only = Need("--only"); break;
                    case "--lib": libPath = Need("--lib"); break;
                    case "--repo-root": repoRoot = Need("--repo-root"); break;
                    case "--fonts": fontsDir = Need("--fonts"); break;
                    case "--icu": icuPath = Need("--icu"); break;
                    case "--xml": xmlFile = Need("--xml"); break;
                    case "--out-file": outFile = Need("--out-file"); break;
                    case "--mode": modeStr = Need("--mode"); break;
                    case "--locale": locale = Need("--locale"); break;
                    case "--width": width = int.Parse(Need("--width")); break;
                    case "--height": height = int.Parse(Need("--height")); break;
                    case "--font-size": fontSize = float.Parse(Need("--font-size"), System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--bg": bgHex = Need("--bg"); break;
                    default:
                        Console.Error.WriteLine($"Unknown option: {args[i]}");
                        PrintUsage();
                        return 2;
                }
            }

            if (only == "xml")
            {
                if (string.IsNullOrEmpty(xmlFile) || string.IsNullOrEmpty(outFile))
                {
                    Console.Error.WriteLine("--only xml requires both --xml <file> and --out-file <png>.");
                    return 2;
                }
                if (IsReservedUnityCapturePath(outFile, out var reservedName))
                {
                    Console.Error.WriteLine(
                        $"Refusing to overwrite reserved Unity runtime capture '{reservedName}'. " +
                        "See apps/docs-preview-unity/README.md.");
                    return 2;
                }
            }
            else if (only is not ("all" or "chat" or "hero" or "opentype" or "ruby" or "horizontal" or "vertical"))
            {
                Console.Error.WriteLine($"Unknown --only target: {only}");
                PrintUsage();
                return 2;
            }

            repoRoot ??= FindRepoRoot(Directory.GetCurrentDirectory());
            fontsDir ??= repoRoot != null ? System.IO.Path.Combine(repoRoot, "tests", "data", "font") : null;
            icuPath ??= repoRoot != null ? System.IO.Path.Combine(repoRoot, "ext", "icu-cmake", "common", "icudtl.dat") : null;
            libPath ??= repoRoot != null ? FindNativeLib(repoRoot) : Environment.GetEnvironmentVariable("MILESTRO_NATIVE_LIB");

            if (string.IsNullOrEmpty(fontsDir) || string.IsNullOrEmpty(icuPath))
            {
                Console.Error.WriteLine("Could not auto-detect repository root. Pass --repo-root <dir> (or --fonts and --icu).");
                return 1;
            }
            if (string.IsNullOrEmpty(libPath))
            {
                Console.Error.WriteLine("Could not locate native Milestro library. Pass --lib <path-to-libMilestro> or set MILESTRO_NATIVE_LIB.");
                return 1;
            }

            EngineHost.Init(libPath, icuPath, fontsDir);
            Directory.CreateDirectory(outDir);

            if (only == "xml")
            {
                var mode = modeStr switch
                {
                    "vertical-rl" => WritingMode.VerticalRl,
                    "vertical-lr" => WritingMode.VerticalLr,
                    _ => WritingMode.HorizontalTb,
                };
                return ShowcaseRenderer.RenderXmlFile(xmlFile!, outFile!, mode, locale, width, height, fontSize, bgHex, 36);
            }

            bool runAll = only == "all";
            if (runAll || only == "chat") ChatSceneRenderer.Render(outDir);
            if (runAll || only == "hero") HeroRenderer.RenderAll(outDir);
            if (runAll || only == "opentype") ShowcaseRenderer.RenderOpenTypeDiffs(outDir);
            if (runAll || only == "ruby") ShowcaseRenderer.RenderRubyPreviews(outDir);
            if (runAll || only == "horizontal") ShowcaseRenderer.RenderHorizontalPreviews(outDir);
            if (runAll || only == "vertical") ShowcaseRenderer.RenderVerticalPreviews(outDir);
            return 0;
        }
    }
}
