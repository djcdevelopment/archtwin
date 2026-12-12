using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ArchTwin.Vision.Oracle;

public sealed record VisionOracleResult(
    [property: JsonPropertyName("passed")] bool Passed,
    [property: JsonPropertyName("schema_valid")] bool SchemaValid,
    [property: JsonPropertyName("exit_code")] int ExitCode,
    [property: JsonPropertyName("oracle_score")] double OracleScore,
    [property: JsonPropertyName("baseline_score")] double BaselineScore,
    [property: JsonPropertyName("holdout_seeds")] int HoldoutSeeds,
    [property: JsonPropertyName("diagnostics")] string Diagnostics,
    [property: JsonPropertyName("suite")] string Suite,
    [property: JsonPropertyName("elapsed_ms")] long ElapsedMs,
    [property: JsonPropertyName("seed_scores")] Dictionary<string, double> SeedScores);

public static class Program
{
    private const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Globalization;
        global using System.IO;
        global using System.Linq;
        global using System.Text;
        global using System.Text.Json;
        global using System.Text.Json.Serialization;
        global using System.Text.RegularExpressions;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly Regex ForbiddenDeps = new(@"\b(Newtonsoft|Valheim|UnityEngine|SkiaSharp|ImageSharp)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static int Main(string[] args)
    {
        var sw = Stopwatch.StartNew();
        string suite = "";
        string candidate = "";
        string repoRoot = "/home/derek/work/archtwin-vision";

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--suite" && i + 1 < args.Length) suite = args[++i].Trim().ToLowerInvariant();
            else if (args[i] == "--candidate" && i + 1 < args.Length) candidate = args[++i];
            else if (args[i] == "--repo" && i + 1 < args.Length) repoRoot = args[++i];
        }

        if (string.IsNullOrWhiteSpace(suite) || string.IsNullOrWhiteSpace(candidate))
            return Emit(suite, false, 0.0, 0, "usage: ArchTwin.Vision.Oracle --suite <viewpoint-alignment|critic-patcher|drift-ranker> --candidate <file.cs>", sw.ElapsedMilliseconds, new());

        if (!File.Exists(candidate))
            return Emit(suite, false, 0.0, 0, $"missing candidate file: {candidate}", sw.ElapsedMilliseconds, new());

        string src = File.ReadAllText(candidate);
        int loc = src.Split('\n').Count(l => !string.IsNullOrWhiteSpace(l));
        int maxLoc = suite switch
        {
            "viewpoint-alignment" => 190,
            "critic-patcher" => 220,
            "drift-ranker" => 185,
            _ => 200,
        };

        if (loc > maxLoc)
            return Emit(suite, false, 0.05, 0, $"policy_error: non-blank LoC {loc} > {maxLoc}", sw.ElapsedMilliseconds, new());
        if (!Regex.IsMatch(src, @"\bnamespace\s+ArchTwin\.Vision\b"))
            return Emit(suite, false, 0.05, 0, "policy_error: missing required 'namespace ArchTwin.Vision'", sw.ElapsedMilliseconds, new());
        var badDep = ForbiddenDeps.Match(src);
        if (badDep.Success)
            return Emit(suite, false, 0.05, 0, $"policy_error: forbidden dependency/token '{badDep.Value}'", sw.ElapsedMilliseconds, new());

        string harnessCode = suite switch
        {
            "viewpoint-alignment" => VisionOracleSuites.ViewpointAlignmentHarness,
            "critic-patcher" => VisionOracleSuites.CriticPatcherHarness,
            "drift-ranker" => VisionOracleSuites.DriftRankerHarness,
            _ => "",
        };
        if (string.IsNullOrEmpty(harnessCode))
            return Emit(suite, false, 0.0, 0, $"unknown suite '{suite}'", sw.ElapsedMilliseconds, new());

        var (asm, compileErr) = CompileCandidate(src, harnessCode, repoRoot);
        if (asm is null)
            return Emit(suite, false, 0.08, 0, $"compile_error: {compileErr}", sw.ElapsedMilliseconds, new());

        try
        {
            var runnerType = asm.GetType("ArchTwin.Vision.OracleHarness.Runner")
                ?? throw new InvalidOperationException("Harness Runner type missing");
            var runMethod = runnerType.GetMethod("RunAll", BindingFlags.Public | BindingFlags.Static)
                ?? throw new InvalidOperationException("Harness RunAll method missing");
            var tuple = ((double Score, bool Passed, int Seeds, Dictionary<string, double> SeedScores, string Details))runMethod.Invoke(null, null)!;
            double bonus = tuple.Passed ? Math.Round(Math.Max(0.0, (maxLoc - loc) / (double)maxLoc) * 0.04, 4) : 0.0;
            double finalScore = Math.Round(tuple.Score + bonus, 4);
            string diag = $"{(tuple.Passed ? "PASS" : "FAIL")}({tuple.SeedScores.Count(kv => kv.Value >= 0.99)}/{tuple.Seeds} loc={loc}): {tuple.Details}";
            return Emit(suite, tuple.Passed, finalScore, tuple.Seeds, diag, sw.ElapsedMilliseconds, tuple.SeedScores);
        }
        catch (TargetInvocationException tie)
        {
            var inner = tie.InnerException ?? tie;
            return Emit(suite, false, 0.12, 0, $"runtime_error: {inner.GetType().Name}: {inner.Message}", sw.ElapsedMilliseconds, new());
        }
        catch (Exception ex)
        {
            return Emit(suite, false, 0.12, 0, $"runtime_error: {ex.GetType().Name}: {ex.Message}", sw.ElapsedMilliseconds, new());
        }
    }

    private static (Assembly? Assembly, string Error) CompileCandidate(string candidateSrc, string harnessSrc, string repoRoot)
    {
        var parseOpts = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        string coreIrPath = Path.Combine(repoRoot, "src", "ArchTwin.Core", "ArchitecturalMassingIR.cs");

        var trees = new List<SyntaxTree>
        {
            CSharpSyntaxTree.ParseText(GlobalUsings, parseOpts, path: "_GlobalUsings.g.cs"),
            CSharpSyntaxTree.ParseText(File.ReadAllText(coreIrPath), parseOpts, path: coreIrPath),
            CSharpSyntaxTree.ParseText(candidateSrc, parseOpts, path: "Candidate.cs"),
            CSharpSyntaxTree.ParseText(harnessSrc, parseOpts, path: "Harness.cs"),
        };

        string tpa = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "";
        var refs = tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => File.Exists(p)
                && !Path.GetFileName(p).StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase)
                && !Path.GetFileName(p).StartsWith("ArchTwin.", StringComparison.OrdinalIgnoreCase))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToList();

        var comp = CSharpCompilation.Create(
            $"VisionCandidate_{Guid.NewGuid():N}",
            trees,
            refs,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                generalDiagnosticOption: ReportDiagnostic.Warn));

        using var ms = new MemoryStream();
        var emit = comp.Emit(ms);
        var errors = emit.Diagnostics
            .Where(d => d.Severity == DiagnosticSeverity.Error
                || (d.Severity == DiagnosticSeverity.Warning && d.Location.SourceTree?.FilePath == "Candidate.cs"))
            .Take(8)
            .Select(d => $"{d.Id}({d.Location.GetLineSpan().StartLinePosition.Line + 1}): {d.GetMessage()}")
            .ToList();

        if (!emit.Success || errors.Count > 0)
            return (null, string.Join(" | ", errors));

        ms.Position = 0;
        var alc = new AssemblyLoadContext($"vl-{Guid.NewGuid():N}", isCollectible: true);
        return (alc.LoadFromStream(ms), "");
    }

    private static int Emit(
        string suite,
        bool passed,
        double score,
        int seeds,
        string diagnostics,
        long elapsedMs,
        Dictionary<string, double> seedScores)
    {
        if (diagnostics.Length > 1400) diagnostics = diagnostics[..1397] + "...";
        var res = new VisionOracleResult(
            Passed: passed,
            SchemaValid: passed,
            ExitCode: passed ? 0 : 1,
            OracleScore: Math.Round(score, 4),
            BaselineScore: 0.0,
            HoldoutSeeds: seeds,
            Diagnostics: diagnostics,
            Suite: suite,
            ElapsedMs: elapsedMs,
            SeedScores: seedScores);
        Console.WriteLine(JsonSerializer.Serialize(res, JsonOpts));
        return passed ? 0 : 1;
    }
}
