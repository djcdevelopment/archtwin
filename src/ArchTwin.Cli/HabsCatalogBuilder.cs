using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ArchTwin.Adapters.Valheim;
using ArchTwin.Core;

namespace ArchTwin.Cli;

internal sealed record HabsBenchEntry(string BuildingId, string Split, string Title, string PromptText);

internal sealed record CuratedBuildingSeed(
    string BuildingId,
    string SurveyId,
    string ShortTitle,
    string LocationSubtitle,
    string SheetCitation,
    string CompilationMethod,
    string SourceUrl,
    string License,
    string BuildingCategory,
    string StateRegion,
    string YearBuilt,
    string ComplexityTier,
    string Archetype,
    IReadOnlyList<string> KnownGeometryLimits,
    IReadOnlyList<EnvelopeObservation> Observations,
    string? RoofFormOverride = null,
    bool? HasPorticoOverride = null,
    int? DormerCountOverride = null,
    WingInput? WingOverride = null,
    string? LowerMatOverride = null,
    string? UpperMatOverride = null,
    string? RoofMatOverride = null,
    bool? HasPorchOverride = null,
    string? ChimneyOverride = null,
    string? SyntheticMetaText = null);

public static class HabsCatalogBuilder
{
    public static int BuildCatalog(string benchPackPath, string outputCatalogDir, string? classifiedPackPath = null)
    {
        var packEntries = LoadBenchPack(benchPackPath);
        Directory.CreateDirectory(outputCatalogDir);
        string compiledUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        var seeds = BuildCuratedSeeds();
        var manifestEntries = new List<object>();
        int totalCompiled = 0;
        int totalWatertight = 0;

        Console.WriteLine($"[Catalog] Compiling {seeds.Count} curated measured-fit HABS landmarks...");
        foreach (var seed in seeds)
        {
            packEntries.TryGetValue(seed.BuildingId, out var bench);
            string metaText = bench is not null ? ExtractMetaSection(bench.PromptText) : (seed.SyntheticMetaText ?? seed.ShortTitle);
            string ocrText = bench is not null ? ExtractOcrSection(bench.PromptText) : "";

            var solved = RelationalEnvelopeSolver.Solve(seed.BuildingId, seed.Observations, maxReconciliationMeters: 0.025);
            if (!string.Equals(solved.Status, "SOLVED", StringComparison.Ordinal))
                throw new InvalidOperationException($"Building '{seed.BuildingId}' failed solver gate: {solved.Status} ({solved.Reason})");

            var det = ArchitecturalDetailExtractor.ExtractFromText(metaText, ocrText, solved.WidthM, solved.DepthM, solved.EaveHeightM);
            var form = ArchitecturalFormExtractor.ExtractFromText(metaText, ocrText, solved.WidthM, solved.DepthM, solved.EaveHeightM, det.LowerWallMaterial);

            string lowerMat = seed.LowerMatOverride ?? (form.UseLogWalls && det.LowerWallMaterial == MaterialClass.Timber ? MaterialClass.Log : det.LowerWallMaterial);
            string upperMat = seed.UpperMatOverride ?? (form.UseLogWalls && det.UpperWallMaterial == MaterialClass.Timber ? MaterialClass.Log : det.UpperWallMaterial);
            string roofMat = seed.RoofMatOverride ?? det.RoofMaterial;
            string roofForm = seed.RoofFormOverride ?? form.RoofForm;
            bool hasPortico = seed.HasPorticoOverride ?? form.HasPortico;
            bool hasPorch = seed.HasPorchOverride ?? det.HasPorch;
            int dormers = seed.DormerCountOverride ?? form.DormerCount;
            var wing = seed.WingOverride ?? form.SecondaryWing;
            string? chimney = seed.ChimneyOverride ?? det.ChimneySide;

            var openings = ArchitecturalDetailExtractor.BuildRhythmicOpenings(solved.WidthM, solved.DepthM, det.FrontWindowBays);
            var evidenceTags = det.GroundedEvidence.Concat(form.GroundedFormEvidence).Distinct(StringComparer.Ordinal).ToList();

            var provenance = new ProvenanceReceipt(
                Archive: "LoC HABS",
                SurveyId: seed.SurveyId,
                BuildingId: seed.BuildingId,
                SourceUrl: seed.SourceUrl,
                License: seed.License,
                SheetCitation: seed.SheetCitation,
                ReconciliationMaxDeltaMm: solved.MaxReconciliationMm,
                ReconciliationGateMm: 25.0,
                SolverStatus: solved.Status,
                CompilationMethod: seed.CompilationMethod,
                EvidenceTags: evidenceTags,
                CompiledAtUtc: compiledUtc);

            var extSpec = new ExtravagantFeatureSpec(
                Archetype: seed.Archetype,
                HasWarmInteriorLighting: true,
                BuildingCategory: seed.BuildingCategory,
                StateRegion: seed.StateRegion,
                YearBuilt: seed.YearBuilt,
                ComplexityTier: seed.ComplexityTier,
                KnownGeometryLimits: seed.KnownGeometryLimits);

            var footprint = new MassingFootprintInput(
                BuildingId: seed.BuildingId,
                Title: seed.ShortTitle,
                Subtitle: seed.LocationSubtitle,
                WidthM: solved.WidthM,
                DepthM: solved.DepthM,
                EaveHeightM: solved.EaveHeightM,
                RidgeHeightM: solved.RidgeHeightM,
                RidgeAxis: solved.WidthM >= solved.DepthM ? "x" : "z",
                RoofForm: roofForm,
                LowerWallMaterial: lowerMat,
                UpperWallMaterial: upperMat,
                RoofMaterial: roofMat,
                HasFoundationPlinth: det.HasFoundationPlinth || lowerMat is MaterialClass.Timber or MaterialClass.Log,
                HasPorch: hasPorch,
                HasPortico: hasPortico,
                ChimneySide: chimney,
                DormerCount: dormers,
                IncludeInterior: true,
                Openings: openings,
                SecondaryWing: wing,
                Provenance: provenance,
                Extravagant: extSpec);

            var entry = CompileAndExportOne(
                footprint,
                outputCatalogDir,
                displayRoofForm: roofForm,
                category: seed.BuildingCategory,
                stateRegion: seed.StateRegion,
                yearBuilt: seed.YearBuilt,
                complexityTier: seed.ComplexityTier,
                archetype: seed.Archetype,
                knownGeometryLimits: seed.KnownGeometryLimits,
                classifierSeat: "measured-habs-ocr");
            manifestEntries.Add(entry);
            totalCompiled++;
            totalWatertight++;
        }

        if (!string.IsNullOrWhiteSpace(classifiedPackPath) && File.Exists(classifiedPackPath))
        {
            var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var classified = JsonSerializer.Deserialize<ClassifiedLocPack>(File.ReadAllText(classifiedPackPath), jsonOpts)
                ?? throw new InvalidDataException($"Failed to parse classified pack {classifiedPackPath}");

            Console.WriteLine($"[Catalog] Compiling {classified.Buildings.Count} local-GPU-classified LoC extravagant structures...");
            foreach (var c in classified.Buildings)
            {
                bool isCoveredBridge = string.Equals(c.Archetype, "covered_bridge", StringComparison.OrdinalIgnoreCase);
                bool isLighthouse = string.Equals(c.Archetype, "lighthouse", StringComparison.OrdinalIgnoreCase);
                bool includeInterior = !isCoveredBridge && !isLighthouse;

                // Normalize covered bridge span onto X axis so abutments & trusses run lengthwise
                double bw = c.WidthM;
                double bd = c.DepthM;
                if (isCoveredBridge && bw < bd)
                    (bw, bd) = (bd, bw);

                string compilerRoofForm = c.IsMansardRoof || string.Equals(c.RoofForm, "mansard", StringComparison.OrdinalIgnoreCase)
                    ? "hip"
                    : c.RoofForm;
                string displayRoofForm = c.IsMansardRoof ? "mansard" : c.RoofForm;

                int frontBays = isCoveredBridge ? 0 : Math.Clamp((int)Math.Round(bw / 3.4), 2, 7);
                var openings = frontBays > 0
                    ? ArchitecturalDetailExtractor.BuildRhythmicOpenings(bw, bd, frontBays)
                    : [];

                WingInput? primaryWing = c.HasWing && !isCoveredBridge && !isLighthouse
                    ? new WingInput(
                        Side: c.WingSide,
                        WidthM: Math.Round(Math.Clamp(bw * 0.36, 3.2, 7.2), 2),
                        DepthM: Math.Round(Math.Clamp(bd * 0.48, 3.2, 6.2), 2),
                        EaveHeightM: Math.Round(Math.Clamp(c.EaveHeightM * 0.75, 2.6, Math.Max(2.6, c.EaveHeightM - 0.4)), 2),
                        WallMaterial: c.LowerWallMaterial,
                        RoofMode: "gable")
                    : null;

                WingInput? secondWing = null;
                if (primaryWing is not null && bw >= 18.0 && c.Archetype is "courthouse" or "grand_estate" or "mansard_mansion")
                {
                    string oppSide = primaryWing.Side switch { "east" => "west", "west" => "east", _ => "west" };
                    secondWing = primaryWing with { Side = oppSide };
                }

                string archive = c.SurveyId.StartsWith("HAER", StringComparison.OrdinalIgnoreCase)
                    ? "LoC HAER"
                    : c.SurveyId.StartsWith("HALS", StringComparison.OrdinalIgnoreCase)
                        ? "LoC HALS"
                        : "LoC HABS";
                string sheetCitation = string.IsNullOrWhiteSpace(c.Description)
                    ? $"LoC {c.SurveyId} · Archival Record"
                    : $"LoC {c.SurveyId} · {c.Description}";

                var provenance = new ProvenanceReceipt(
                    Archive: archive,
                    SurveyId: c.SurveyId,
                    BuildingId: c.Id,
                    SourceUrl: c.SourceUrl,
                    License: "Public Domain (Library of Congress HABS/HAER/HALS)",
                    SheetCitation: sheetCitation,
                    ReconciliationMaxDeltaMm: 0.0,
                    ReconciliationGateMm: 25.0,
                    SolverStatus: "PARAMETRIC_ESTIMATE",
                    CompilationMethod: "parametric-habs",
                    EvidenceTags: [c.Archetype, c.BuildingCategory, c.StateRegion, $"gpu:{c.ClassifierSeat}"],
                    CompiledAtUtc: compiledUtc);

                var extSpec = new ExtravagantFeatureSpec(
                    Archetype: c.Archetype,
                    HasTower: c.HasTower,
                    TowerRadiusM: c.TowerRadiusM,
                    TowerHeightM: c.TowerHeightM,
                    TowerSides: c.TowerSides,
                    TowerPosition: c.TowerPosition,
                    HasDome: c.HasDome,
                    DomeRadiusM: c.DomeRadiusM,
                    DomeHeightM: c.DomeHeightM,
                    DomeMaterial: c.DomeMaterial,
                    HasCupola: c.HasCupola,
                    HasSpire: c.HasSpire,
                    SpireHeightM: c.SpireHeightM,
                    HasWrapPorch: c.HasWrapPorch,
                    IsMansardRoof: c.IsMansardRoof,
                    BayWindowCount: c.BayWindowCount,
                    SecondWing: secondWing,
                    HasWarmInteriorLighting: true,
                    BuildingCategory: c.BuildingCategory,
                    StateRegion: c.StateRegion,
                    YearBuilt: c.YearBuilt,
                    ComplexityTier: c.ComplexityTier,
                    KnownGeometryLimits: c.KnownGeometryLimits);

                var footprint = new MassingFootprintInput(
                    BuildingId: c.Id,
                    Title: c.ShortTitle,
                    Subtitle: c.Subtitle,
                    WidthM: bw,
                    DepthM: bd,
                    EaveHeightM: c.EaveHeightM,
                    RidgeHeightM: c.RidgeHeightM,
                    RidgeAxis: bw >= bd ? "x" : "z",
                    RoofForm: compilerRoofForm,
                    LowerWallMaterial: c.LowerWallMaterial,
                    UpperWallMaterial: c.UpperWallMaterial,
                    RoofMaterial: c.RoofMaterial,
                    HasFoundationPlinth: !isCoveredBridge,
                    HasPorch: c.HasPorch && !c.HasWrapPorch && !c.HasPortico && !isCoveredBridge,
                    HasPortico: c.HasPortico && !isCoveredBridge,
                    ChimneySide: isCoveredBridge || isLighthouse ? null : c.ChimneySide,
                    DormerCount: isCoveredBridge || isLighthouse ? 0 : c.DormerCount,
                    IncludeInterior: includeInterior,
                    Openings: openings,
                    SecondaryWing: primaryWing,
                    Provenance: provenance,
                    Extravagant: extSpec);

                var entry = CompileAndExportOne(
                    footprint,
                    outputCatalogDir,
                    displayRoofForm: displayRoofForm,
                    category: c.BuildingCategory,
                    stateRegion: c.StateRegion,
                    yearBuilt: c.YearBuilt,
                    complexityTier: c.ComplexityTier,
                    archetype: c.Archetype,
                    knownGeometryLimits: c.KnownGeometryLimits,
                    classifierSeat: c.ClassifierSeat);
                manifestEntries.Add(entry);
                totalCompiled++;
                totalWatertight++;
            }
        }

        // Remove stale non-LoC fixture directory if present
        string staleFixture = Path.Combine(outputCatalogDir, "hip-portico-manor");
        if (Directory.Exists(staleFixture))
            Directory.Delete(staleFixture, recursive: true);

        var manifest = new
        {
            schema = "ArchTwinCatalog.v1",
            generatedAtUtc = compiledUtc,
            totalBuildings = manifestEntries.Count,
            watertightCount = totalWatertight,
            buildings = manifestEntries,
        };
        string manifestPath = Path.Combine(outputCatalogDir, "manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        Console.WriteLine($"Catalog written: {manifestPath} ({totalWatertight}/{totalCompiled} buildings 100% WATERTIGHT)");
        return 0;
    }

    private static object CompileAndExportOne(
        MassingFootprintInput footprint,
        string outputCatalogDir,
        string displayRoofForm,
        string category,
        string stateRegion,
        string yearBuilt,
        string complexityTier,
        string archetype,
        IReadOnlyList<string> knownGeometryLimits,
        string classifierSeat)
    {
        var ir = MassingCompiler.Compile(footprint);
        var meshes = SolidMeshBuilder.TriangulateAll(ir);
        var audit = SolidMeshBuilder.AuditWatertight(meshes);
        if (!audit.IsWatertight || audit.BoundaryEdgeCount != 0 || audit.NonManifoldEdgeCount != 0 || audit.DegenerateTriangleCount != 0)
            throw new InvalidOperationException($"Building '{footprint.BuildingId}' failed watertightness audit: {audit.Summary}");

        byte[] glb = GltfExporter.ExportGlb(ir);
        byte[] stl = StlExporter.ExportBinaryStl(ir, scaleDivisor: 100.0, zUpMillimeters: true);
        var obj = ObjExporter.Export(ir, "model.mtl");
        string bp = ValheimBlueprintAdapter.ExportBlueprint(ir);

        string bDir = Path.Combine(outputCatalogDir, footprint.BuildingId);
        Directory.CreateDirectory(bDir);

        string irJson = ir.ToJson();
        File.WriteAllText(Path.Combine(bDir, "model.archtwin.json"), irJson, Encoding.UTF8);
        File.WriteAllBytes(Path.Combine(bDir, "model.glb"), glb);
        File.WriteAllBytes(Path.Combine(bDir, "model.stl"), stl);
        File.WriteAllText(Path.Combine(bDir, "model.obj"), obj.ObjText, Encoding.UTF8);
        File.WriteAllText(Path.Combine(bDir, "model.mtl"), obj.MtlText, Encoding.UTF8);
        File.WriteAllText(Path.Combine(bDir, "model.blueprint"), bp, Encoding.UTF8);

        string glbSha = Sha256Hex(glb);
        string stlSha = Sha256Hex(stl);
        string matSummary = footprint.LowerWallMaterial == footprint.UpperWallMaterial
            ? footprint.LowerWallMaterial
            : $"{footprint.LowerWallMaterial} / {footprint.UpperWallMaterial}";

        Console.WriteLine($"  [OK] {footprint.BuildingId,-10} {footprint.Provenance.SurveyId,-18} {archetype,-17} {audit.Summary} | glb={glb.Length / 1024.0:F1}KB");

        return new
        {
            id = footprint.BuildingId,
            surveyId = footprint.Provenance.SurveyId,
            title = footprint.Title,
            subtitle = footprint.Subtitle,
            category,
            stateRegion,
            yearBuilt,
            complexityTier,
            archetype,
            roofForm = displayRoofForm,
            primaryMaterial = matSummary,
            widthM = Math.Round(ir.Envelope.WidthM, 2),
            depthM = Math.Round(ir.Envelope.DepthM, 2),
            eaveHeightM = Math.Round(ir.Envelope.EaveHeightM, 2),
            ridgeHeightM = Math.Round(ir.Envelope.RidgeHeightM, 2),
            roofPitchDeg = Math.Round(ir.Envelope.RoofPitchDeg, 1),
            stories = ir.Envelope.Stories,
            reconciliationMaxDeltaMm = ir.Provenance.ReconciliationMaxDeltaMm,
            reconciliationGateMm = ir.Provenance.ReconciliationGateMm,
            compilationMethod = ir.Provenance.CompilationMethod,
            license = ir.Provenance.License,
            sheetCitation = ir.Provenance.SheetCitation,
            sourceUrl = ir.Provenance.SourceUrl,
            classifierSeat,
            knownGeometryLimits,
            irSha256 = ir.Provenance.IrSha256,
            glbSha256 = glbSha,
            stlSha256 = stlSha,
            solidCount = audit.SolidCount,
            triangleCount = audit.TriangleCount,
            watertight = audit.IsWatertight,
            artifacts = new
            {
                ir = $"catalog/{footprint.BuildingId}/model.archtwin.json",
                glb = $"catalog/{footprint.BuildingId}/model.glb",
                stl = $"catalog/{footprint.BuildingId}/model.stl",
                obj = $"catalog/{footprint.BuildingId}/model.obj",
                mtl = $"catalog/{footprint.BuildingId}/model.mtl",
                blueprint = $"catalog/{footprint.BuildingId}/model.blueprint",
            },
        };
    }

    private static List<CuratedBuildingSeed> BuildCuratedSeeds() =>
    [
        // 1. HABS CO-125-B — Altman Farm, Barn (1923, Denver CO)
        new CuratedBuildingSeed(
            "co0395", "HABS CO-125-B", "Altman Farm Gambrel Barn",
            "Gambrel Barn & Grain Elevator · Denver, CO (1923)",
            "LoC HABS CO-125-B · Measured Drawings 1–2 of 2 (Karen Hardaway, 1992)",
            "measured-fit", "https://www.loc.gov/item/co0395/", "Public Domain (Library of Congress HABS)",
            "Agricultural & Barns", "Colorado", "1923", "Measured-Fit", "gambrel_barn",
            ["Interior grain auger pit, lifting belt mechanism, and sloped metal feed chutes omitted from structural massing"],
            [
                new("w1", "plan_width", "north_elev", 24.384, 1.0, "Sheet 1: 80'-0\" (24.384m)"),
                new("w2", "plan_width", "section_aa", 24.366, 0.9, "Sheet 2: 79'-11.25\" check"),
                new("d1", "plan_depth", "section_aa", 8.839, 1.0, "Sheet 1: 28'-11\" (8.839m)"),
                new("d2", "plan_depth", "plan", 8.852, 0.9, "Sheet 2: axonometric span"),
                new("e1", "eave_height", "section_aa", 4.650, 1.0, "Sheet 1: upper clapboard eave plate"),
                new("r1", "ridge_height", "section_aa", 8.650, 1.0, "Sheet 1: gambrel plank-truss ridge"),
            ],
            RoofFormOverride: "gambrel",
            ChimneyOverride: "west"),

        // 2. HABS VA-1007 — 117 Cream Street House (1850, Charlottesville VA)
        new CuratedBuildingSeed(
            "va0044", "HABS VA-1007", "117 Cream Street House",
            "Jeffersonian Raised Cottage · Charlottesville, VA (1850)",
            "LoC HABS VA-1007 · Measured Drawings 1–5 of 5 (UVA School of Arch, 1975)",
            "measured-fit", "https://www.loc.gov/item/va0044/", "Public Domain (Library of Congress HABS)",
            "Historic Residences", "Virginia", "1850", "Measured-Fit", "jeffersonian_cottage",
            ["Classical cornice dentils, architrave profiles, and interior mantel pilasters simplified to planar solids"],
            [
                new("w1", "plan_width", "plan_1", 8.471, 1.0, "Sheet 2: 27'-9 1/2\""),
                new("w2", "plan_width", "plan_2", 8.458, 0.9, "Sheet 2: 2nd floor check"),
                new("d1", "plan_depth", "plan_1", 8.166, 1.0, "Sheet 2: 26'-9 1/2\""),
                new("e1", "eave_height", "section", 5.280, 1.0, "Sheet 5: raised masonry base + main story"),
                new("r1", "ridge_height", "section", 7.980, 1.0, "Sheet 5: 26'-2\" overall ridge"),
            ],
            HasPorticoOverride: true,
            DormerCountOverride: 2,
            ChimneyOverride: "east"),

        // 3. HABS TX-3522-B — Bastrop State Park Cabin No. 4 (1935, Bastrop TX)
        new CuratedBuildingSeed(
            "tx1037", "HABS TX-3522-B", "Bastrop Park Stone Cabin #4",
            "Load-Bearing Red Sandstone Cabin · Bastrop, TX (1935)",
            "LoC HABS TX-3522-B · Measured Drawings 1–5 of 5 (2003 Peterson Prize)",
            "measured-fit", "https://www.loc.gov/item/tx1037/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Texas", "1935", "Measured-Fit", "stone_cabin",
            ["Battered sandstone wall taper and stepped sloping site grade approximated as vertical walls on flat plinth"],
            [
                new("w1", "plan_width", "plan", 14.884, 1.0, "Sheet 1: 48'-10\""),
                new("w2", "plan_width", "site_plan", 14.870, 0.8, "Sheet 1: site plan check"),
                new("d1", "plan_depth", "plan", 9.169, 1.0, "Sheet 1: 30'-1\""),
                new("e1", "eave_height", "north_elev", 2.950, 1.0, "Sheet 2-4: roof edge & 9'-10\" ceiling"),
                new("r1", "ridge_height", "north_elev", 4.650, 1.0, "Sheet 2-3: sandstone gable ridge"),
            ],
            HasPorchOverride: true,
            ChimneyOverride: "west"),

        // 4. HABS AK-221 — 105 Dunkel Street Cabin (1910, Fairbanks AK)
        new CuratedBuildingSeed(
            "ak0535", "HABS AK-221", "105 Dunkel Street Log Cabin",
            "White Spruce Log Cabin & Addition · Fairbanks, AK (1910)",
            "LoC HABS AK-221 · Measured Drawings 1–5 of 5 (Grant Crosby, NPS, 2007)",
            "measured-fit", "https://www.loc.gov/item/ak0535/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Alaska", "1910", "Measured-Fit", "log_cabin",
            ["Individual saddle-notched white spruce log courses and protruding corner log crowns simplified to continuous wall slabs"],
            [
                new("w1", "plan_width", "plan", 6.299, 1.0, "Sheet 2: 20'-8\" main log cabin"),
                new("w2", "plan_width", "basement", 6.312, 0.8, "Sheet 2: 20'-8.5\" sill check"),
                new("d1", "plan_depth", "plan", 5.690, 1.0, "Sheet 2: 18'-8\""),
                new("e1", "eave_height", "elev", 2.850, 1.0, "Sheet 3: spruce log eave plate"),
                new("r1", "ridge_height", "elev", 4.750, 1.0, "Sheet 3: main cabin ridge"),
            ],
            WingOverride: new WingInput("east", 4.57, 4.20, 2.55, MaterialClass.Timber, "shed"),
            ChimneyOverride: "west"),

        // 5. HABS PA-1047 — Bertolet-Herbein Cabin (1740, Berks County PA)
        new CuratedBuildingSeed(
            "pa0119", "HABS PA-1047", "Bertolet-Herbein Log Cabin",
            "2-Story Pennsylvania-German Cabin · Berks County, PA (1740)",
            "LoC HABS PA-1047 · Measured Drawings 1–2 of 2 (Mission 66 / UPenn, 1958)",
            "measured-fit", "https://www.loc.gov/item/pa0119/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Pennsylvania", "1740", "Measured-Fit", "colonial_log_cabin",
            ["Chamfered rough-hewn roof rafters without ridge pole and hand-forged shutter hardware omitted"],
            [
                new("w1", "plan_width", "plan_1", 9.093, 1.0, "Sheet 2: 29'-10\""),
                new("w2", "plan_width", "plan_2", 9.076, 0.9, "Sheet 2: 29'-9.3\" 2nd floor"),
                new("d1", "plan_depth", "plan_1", 6.528, 1.0, "Sheet 2: 21'-5\""),
                new("e1", "eave_height", "section", 4.700, 1.0, "Sheet 2: 2-story top of plate"),
                new("r1", "ridge_height", "section", 7.450, 1.0, "Sheet 2: steep colonial slate gable"),
            ],
            LowerMatOverride: MaterialClass.Log,
            UpperMatOverride: MaterialClass.Log,
            RoofMatOverride: MaterialClass.Slate,
            ChimneyOverride: "west"),

        // 6. HABS TN-52-A — The Hermitage, West Cabin (1800, Davidson County TN)
        new CuratedBuildingSeed(
            "tn0304", "HABS TN-52-A", "The Hermitage West Cabin",
            "Single-Pen Tulip Poplar Log House · Davidson County, TN (1800)",
            "LoC HABS TN-52-A · Measured Drawings 1–2 of 2 (Mark Schara / NPS, 1999)",
            "measured-fit", "https://www.loc.gov/item/tn0304/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Tennessee", "1800", "Measured-Fit", "single_pen_cabin",
            ["Individual tulip-poplar hewn logs, chinking seams, and box-cornice trim simplified to monolithic timber walls"],
            [
                new("w1", "plan_width", "plan", 7.953, 1.0, "Sheet 1: 26'-1 1/8\""),
                new("w2", "plan_width", "elev", 7.938, 0.8, "Sheet 2: elevation check"),
                new("d1", "plan_depth", "elev", 6.350, 1.0, "Sheet 2: 20'-10\""),
                new("e1", "eave_height", "elev", 2.635, 1.0, "Sheet 2: 8'-7 3/4\""),
                new("r1", "ridge_height", "elev", 5.650, 1.0, "Sheet 2: 43.5° gable ridge"),
            ],
            ChimneyOverride: "east"),
    ];

    private static Dictionary<string, HabsBenchEntry> LoadBenchPack(string path)
    {
        var dict = new Dictionary<string, HabsBenchEntry>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return dict;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("buildings", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return dict;
        foreach (var el in arr.EnumerateArray())
        {
            string id = el.GetProperty("building_id").GetString() ?? "";
            string split = el.GetProperty("split").GetString() ?? "";
            string title = el.GetProperty("title").GetString() ?? id;
            string prompt = el.GetProperty("prompt_text").GetString() ?? "";
            if (!string.IsNullOrEmpty(id))
                dict[id] = new HabsBenchEntry(id, split, title, prompt);
        }
        return dict;
    }

    private static string ExtractMetaSection(string promptText)
    {
        int idx = promptText.IndexOf("ocr_excerpt:", StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? promptText[..idx] : promptText;
    }

    private static string ExtractOcrSection(string promptText)
    {
        int idx = promptText.IndexOf("ocr_excerpt:", StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? promptText[(idx + "ocr_excerpt:".Length)..] : "";
    }

    private static string Sha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
