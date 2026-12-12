using System.Text.RegularExpressions;
using ArchTwin.Oracle.Suites;

namespace ArchTwin.Oracle;

public delegate (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) DirectSuiteRunner(
    Dictionary<string, string> paths,
    string? candidateTargetName,
    int candidateLoc);

public sealed record SuiteDescriptor(
    string Name,
    string DefaultTargetFile,
    string TargetProjectDir,
    string RequiredNamespace,
    bool ForbidValheimTokens,
    string[] CoreFiles,
    string[] AdapterFiles,
    string SuiteFileName,
    string SuiteTypeFullName,
    DirectSuiteRunner DirectRunner,
    int MaxLoc);

public static class OracleRegistry
{
    public static readonly Regex ForbiddenBuildingIdsRegex = new(
        @"\b(co0395|va0044|tx1037|ak0535|pa0119|tn0304|mt0702|tx1238|md2171|tn0305)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static readonly Regex ForbiddenThirdPartyRegex = new(
        @"\b(Newtonsoft|SharpGLTF)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static readonly Regex ForbiddenValheimRegex = new(
        @"(Valheim|PrefabLexicon|RewindPiece|wood_roof|stone_wall_2x1)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static readonly IReadOnlyList<SuiteDescriptor> AllSuites =
    [
        new(
            Name: "roof-builder",
            DefaultTargetFile: "RoofMassingBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "RoofMassingBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "RoofMassingSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.RoofMassingSuite",
            DirectRunner: RoofMassingSuite.Run,
            MaxLoc: 400),
        new(
            Name: "appendage-builder",
            DefaultTargetFile: "AppendageMassingBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "AppendageMassingBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "AppendageMassingSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.AppendageMassingSuite",
            DirectRunner: AppendageMassingSuite.Run,
            MaxLoc: 520),
        new(
            Name: "extravagant-builder",
            DefaultTargetFile: "ExtravagantFormBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "ExtravagantFormBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "ExtravagantFormSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.ExtravagantFormSuite",
            DirectRunner: ExtravagantFormSuite.Run,
            MaxLoc: 480),
        new(
            Name: "ornate-arcade",
            DefaultTargetFile: "OrnateArcadeBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "OrnateArcadeBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "OrnateArcadeSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.OrnateArcadeSuite",
            DirectRunner: OrnateArcadeSuite.Run,
            MaxLoc: 260),
        new(
            Name: "battered-grade",
            DefaultTargetFile: "BatteredGradeBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "BatteredGradeBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "BatteredGradeSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.BatteredGradeSuite",
            DirectRunner: BatteredGradeSuite.Run,
            MaxLoc: 220),
        new(
            Name: "cruciform-bastion",
            DefaultTargetFile: "CruciformAndBastionBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "CruciformAndBastionBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "CruciformBastionSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.CruciformBastionSuite",
            DirectRunner: CruciformBastionSuite.Run,
            MaxLoc: 280),
        new(
            Name: "truss-canopy",
            DefaultTargetFile: "TrussAndCanopyBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "TrussAndCanopyBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "TrussAndCanopySuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.TrussAndCanopySuite",
            DirectRunner: TrussAndCanopySuite.Run,
            MaxLoc: 260),
        new(
            Name: "spans-water",
            DefaultTargetFile: "SpansAndWaterBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "SpansAndWaterBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "SpansAndWaterSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.SpansAndWaterSuite",
            DirectRunner: SpansAndWaterSuite.Run,
            MaxLoc: 280),
        new(
            Name: "towers-industry",
            DefaultTargetFile: "TowersAndIndustryBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "TowersAndIndustryBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "TowersAndIndustrySuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.TowersAndIndustrySuite",
            DirectRunner: TowersAndIndustrySuite.Run,
            MaxLoc: 300),
        new(
            Name: "landmarks-props",
            DefaultTargetFile: "LandmarksAndPropsBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "LandmarksAndPropsBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "LandmarksAndPropsSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.LandmarksAndPropsSuite",
            DirectRunner: LandmarksAndPropsSuite.Run,
            MaxLoc: 320),
        new(
            Name: "heavy-infra",
            DefaultTargetFile: "HeavyInfraAndDefenseBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "HeavyInfraAndDefenseBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "HeavyInfraAndDefenseSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.HeavyInfraAndDefenseSuite",
            DirectRunner: HeavyInfraAndDefenseSuite.Run,
            MaxLoc: 340),
        new(
            Name: "lighthouse-station",
            DefaultTargetFile: "LighthouseSilhouetteBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "LighthouseSilhouetteBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "LighthouseStationSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.LighthouseStationSuite",
            DirectRunner: LighthouseStationSuite.Run,
            MaxLoc: 260),
        new(
            Name: "orthodox-church",
            DefaultTargetFile: "OrthodoxChurchSilhouetteBuilder.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "OrthodoxChurchSilhouetteBuilder.cs"],
            AdapterFiles: [],
            SuiteFileName: "OrthodoxChurchSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.OrthodoxChurchSuite",
            DirectRunner: OrthodoxChurchSuite.Run,
            MaxLoc: 260),
        new(
            Name: "massing-compiler",
            DefaultTargetFile: "MassingCompiler.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles:
            [
                "ArchitecturalMassingIR.cs",
                "SolidMeshBuilder.cs",
                "RoofMassingBuilder.cs",
                "AppendageMassingBuilder.cs",
                "ExtravagantFormBuilder.cs",
                "OrnateArcadeBuilder.cs",
                "BatteredGradeBuilder.cs",
                "CruciformAndBastionBuilder.cs",
                "TrussAndCanopyBuilder.cs",
                "SpansAndWaterBuilder.cs",
                "TowersAndIndustryBuilder.cs",
                "LandmarksAndPropsBuilder.cs",
                "HeavyInfraAndDefenseBuilder.cs",
                "LighthouseSilhouetteBuilder.cs",
                "OrthodoxChurchSilhouetteBuilder.cs",
                "MassingCompiler.cs",
            ],
            AdapterFiles: [],
            SuiteFileName: "MassingCompilerSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.MassingCompilerSuite",
            DirectRunner: MassingCompilerSuite.Run,
            MaxLoc: 520),
        new(
            Name: "gltf-exporter",
            DefaultTargetFile: "GltfExporter.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "GltfExporter.cs"],
            AdapterFiles: [],
            SuiteFileName: "GltfExporterSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.GltfExporterSuite",
            DirectRunner: GltfExporterSuite.Run,
            MaxLoc: 520),
        new(
            Name: "stl-exporter",
            DefaultTargetFile: "StlExporter.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "StlExporter.cs"],
            AdapterFiles: [],
            SuiteFileName: "StlExporterSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.StlExporterSuite",
            DirectRunner: StlExporterSuite.Run,
            MaxLoc: 160),
        new(
            Name: "obj-exporter",
            DefaultTargetFile: "ObjExporter.cs",
            TargetProjectDir: "ArchTwin.Core",
            RequiredNamespace: "ArchTwin.Core",
            ForbidValheimTokens: true,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs", "ObjExporter.cs"],
            AdapterFiles: [],
            SuiteFileName: "ObjExporterSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.ObjExporterSuite",
            DirectRunner: ObjExporterSuite.Run,
            MaxLoc: 150),
        new(
            Name: "valheim-adapter",
            DefaultTargetFile: "ValheimBlueprintAdapter.cs",
            TargetProjectDir: "ArchTwin.Adapters.Valheim",
            RequiredNamespace: "ArchTwin.Adapters.Valheim",
            ForbidValheimTokens: false,
            CoreFiles: ["ArchitecturalMassingIR.cs", "SolidMeshBuilder.cs"],
            AdapterFiles: ["ValheimBlueprintAdapter.cs"],
            SuiteFileName: "ValheimAdapterSuite.cs",
            SuiteTypeFullName: "ArchTwin.Oracle.Suites.ValheimAdapterSuite",
            DirectRunner: ValheimAdapterSuite.Run,
            MaxLoc: 400),
    ];

    public static SuiteDescriptor? FindByName(string name)
    {
        string normalized = name.Trim().ToLowerInvariant();
        return AllSuites.FirstOrDefault(s => s.Name == normalized);
    }

    public static SuiteDescriptor? InferSuiteForCandidate(string candidatePath, string candidateSource)
    {
        string fileName = Path.GetFileName(candidatePath);
        foreach (var s in AllSuites)
        {
            if (string.Equals(s.DefaultTargetFile, fileName, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        foreach (var s in AllSuites)
        {
            string stem = Path.GetFileNameWithoutExtension(s.DefaultTargetFile);
            if (Regex.IsMatch(candidateSource, $@"\bclass\s+{Regex.Escape(stem)}\b"))
                return s;
        }
        return null;
    }

    public static int CountLines(string text)
    {
        if (text.Length == 0) return 0;
        int count = 0;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is not null) count++;
        return count;
    }
}
