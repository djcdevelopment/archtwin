using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class AppendageMassingSuite
{
    private const int MaxLoc = 180;

    private static MassingFootprintInput MakeInput(
        string id,
        double widthM,
        double depthM,
        double eaveM,
        double ridgeM,
        bool hasPorch = false,
        bool hasPortico = false,
        WingInput? wing = null)
    {
        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "TEST-APP-" + id,
            BuildingId: id,
            SourceUrl: "https://example.invalid/" + id,
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 6.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: [id],
            CompiledAtUtc: "2026-12-12T00:00:00Z");

        return new MassingFootprintInput(
            BuildingId: id,
            Title: "Appendage Test " + id,
            Subtitle: id,
            WidthM: widthM,
            DepthM: depthM,
            EaveHeightM: eaveM,
            RidgeHeightM: ridgeM,
            RidgeAxis: "x",
            RoofForm: "gable",
            LowerWallMaterial: MaterialClass.Stone,
            UpperWallMaterial: MaterialClass.Timber,
            RoofMaterial: MaterialClass.Shingle,
            HasFoundationPlinth: false,
            HasPorch: hasPorch,
            HasPortico: hasPortico,
            ChimneySide: null,
            DormerCount: 0,
            IncludeInterior: false,
            Openings: [],
            SecondaryWing: wing,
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
        _ = paths;
        _ = candidateTargetName;

        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passedCount = 0;

        void Record(string name, int subPassed, int subTotal, List<string> seedErrs)
        {
            bool ok = subPassed == subTotal && seedErrs.Count == 0;
            double s = ok ? 1.0 : Math.Round(0.85 * subPassed / Math.Max(1, subTotal), 4);
            seedScores[name] = s;
            if (ok) passedCount++;
            else errs.Add($"{name}: {string.Join(", ", seedErrs)}");
        }

        // Seed 1: wing_east_shed
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            var wing = new WingInput("east", 5.0, 4.5, 3.6, MaterialClass.Timber, "shed");
            var inp = MakeInput("wing-east", 12.0, 8.0, 4.8, 7.6, wing: wing);
            var els = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(els, inp, 0.0, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 3) sp++;
            else e1.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            int wWalls = els.Count(e => e.Role == ElementRole.WingWall);
            int wRoofs = els.Count(e => e.Role == ElementRole.WingRoof);
            int wFloors = els.Count(e => e.Role == ElementRole.FloorSlab);
            if (wWalls >= 1 && wRoofs >= 1 && wFloors >= 1) sp++;
            else e1.Add($"roles wall={wWalls} roof={wRoofs} floor={wFloors}");

            if (audit.BoundsMax.X > (float)(inp.WidthM + 4.0)) sp++;
            else e1.Add($"maxX={audit.BoundsMax.X:F2} expect > {inp.WidthM + 4.0:F1}");

            bool matOk = wWalls > 0 && els.Where(e => e.Role == ElementRole.WingWall).All(e => e.Material == wing.WallMaterial);
            if (matOk) sp++;
            else e1.Add($"wing wall material mismatch (expect {wing.WallMaterial})");

            Record("wing_east_shed", sp, 4, e1);
        }
        catch (Exception ex) { Record("wing_east_shed", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 2: wing_north_gable
        try
        {
            var e2 = new List<string>();
            int sp = 0;
            var wing = new WingInput("north", 6.0, 4.5, 3.6, MaterialClass.Stone, "gable");
            var inp = MakeInput("wing-north", 10.0, 8.0, 4.2, 7.0, wing: wing);
            var els = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(els, inp, 0.0, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 2) sp++;
            else e2.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            if (audit.BoundsMin.Z < -4.0f) sp++;
            else e2.Add($"minZ={audit.BoundsMin.Z:F2} expect < -4.0");

            int wWalls = els.Count(e => e.Role == ElementRole.WingWall);
            int wRoofs = els.Count(e => e.Role == ElementRole.WingRoof);
            if (wWalls >= 1 && wRoofs >= 1) sp++;
            else e2.Add($"roles wall={wWalls} roof={wRoofs}");

            bool matOk = wWalls > 0 && els.Where(e => e.Role == ElementRole.WingWall).All(e => e.Material == wing.WallMaterial);
            if (matOk) sp++;
            else e2.Add($"wing wall material mismatch (expect {wing.WallMaterial})");

            Record("wing_north_gable", sp, 4, e2);
        }
        catch (Exception ex) { Record("wing_north_gable", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 3: wing_west_shed
        try
        {
            var e3 = new List<string>();
            int sp = 0;
            var wing = new WingInput("west", 4.5, 4.0, 3.4, MaterialClass.Brick, "shed");
            var inp = MakeInput("wing-west", 10.0, 8.0, 4.2, 7.0, wing: wing);
            var els = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(els, inp, 0.0, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 2) sp++;
            else e3.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            if (audit.BoundsMin.X < -4.0f) sp++;
            else e3.Add($"minX={audit.BoundsMin.X:F2} expect < -4.0");

            int wWalls = els.Count(e => e.Role == ElementRole.WingWall);
            int wRoofs = els.Count(e => e.Role == ElementRole.WingRoof);
            if (wWalls >= 1 && wRoofs >= 1) sp++;
            else e3.Add($"roles wall={wWalls} roof={wRoofs}");

            Record("wing_west_shed", sp, 3, e3);
        }
        catch (Exception ex) { Record("wing_west_shed", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 4: classical_portico
        try
        {
            var e4 = new List<string>();
            int sp = 0;
            var inp = MakeInput("portico-1", 10.0, 8.0, 4.8, 7.8, hasPortico: true);
            var els = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(els, inp, 0.4, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight) sp++;
            else e4.Add($"notWatertight({audit.Summary})");

            var frontCols = meshes
                .Where(m => m.Role == ElementRole.Column)
                .Select(BoundsOf)
                .Where(b => b.Mid.Z > (float)(inp.DepthM + 0.5))
                .ToList();
            int distinctColX = CountDistinctClusters(frontCols.Select(b => b.Mid.X), 0.4f);
            if (frontCols.Count >= 4 && distinctColX >= 4) sp++;
            else e4.Add($"frontColumns={frontCols.Count} distinctX={distinctColX} (need >=4 at Z>{inp.DepthM + 0.5:F1})");

            bool hasDeck = els.Any(e => e.Role == ElementRole.PorchDeck);
            bool hasBeam = els.Any(e => e.Role == ElementRole.Beam);
            bool hasRoof = els.Any(e => e.Role == ElementRole.PorticoRoof);
            bool hasStair = els.Any(e => e.Role == ElementRole.Stair);
            if (hasDeck && hasBeam) sp++;
            else e4.Add($"missing deck={hasDeck} beam={hasBeam}");

            if (hasRoof && hasStair) sp++;
            else e4.Add($"missing porticoRoof={hasRoof} stair={hasStair}");

            Record("classical_portico", sp, 4, e4);
        }
        catch (Exception ex) { Record("classical_portico", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 5: simple_porch_and_noop
        try
        {
            var e5 = new List<string>();
            int sp = 0;

            var porchInp = MakeInput("porch-1", 10.0, 8.0, 3.2, 5.8, hasPorch: true, hasPortico: false);
            var porchEls = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(porchEls, porchInp, 0.0, porchInp.EaveHeightM);
            var porchMeshes = porchEls.Select(SolidMeshBuilder.Triangulate).ToList();
            var porchAudit = SolidMeshBuilder.AuditWatertight(porchMeshes);

            if (porchAudit.IsWatertight) sp++;
            else e5.Add($"porchNotWatertight({porchAudit.Summary})");

            var porchCols = porchMeshes
                .Where(m => m.Role == ElementRole.Column)
                .Select(BoundsOf)
                .Where(b => b.Mid.Z > (float)(porchInp.DepthM + 0.5))
                .ToList();
            bool hasDeck = porchEls.Any(e => e.Role == ElementRole.PorchDeck);
            bool hasRoof = porchEls.Any(e => e.Role == ElementRole.PorticoRoof);
            if (hasDeck && porchCols.Count >= 2 && hasRoof) sp++;
            else e5.Add($"porch roles deck={hasDeck} colsAtFront={porchCols.Count}(>=2) roof={hasRoof}");

            var noopInp = MakeInput("noop-1", 10.0, 8.0, 3.2, 5.8, hasPorch: false, hasPortico: false, wing: null);
            var noopEls = new List<MassElement>();
            AppendageMassingBuilder.AppendWingsAndPortico(noopEls, noopInp, 0.0, noopInp.EaveHeightM);
            if (noopEls.Count == 0) sp++;
            else e5.Add($"noop emitted {noopEls.Count} elements (must be 0)");

            Record("simple_porch_and_noop", sp, 3, e5);
        }
        catch (Exception ex) { Record("simple_porch_and_noop", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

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
