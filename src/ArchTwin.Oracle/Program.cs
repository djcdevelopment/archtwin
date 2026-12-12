using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArchTwin.Oracle;

public sealed record OracleOutput(
    [property: JsonPropertyName("passed")] bool Passed,
    [property: JsonPropertyName("schema_valid")] bool SchemaValid,
    [property: JsonPropertyName("exit_code")] int ExitCode,
    [property: JsonPropertyName("oracle_score")] double OracleScore,
    [property: JsonPropertyName("baseline_score")] double BaselineScore,
    [property: JsonPropertyName("holdout_seeds")] int HoldoutSeeds,
    [property: JsonPropertyName("diagnostics")] string Diagnostics,
    [property: JsonPropertyName("suite")] string Suite,
    [property: JsonPropertyName("candidate_mode")] string CandidateMode,
    [property: JsonPropertyName("elapsed_ms")] long ElapsedMs,
    [property: JsonPropertyName("seed_scores")] Dictionary<string, double> SeedScores);

public static class Program
{
    private const int MaxDiagnosticsLen = 1400;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int Main(string[] args)
    {
        var sw = Stopwatch.StartNew();
        string suiteArg = "all";
        string? candidatePath = null;
        string? repoArg = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--suite" when i + 1 < args.Length:
                    suiteArg = args[++i];
                    break;
                case "--candidate" when i + 1 < args.Length:
                    candidatePath = args[++i];
                    break;
                case "--repo" when i + 1 < args.Length:
                    repoArg = args[++i];
                    break;
            }
        }

        string repoRoot = DetectRepoRoot(repoArg);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["repo_root"] = repoRoot,
        };
        string mode = candidatePath is not null ? "in-process-roslyn" : "in-process-direct";

        try
        {
            if (candidatePath is not null)
            {
                SuiteDescriptor? suite = string.Equals(suiteArg, "all", StringComparison.OrdinalIgnoreCase)
                    ? (File.Exists(candidatePath) ? OracleRegistry.InferSuiteForCandidate(candidatePath, File.ReadAllText(candidatePath)) : null)
                    : OracleRegistry.FindByName(suiteArg);

                if (suite is null)
                {
                    return Emit(0.0, false, suiteArg, mode, sw.ElapsedMilliseconds, new(),
                        $"unknown suite '{suiteArg}' or could not infer suite for candidate '{candidatePath}'");
                }

                var (score, passed, seedScores, details) = RoslynCandidateRunner.EvaluateCandidate(suite, candidatePath, repoRoot, paths);
                return Emit(score, passed, suite.Name, mode, sw.ElapsedMilliseconds, seedScores, details);
            }

            if (string.Equals(suiteArg, "all", StringComparison.OrdinalIgnoreCase))
            {
                var suiteScores = new Dictionary<string, double>(StringComparer.Ordinal);
                var summaryParts = new List<string>(OracleRegistry.AllSuites.Count);
                bool allPassed = true;
                int passCount = 0;
                double sumScore = 0.0;

                foreach (var suite in OracleRegistry.AllSuites)
                {
                    var sSw = Stopwatch.StartNew();
                    var (score, passed, _, details) = RunDirectSuite(suite, repoRoot, paths);
                    sSw.Stop();

                    double rounded = Math.Round(score, 4);
                    suiteScores[suite.Name] = rounded;
                    sumScore += rounded;
                    if (passed) passCount++;
                    else allPassed = false;

                    string status = passed ? "PASS" : "FAIL";
                    string brief = details.Length > 180 ? details[..177] + "..." : details;
                    Console.WriteLine($"  {suite.Name,-18} {status,-4} score={rounded:F4} ({sSw.ElapsedMilliseconds,3}ms) {brief}");
                    summaryParts.Add($"{suite.Name}={status}({rounded:F4})");
                }

                double aggScore = Math.Round(sumScore / OracleRegistry.AllSuites.Count, 4);
                string aggDiag = $"{(allPassed ? "PASS" : "FAIL")}({passCount}/{OracleRegistry.AllSuites.Count}): {string.Join(" | ", summaryParts)}";
                return Emit(aggScore, allPassed, "all", mode, sw.ElapsedMilliseconds, suiteScores, aggDiag);
            }

            var targetSuite = OracleRegistry.FindByName(suiteArg);
            if (targetSuite is null)
            {
                return Emit(0.0, false, suiteArg, mode, sw.ElapsedMilliseconds, new(),
                    $"unknown suite '{suiteArg}'. Valid: {string.Join("|", OracleRegistry.AllSuites.Select(s => s.Name))}|all");
            }

            var (singleScore, singlePassed, singleSeeds, singleDetails) = RunDirectSuite(targetSuite, repoRoot, paths);
            return Emit(singleScore, singlePassed, targetSuite.Name, mode, sw.ElapsedMilliseconds, singleSeeds, singleDetails);
        }
        catch (Exception ex)
        {
            return Emit(0.0, false, suiteArg, mode, sw.ElapsedMilliseconds, new(),
                $"oracle_error: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) RunDirectSuite(
        SuiteDescriptor suite,
        string repoRoot,
        Dictionary<string, string> basePaths)
    {
        string targetPath = Path.Combine(repoRoot, "src", suite.TargetProjectDir, suite.DefaultTargetFile);
        int loc = 0;
        if (File.Exists(targetPath))
        {
            string src = File.ReadAllText(targetPath);
            loc = OracleRegistry.CountLines(src);
            string? policyErr = RoslynCandidateRunner.CheckStaticPolicy(suite, src, loc);
            if (policyErr is not null)
                return (0.05, false, new(StringComparer.Ordinal), policyErr);
        }

        var suitePaths = new Dictionary<string, string>(basePaths, StringComparer.Ordinal)
        {
            ["candidate_path"] = targetPath,
        };
        return suite.DirectRunner(suitePaths, suite.DefaultTargetFile, loc);
    }

    private static int Emit(
        double score,
        bool passed,
        string suite,
        string mode,
        long elapsedMs,
        Dictionary<string, double> seedScores,
        string diagnostics)
    {
        if (diagnostics.Length > MaxDiagnosticsLen)
            diagnostics = diagnostics[..(MaxDiagnosticsLen - 3)] + "...";

        int exitCode = passed ? 0 : 1;
        var payload = new OracleOutput(
            Passed: passed,
            SchemaValid: passed,
            ExitCode: exitCode,
            OracleScore: Math.Round(score, 4),
            BaselineScore: 0.0,
            HoldoutSeeds: seedScores.Count,
            Diagnostics: diagnostics,
            Suite: suite,
            CandidateMode: mode,
            ElapsedMs: elapsedMs,
            SeedScores: seedScores);

        Console.WriteLine(JsonSerializer.Serialize(payload, JsonOpts));
        return exitCode;
    }

    private static string DetectRepoRoot(string? explicitRepo)
    {
        if (!string.IsNullOrWhiteSpace(explicitRepo))
            return Path.GetFullPath(explicitRepo);

        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "src", "ArchTwin.Core", "ArchTwin.Core.csproj")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        return Directory.GetCurrentDirectory();
    }
}
