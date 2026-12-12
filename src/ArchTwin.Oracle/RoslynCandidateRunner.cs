using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ArchTwin.Oracle;

public static class RoslynCandidateRunner
{
    private const string GlobalUsingsSource = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    private static readonly Lazy<List<MetadataReference>> BclReferences = new(LoadBclReferences);

    private static List<MetadataReference> LoadBclReferences()
    {
        string tpa = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty;
        return tpa
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => File.Exists(p)
                && !Path.GetFileName(p).StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase)
                && !Path.GetFileName(p).StartsWith("ArchTwin.", StringComparison.OrdinalIgnoreCase))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToList();
    }

    private static string LoadEmbeddedSuiteSource(string suiteFileName)
    {
        var asm = typeof(RoslynCandidateRunner).Assembly;
        string? resName = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("." + suiteFileName, StringComparison.OrdinalIgnoreCase));
        if (resName is null)
            throw new InvalidOperationException($"Embedded suite resource not found: {suiteFileName}");
        using var stream = asm.GetManifestResourceStream(resName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string? CheckStaticPolicy(SuiteDescriptor suite, string candidateSrc, int loc)
    {
        if (loc > suite.MaxLoc)
            return $"policy_error: LoC limit exceeded: {loc} > {suite.MaxLoc} ({suite.DefaultTargetFile})";

        string nsPattern = $@"\bnamespace\s+{Regex.Escape(suite.RequiredNamespace)}\b";
        if (!Regex.IsMatch(candidateSrc, nsPattern))
            return $"policy_error: missing required namespace '{suite.RequiredNamespace}'";

        var thirdParty = OracleRegistry.ForbiddenThirdPartyRegex.Match(candidateSrc);
        if (thirdParty.Success)
            return $"policy_error: pure .NET 10 BCL only (forbidden '{thirdParty.Value}')";

        var hardcodedId = OracleRegistry.ForbiddenBuildingIdsRegex.Match(candidateSrc);
        if (hardcodedId.Success)
            return $"policy_error: hardcoded building ID '{hardcodedId.Value}' detected — must generalize cleanly";

        if (suite.ForbidValheimTokens)
        {
            var valheim = OracleRegistry.ForbiddenValheimRegex.Match(candidateSrc);
            if (valheim.Success)
                return $"policy_error: I1 violation in ArchTwin.Core — forbidden game-specific token '{valheim.Value}'";
        }

        return null;
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) EvaluateCandidate(
        SuiteDescriptor suite,
        string candidatePath,
        string repoRoot,
        Dictionary<string, string> paths)
    {
        var emptySeeds = new Dictionary<string, double>(StringComparer.Ordinal);
        if (!File.Exists(candidatePath))
            return (0.0, false, emptySeeds, $"missing candidate {candidatePath}");

        string candidateSrc = File.ReadAllText(candidatePath);
        int loc = OracleRegistry.CountLines(candidateSrc);

        string? policyErr = CheckStaticPolicy(suite, candidateSrc, loc);
        if (policyErr is not null)
            return (0.05, false, emptySeeds, policyErr);

        string repoCoreDir = Path.Combine(repoRoot, "src", "ArchTwin.Core");
        string repoAdapterDir = Path.Combine(repoRoot, "src", "ArchTwin.Adapters.Valheim");

        var parseOpts = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var trees = new List<SyntaxTree>(suite.CoreFiles.Length + suite.AdapterFiles.Length + 2)
        {
            CSharpSyntaxTree.ParseText(GlobalUsingsSource, parseOpts, path: "_GlobalUsings.g.cs"),
        };

        string? candDir = Path.GetDirectoryName(Path.GetFullPath(candidatePath));
        bool useCandCoreSiblings = candDir is not null && File.Exists(Path.Combine(candDir, "ArchitecturalMassingIR.cs"));
        bool targetIsCore = string.Equals(suite.TargetProjectDir, "ArchTwin.Core", StringComparison.OrdinalIgnoreCase);

        foreach (string coreFile in suite.CoreFiles)
        {
            if (targetIsCore && string.Equals(coreFile, suite.DefaultTargetFile, StringComparison.OrdinalIgnoreCase))
            {
                trees.Add(CSharpSyntaxTree.ParseText(candidateSrc, parseOpts, path: candidatePath));
                continue;
            }

            string? siblingPath = useCandCoreSiblings && candDir is not null ? Path.Combine(candDir, coreFile) : null;
            string srcPath = (siblingPath is not null && File.Exists(siblingPath))
                ? siblingPath
                : Path.Combine(repoCoreDir, coreFile);
            if (!File.Exists(srcPath))
                return (0.0, false, emptySeeds, $"compile_error: missing required Core dependency {srcPath}");
            trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(srcPath), parseOpts, path: srcPath));
        }

        foreach (string adapterFile in suite.AdapterFiles)
        {
            if (!targetIsCore && string.Equals(adapterFile, suite.DefaultTargetFile, StringComparison.OrdinalIgnoreCase))
            {
                trees.Add(CSharpSyntaxTree.ParseText(candidateSrc, parseOpts, path: candidatePath));
                continue;
            }

            string srcPath = Path.Combine(repoAdapterDir, adapterFile);
            if (!File.Exists(srcPath))
                return (0.0, false, emptySeeds, $"compile_error: missing required Adapter dependency {srcPath}");
            trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(srcPath), parseOpts, path: srcPath));
        }

        string suiteSrc = LoadEmbeddedSuiteSource(suite.SuiteFileName);
        trees.Add(CSharpSyntaxTree.ParseText(suiteSrc, parseOpts, path: suite.SuiteFileName));

        var comp = CSharpCompilation.Create(
            "ArchTwin.Oracle.Eval_" + Guid.NewGuid().ToString("N")[..8],
            trees,
            BclReferences.Value,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                nullableContextOptions: NullableContextOptions.Enable,
                generalDiagnosticOption: ReportDiagnostic.Error));

        using var peStream = new MemoryStream();
        var emit = comp.Emit(peStream);
        if (!emit.Success)
        {
            var errDiags = emit.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error || d.IsWarningAsError)
                .Take(8)
                .Select(d =>
                {
                    var span = d.Location.GetLineSpan();
                    string f = Path.GetFileName(span.Path);
                    int line = span.StartLinePosition.Line + 1;
                    return $"{f}({line}): {d.Id}: {d.GetMessage()}";
                });
            return (0.0, false, emptySeeds, "compile_error: " + string.Join(" | ", errDiags));
        }

        var evalPaths = new Dictionary<string, string>(paths, StringComparer.Ordinal)
        {
            ["candidate_path"] = Path.GetFullPath(candidatePath),
        };

        peStream.Position = 0;
        var alc = new AssemblyLoadContext("archtwin-oracle-" + Guid.NewGuid().ToString("N")[..8], isCollectible: true);
        try
        {
            var asm = alc.LoadFromStream(peStream);
            var suiteType = asm.GetType(suite.SuiteTypeFullName, throwOnError: true)!;
            var runMethod = suiteType.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;
            object raw = runMethod.Invoke(null, [evalPaths, suite.DefaultTargetFile, loc])!;
            return ((double, bool, Dictionary<string, double>, string))raw;
        }
        catch (TargetInvocationException tie)
        {
            var inner = tie.InnerException ?? tie;
            return (0.0, false, emptySeeds, $"runtime_error: {inner.GetType().Name}: {inner.Message}");
        }
        catch (Exception ex)
        {
            return (0.0, false, emptySeeds, $"runtime_error: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            alc.Unload();
        }
    }
}
