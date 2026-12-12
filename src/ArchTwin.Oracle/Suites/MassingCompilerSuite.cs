using System.Numerics;
using System.Text.RegularExpressions;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class MassingCompilerSuite
{
    private const int MaxLoc = 220;
    private static readonly Regex ShaHexRe = new("^[0-9a-f]{64}$", RegexOptions.Compiled);

    private static MassingFootprintInput MakeTwoStoryInput(
        string id,
        bool includeWingAndPortico)
    {
        var openings = new List<WallOpeningInput>
        {
            new("d-south", "south", "door", CenterU: 7.0, WidthM: 1.2, SillHeightM: 0.0, HeightM: 2.1),
            new("w-s1", "south", "window", CenterU: 3.0, WidthM: 1.1, SillHeightM: 0.9, HeightM: 1.35),
            new("w-s2", "south", "window", CenterU: 11.0, WidthM: 1.1, SillHeightM: 0.9, HeightM: 1.35),
            new("w-n1", "north", "window", CenterU: 7.0, WidthM: 1.2, SillHeightM: 0.9, HeightM: 1.35),
        };

        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "TEST-COMP-" + id,
            BuildingId: id,
            SourceUrl: "https://example.invalid/" + id,
            License: "Public Domain",
            SheetCitation: "Sheet 1-3",
            ReconciliationMaxDeltaMm: 8.5,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: ["two-story", "gable"],
            CompiledAtUtc: "2026-12-12T00:00:00Z");

        return new MassingFootprintInput(
            BuildingId: id,
            Title: "Compiler Test " + id,
            Subtitle: "2-story split material",
            WidthM: 14.0,
            DepthM: 9.0,
            EaveHeightM: 5.4,
            RidgeHeightM: 8.4,
            RidgeAxis: "x",
            RoofForm: "gable",
            LowerWallMaterial: MaterialClass.Stone,
            UpperWallMaterial: MaterialClass.Timber,
            RoofMaterial: MaterialClass.Shingle,
            HasFoundationPlinth: true,
            HasPorch: false,
            HasPortico: includeWingAndPortico,
            ChimneySide: "west",
            DormerCount: 0,
            IncludeInterior: true,
            Openings: openings,
            SecondaryWing: includeWingAndPortico
                ? new WingInput("east", 4.5, 4.0, 3.6, MaterialClass.Timber, "shed")
                : null,
            Provenance: prov);
    }

    private static (Vector3 Min, Vector3 Max, Vector3 Mid) BoundsOf(ElementMesh m)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var v in m.Vertices)
        {
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        return (min, max, (min + max) * 0.5f);
    }

    private static bool BoxOverlaps(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB, float eps = 0.02f) =>
        minA.X < maxB.X - eps && maxA.X > minB.X + eps &&
        minA.Y < maxB.Y - eps && maxA.Y > minB.Y + eps &&
        minA.Z < maxB.Z - eps && maxA.Z > minB.Z + eps;

    private static string StripComments(string src)
    {
        string noBlock = Regex.Replace(src, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return Regex.Replace(noBlock, @"//[^\r\n]*", "");
    }

    private static int CountDistinctClusters(IEnumerable<float> values, float tolerance)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return 0;
        int clusters = 1;
        float anchor = sorted[0];
        for (int i = 1; i < sorted.Count; i++)
        {
            if (sorted[i] - anchor > tolerance)
            {
                clusters++;
                anchor = sorted[i];
            }
        }
        return clusters;
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) Run(
        Dictionary<string, string> paths,
        string? candidateTargetName,
        int candidateLoc)
    {
        _ = candidateTargetName;

        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passedCount = 0;

        string? strippedSource = null;
        if (paths.TryGetValue("candidate_path", out var candPath) && File.Exists(candPath))
            strippedSource = StripComments(File.ReadAllText(candPath));

        void Record(string name, int subPassed, int subTotal, List<string> seedErrs)
        {
            bool ok = subPassed == subTotal && seedErrs.Count == 0;
            double s = ok ? 1.0 : Math.Round(0.85 * subPassed / Math.Max(1, subTotal), 4);
            seedScores[name] = s;
            if (ok) passedCount++;
            else errs.Add($"{name}: {string.Join(", ", seedErrs)}");
        }

        MassingFootprintInput coreInp = MakeTwoStoryInput("comp-core", includeWingAndPortico: false);
        ArchitecturalMassingIR? coreIr = null;
        List<(MassElement El, ElementMesh Mesh, Vector3 Min, Vector3 Max, Vector3 Mid)> coreItems = [];
        double baseFloorY = 0.0;

        // Seed 1: envelope_and_watertight
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            coreIr = MassingCompiler.Compile(coreInp);
            var meshes = SolidMeshBuilder.TriangulateAll(coreIr);
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            coreItems = coreIr.Elements
                .Zip(meshes, (el, m) => { var b = BoundsOf(m); return (el, m, b.Min, b.Max, b.Mid); })
                .ToList();

            var l1Floor = coreIr.FloorLevels.FirstOrDefault(f => f.StoryIndex == 1);
            if (l1Floor is not null) baseFloorY = l1Floor.ElevationM;
            else
            {
                var f1 = coreItems.FirstOrDefault(x => x.El.Role == ElementRole.FloorSlab && x.El.StoryIndex == 1);
                if (f1.El is not null) baseFloorY = f1.Max.Y;
            }

            if (audit.IsWatertight && coreIr.Schema == ArchitecturalMassingIR.CurrentSchema
                && coreIr.CoordinateSystem == ArchitecturalMassingIR.RightHandedYUpMeters) sp++;
            else e1.Add($"watertight={audit.IsWatertight} schema={coreIr.Schema} ({audit.Summary})");

            bool hasFound = coreIr.Elements.Any(e => e.Role == ElementRole.Foundation);
            bool hasFloor = coreIr.Elements.Any(e => e.Role == ElementRole.FloorSlab);
            int extWalls = coreIr.Elements.Count(e => e.Role == ElementRole.ExteriorWall);
            bool hasRoof = coreIr.Elements.Any(e => e.Role == ElementRole.RoofSlope);
            if (hasFound && hasFloor) sp++;
            else e1.Add($"missing foundation={hasFound} floorSlab={hasFloor}");

            if (extWalls >= 4 && hasRoof) sp++;
            else e1.Add($"extWalls={extWalls}(>=4) roofSlope={hasRoof}");

            bool delegatesRoof = strippedSource is null
                || strippedSource.Contains("RoofMassingBuilder.AppendRoofAndDormers(", StringComparison.Ordinal);
            if (delegatesRoof && coreIr.Envelope.Stories >= 2) sp++;
            else e1.Add($"delegatesRoof={delegatesRoof} stories={coreIr.Envelope.Stories}");

            Record("envelope_and_watertight", sp, 4, e1);
        }
        catch (Exception ex) { Record("envelope_and_watertight", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 2: pierced_openings
        try
        {
            var e2 = new List<string>();
            int sp = 0;
            if (coreIr is null) { Record("pierced_openings", 0, 3, ["core IR compilation failed"]); }
            else
            {
            var extWallItems = coreItems.Where(x => x.El.Role == ElementRole.ExteriorWall).ToList();
            float depth = (float)coreInp.DepthM;

            // South door volume: (x in [6.6..7.4], y in [0.5..1.8], z in [DepthM-0.3..DepthM+0.3])
            var doorMin = new Vector3(6.6f, 0.5f, depth - 0.3f);
            var doorMax = new Vector3(7.4f, 1.8f, depth + 0.3f);
            var doorBlockers = extWallItems.Where(w => BoxOverlaps(w.Min, w.Max, doorMin, doorMax)).ToList();
            bool hasSouthWalls = extWallItems.Any(w => w.Max.Z >= depth - 0.5f && w.Min.Z <= depth + 0.5f);
            if (hasSouthWalls && doorBlockers.Count == 0) sp++;
            else e2.Add($"doorPierced fail hasSouthWalls={hasSouthWalls} blockers={doorBlockers.Count}");

            // Window openings at x=3.0 and x=11.0 on south facade
            var winFramesOrGlass = coreItems.Where(x =>
                (x.El.Role == ElementRole.OpeningFrame || x.El.Material == MaterialClass.Glass)
                && x.Max.Z >= depth - 0.6f && x.Min.Z <= depth + 0.6f).ToList();
            if (winFramesOrGlass.Count >= 2) sp++;
            else e2.Add($"southWindowFramesOrGlass={winFramesOrGlass.Count}(need >=2)");

            // Check window pierce + sill below + lintel/spandrel above on south windows (x=3.0, x=11.0)
            float bfY = (float)baseFloorY;
            int validWins = 0;
            foreach (float wx in new[] { 3.0f, 11.0f })
            {
                var glassMin = new Vector3(wx - 0.35f, bfY + 1.15f, depth - 0.3f);
                var glassMax = new Vector3(wx + 0.35f, bfY + 1.95f, depth + 0.3f);
                bool clearOpening = !extWallItems.Any(w => BoxOverlaps(w.Min, w.Max, glassMin, glassMax));
                bool hasSill = extWallItems.Any(w =>
                    w.Max.Z >= depth - 0.5f && w.Min.X <= wx + 0.35f && w.Max.X >= wx - 0.35f
                    && w.Max.Y <= bfY + 1.15f && w.Max.Y >= bfY + 0.3f);
                bool hasLintel = extWallItems.Any(w =>
                    w.Max.Z >= depth - 0.5f && w.Min.X <= wx + 0.35f && w.Max.X >= wx - 0.35f
                    && w.Min.Y >= bfY + 1.95f);
                if (clearOpening && hasSill && hasLintel) validWins++;
                else e2.Add($"win@{wx:F0}(clear={clearOpening},sill={hasSill},lintel={hasLintel})");
            }
            if (validWins == 2) sp++;

            Record("pierced_openings", sp, 3, e2);
            }
        }
        catch (Exception ex) { Record("pierced_openings", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 3: interior_rooms_hearth_chimney
        try
        {
            var e3 = new List<string>();
            int sp = 0;
            if (coreIr is null) { Record("interior_rooms_hearth_chimney", 0, 4, ["core IR compilation failed"]); }
            else
            {
            var intWalls = coreItems.Where(x => x.El.Role == ElementRole.InteriorWall).ToList();
            bool allInside = intWalls.Count >= 2 && intWalls.All(w =>
                w.Min.X >= 0.05f && w.Max.X <= (float)coreInp.WidthM - 0.05f &&
                w.Min.Z >= 0.05f && w.Max.Z <= (float)coreInp.DepthM - 0.05f);
            if (allInside) sp++;
            else e3.Add($"interiorWalls={intWalls.Count}(>=2) allInside={allInside}");

            // Check doorway gap: no single Level-1 interior wall seals >90% across entire width or depth continuously
            float bfY = (float)baseFloorY;
            bool sealsWholeWidthOrDepth = intWalls.Any(w =>
                w.Min.Y <= bfY + 0.5f && w.Max.Y >= bfY + 1.8f &&
                ((w.Min.X <= 0.6f && w.Max.X >= (float)coreInp.WidthM - 0.6f) ||
                 (w.Min.Z <= 0.6f && w.Max.Z >= (float)coreInp.DepthM - 0.6f)));
            if (intWalls.Count >= 2 && !sealsWholeWidthOrDepth) sp++;
            else e3.Add($"interiorDoorwayGap fail walls={intWalls.Count} unbrokenSeal={sealsWholeWidthOrDepth}");

            var hearths = coreItems.Where(x => x.El.Role == ElementRole.Hearth
                && x.Mid.X > 0.0f && x.Mid.X < (float)coreInp.WidthM
                && x.Mid.Z > 0.0f && x.Mid.Z < (float)coreInp.DepthM).ToList();
            if (hearths.Count >= 1) sp++;
            else e3.Add($"hearthInside={hearths.Count}<1");

            var chimneys = coreItems.Where(x => x.El.Role == ElementRole.Chimney).ToList();
            bool chimneyOk = chimneys.Any(c => c.Max.Y > (float)coreInp.RidgeHeightM + 0.05f && c.Mid.X <= 2.0f);
            if (chimneyOk) sp++;
            else e3.Add($"chimneyWestAboveRidge fail count={chimneys.Count} maxY={(chimneys.Count > 0 ? chimneys.Max(c => c.Max.Y) : 0f):F2}");

            Record("interior_rooms_hearth_chimney", sp, 4, e3);
            }
        }
        catch (Exception ex) { Record("interior_rooms_hearth_chimney", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 4: multistory_stairwell_cutout
        try
        {
            var e4 = new List<string>();
            int sp = 0;
            if (coreIr is null) { Record("multistory_stairwell_cutout", 0, 3, ["core IR compilation failed"]); }
            else
            {
            var l2Slabs = coreItems.Where(x => x.El.Role == ElementRole.FloorSlab && x.El.StoryIndex == 2).ToList();
            if (l2Slabs.Count >= 2) sp++;
            else e4.Add($"level2FloorSlabs={l2Slabs.Count}(need >=2 boxes for stairwell cutout)");

            var intStairs = coreItems.Where(x => x.El.Role == ElementRole.Stair
                && x.Mid.X >= 0.0f && x.Mid.X <= (float)coreInp.WidthM
                && x.Mid.Z >= 0.0f && x.Mid.Z <= (float)coreInp.DepthM)
                .OrderBy(x => x.Max.Y)
                .ToList();
            int distinctSteps = CountDistinctClusters(intStairs.Select(s => s.Max.Y), 0.08f);
            float l2MinY = l2Slabs.Count > 0 ? l2Slabs.Min(s => s.Min.Y) : (float)(coreInp.EaveHeightM * 0.5);
            bool stairsRise = intStairs.Count >= 4 && distinctSteps >= 4
                && intStairs.First().Min.Y <= (float)baseFloorY + 0.6f
                && intStairs.Last().Max.Y >= l2MinY - 0.55f;
            if (stairsRise) sp++;
            else e4.Add($"stairs={intStairs.Count} distinctSteps={distinctSteps}(>=4) l2MinY={l2MinY:F2}");

            bool noTopOverlap = false;
            double l2Area = l2Slabs.Sum(s => (double)(s.Max.X - s.Min.X) * (s.Max.Z - s.Min.Z));
            double fullArea = coreInp.WidthM * coreInp.DepthM;
            if (intStairs.Count >= 1 && l2Slabs.Count >= 2)
            {
                var topStep = intStairs.Last();
                bool overlaps = l2Slabs.Any(s =>
                    Math.Min(s.Max.X, topStep.Max.X) - Math.Max(s.Min.X, topStep.Min.X) > 0.05f &&
                    Math.Min(s.Max.Z, topStep.Max.Z) - Math.Max(s.Min.Z, topStep.Min.Z) > 0.05f);
                noTopOverlap = !overlaps && l2Area < fullArea - 0.8;
            }
            if (noTopOverlap) sp++;
            else e4.Add($"stairwellCutout fail l2Area={l2Area:F1}/{fullArea:F1} overlapsTop={(!noTopOverlap)}");

            Record("multistory_stairwell_cutout", sp, 3, e4);
            }
        }
        catch (Exception ex) { Record("multistory_stairwell_cutout", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 5: split_materials_levels_sha
        try
        {
            var e5 = new List<string>();
            int sp = 0;
            var s5Inp = MakeTwoStoryInput("comp-full", includeWingAndPortico: true);
            var irA = MassingCompiler.Compile(s5Inp);
            var irB = MassingCompiler.Compile(s5Inp);

            var l1Walls = irA.Elements.Where(e => e.Role == ElementRole.ExteriorWall && e.StoryIndex == 1).ToList();
            var l2Walls = irA.Elements.Where(e => e.Role == ElementRole.ExteriorWall && e.StoryIndex == 2).ToList();
            bool splitMatOk = l1Walls.Count > 0 && l1Walls.All(w => w.Material == s5Inp.LowerWallMaterial)
                && l2Walls.Count > 0 && l2Walls.All(w => w.Material == s5Inp.UpperWallMaterial);
            if (splitMatOk) sp++;
            else e5.Add($"splitMaterials fail l1={l1Walls.Count}({l1Walls.FirstOrDefault()?.Material}) l2={l2Walls.Count}({l2Walls.FirstOrDefault()?.Material})");

            bool levelsOrdered = irA.FloorLevels.Count >= 3;
            for (int i = 1; levelsOrdered && i < irA.FloorLevels.Count; i++)
            {
                if (irA.FloorLevels[i].ElevationM < irA.FloorLevels[i - 1].ElevationM)
                    levelsOrdered = false;
            }
            if (levelsOrdered) sp++;
            else e5.Add($"floorLevels count={irA.FloorLevels.Count}(>=3) ordered={levelsOrdered}");

            bool shaOk = ShaHexRe.IsMatch(irA.Provenance.IrSha256)
                && string.Equals(irA.Provenance.IrSha256, irB.Provenance.IrSha256, StringComparison.Ordinal);
            if (shaOk) sp++;
            else e5.Add($"irSha256 invalid or non-deterministic ('{irA.Provenance.IrSha256}')");

            // Check AppendageMassingBuilder delegation (works both before and after AppendageMassingBuilder is evolved)
            var probe = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(probe, s5Inp, baseFloorY, s5Inp.EaveHeightM);
            bool sourceCallsApp = strippedSource is null
                || strippedSource.Contains("AppendageMassingBuilder.AppendWingsAndPortico(", StringComparison.Ordinal);
            bool behaviorAppOk = probe.Count == 0
                || probe.Select(p => p.Role).Distinct().All(r => irA.Elements.Any(e => e.Role == r));
            var fullAudit = SolidMeshBuilder.AuditWatertight(SolidMeshBuilder.TriangulateAll(irA));
            if (sourceCallsApp && behaviorAppOk && fullAudit.IsWatertight) sp++;
            else e5.Add($"appendageDelegation sourceCall={sourceCallsApp} behaviorOk={behaviorAppOk} probe={probe.Count} wt={fullAudit.IsWatertight}");

            Record("split_materials_levels_sha", sp, 4, e5);
        }
        catch (Exception ex) { Record("split_materials_levels_sha", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        bool allPassed = passedCount == 5 && errs.Count == 0;
        double bonus = allPassed && candidateLoc > 0 && candidateLoc <= MaxLoc
            ? Math.Round(0.03 * Math.Clamp((double)(MaxLoc - candidateLoc) / MaxLoc, 0.0, 1.0), 4)
            : 0.0;
        double totalScore = allPassed
            ? Math.Round(1.0 + bonus, 4)
            : Math.Round(Math.Min(0.95, seedScores.Values.Sum() * 0.20), 4);

        string details = allPassed
            ? $"PASS({passedCount}/5 loc={candidateLoc} bonus=+{bonus:F4})"
            : $"FAIL({passedCount}/5 loc={candidateLoc}): {string.Join(" | ", errs)}";
        return (totalScore, allPassed, seedScores, details);
    }
}
