using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class RoofMassingSuite
{
    private const int MaxLoc = 180;

    private static MassingFootprintInput MakeInput(
        string id,
        double widthM,
        double depthM,
        double eaveM,
        double ridgeM,
        string ridgeAxis,
        string roofForm,
        string lowerMat = MaterialClass.Timber,
        string upperMat = MaterialClass.Timber,
        string roofMat = MaterialClass.Shingle,
        int dormerCount = 0)
    {
        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "TEST-ROOF-" + id,
            BuildingId: id,
            SourceUrl: "https://example.invalid/" + id,
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 5.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: [roofForm],
            CompiledAtUtc: "2026-12-12T00:00:00Z");

        return new MassingFootprintInput(
            BuildingId: id,
            Title: "Roof Test " + id,
            Subtitle: roofForm,
            WidthM: widthM,
            DepthM: depthM,
            EaveHeightM: eaveM,
            RidgeHeightM: ridgeM,
            RidgeAxis: ridgeAxis,
            RoofForm: roofForm,
            LowerWallMaterial: lowerMat,
            UpperWallMaterial: upperMat,
            RoofMaterial: roofMat,
            HasFoundationPlinth: false,
            HasPorch: false,
            HasPortico: false,
            ChimneySide: null,
            DormerCount: dormerCount,
            IncludeInterior: false,
            Openings: [],
            SecondaryWing: null,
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

    private static (float MinX, float MaxX, float MinZ, float MaxZ, int Count) BandXZ(
        IReadOnlyList<ElementMesh> meshes, float yMin, float yMax)
    {
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
        int cnt = 0;
        foreach (var m in meshes)
        {
            foreach (var v in m.Vertices)
            {
                if (v.Y >= yMin && v.Y <= yMax)
                {
                    if (v.X < minX) minX = v.X;
                    if (v.X > maxX) maxX = v.X;
                    if (v.Z < minZ) minZ = v.Z;
                    if (v.Z > maxZ) maxZ = v.Z;
                    cnt++;
                }
            }
        }
        return (minX, maxX, minZ, maxZ, cnt);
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

        // Seed 1: gable_watertight
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            var inp = MakeInput("gable-1", 12.0, 8.0, 3.2, 6.2, "x", "gable");
            var els = new List<MassElement>();
            RoofMassingBuilder.AppendRoofAndDormers(els, inp, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 2) sp++;
            else e1.Add($"watertight={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            int slopes = els.Count(e => e.Role == ElementRole.RoofSlope);
            int gables = els.Count(e => e.Role == ElementRole.GableEnd);
            if (slopes >= 1 && gables >= 2) sp++;
            else e1.Add($"roles slopes={slopes}(>=1) gables={gables}(>=2)");

            bool ridgeOk = Math.Abs(audit.BoundsMax.Y - 6.2f) <= 0.25f && audit.BoundsMin.Y >= 2.5f && audit.BoundsMin.Y <= 3.35f;
            if (ridgeOk) sp++;
            else e1.Add($"yBounds=[{audit.BoundsMin.Y:F2}..{audit.BoundsMax.Y:F2}] expect eave~3.2 ridge=6.2±0.25");

            bool spanOk = audit.BoundsMin.X <= 0.05f && audit.BoundsMax.X >= 11.95f
                && audit.BoundsMin.Z <= 0.05f && audit.BoundsMax.Z >= 7.95f;
            if (spanOk) sp++;
            else e1.Add($"xzSpan=X[{audit.BoundsMin.X:F2}..{audit.BoundsMax.X:F2}] Z[{audit.BoundsMin.Z:F2}..{audit.BoundsMax.Z:F2}]");

            var topBand = BandXZ(meshes, audit.BoundsMax.Y - 0.45f, audit.BoundsMax.Y + 0.05f);
            float baseZSpan = audit.BoundsMax.Z - audit.BoundsMin.Z;
            float topZSpan = topBand.Count > 0 ? topBand.MaxZ - topBand.MinZ : baseZSpan;
            bool pitchedOk = els.Any(e => e.PrimitiveKind is "extruded_poly" or "frustum")
                && topBand.Count > 0 && topZSpan < baseZSpan * 0.75f;
            if (pitchedOk) sp++;
            else e1.Add($"notPitched(topZSpan={topZSpan:F2} vs baseZSpan={baseZSpan:F2})");

            Record("gable_watertight", sp, 5, e1);
        }
        catch (Exception ex) { Record("gable_watertight", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 2: gambrel_two_slope
        try
        {
            var e2 = new List<string>();
            int sp = 0;
            var inp = MakeInput("gambrel-1", 24.38, 8.84, 4.6, 8.6, "x", "gambrel");
            var els = new List<MassElement>();
            RoofMassingBuilder.AppendRoofAndDormers(els, inp, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight) sp++;
            else e2.Add($"notWatertight({audit.Summary})");

            int roofOrGable = els.Count(e => e.Role is ElementRole.RoofSlope or ElementRole.GableEnd);
            if (roofOrGable >= 2) sp++;
            else e2.Add($"roofOrGable={roofOrGable}<2");

            bool hasTwoSlope = els.Any(e => e.PrimitiveKind == "extruded_poly" && e.Profile2D is { Length: >= 5 })
                || els.Count(e => e.Role == ElementRole.RoofSlope && e.PrimitiveKind == "extruded_poly") >= 4;
            if (hasTwoSlope) sp++;
            else e2.Add("missing gambrel extruded_poly (>=5pt profile or >=4 distinct extruded_poly slopes)");

            if (Math.Abs(audit.BoundsMax.Y - 8.6f) <= 0.25f) sp++;
            else e2.Add($"ridgeY={audit.BoundsMax.Y:F2} expect 8.60±0.25");

            bool spanOk = audit.BoundsMin.X <= 0.05f && audit.BoundsMax.X >= 24.33f
                && audit.BoundsMin.Z <= 0.05f && audit.BoundsMax.Z >= 8.79f;
            if (spanOk) sp++;
            else e2.Add($"footprint X[{audit.BoundsMin.X:F2}..{audit.BoundsMax.X:F2}] Z[{audit.BoundsMin.Z:F2}..{audit.BoundsMax.Z:F2}]");

            Record("gambrel_two_slope", sp, 5, e2);
        }
        catch (Exception ex) { Record("gambrel_two_slope", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 3: hip_four_slope
        try
        {
            var e3 = new List<string>();
            int sp = 0;
            var inp = MakeInput("hip-1", 14.0, 10.0, 3.6, 6.8, "x", "hip", roofMat: MaterialClass.Slate);
            var els = new List<MassElement>();
            RoofMassingBuilder.AppendRoofAndDormers(els, inp, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight) sp++;
            else e3.Add($"notWatertight({audit.Summary})");

            int gables = els.Count(e => e.Role == ElementRole.GableEnd);
            int slopes = els.Count(e => e.Role == ElementRole.RoofSlope);
            if (gables == 0 && slopes >= 1) sp++;
            else e3.Add($"gables={gables}(must be 0) slopes={slopes}(>=1)");

            bool hipShape = els.Any(e => e.PrimitiveKind == "frustum")
                || els.Count(e => e.Role == ElementRole.RoofSlope && e.PrimitiveKind != "box") >= 4;
            if (hipShape) sp++;
            else e3.Add("hip roof must use frustum or >=4 non-box sloped solids");

            bool ridgeFootprint = Math.Abs(audit.BoundsMax.Y - 6.8f) <= 0.25f
                && audit.BoundsMin.X <= 0.05f && audit.BoundsMax.X >= 13.95f
                && audit.BoundsMin.Z <= 0.05f && audit.BoundsMax.Z >= 9.95f;
            if (ridgeFootprint) sp++;
            else e3.Add($"bounds maxY={audit.BoundsMax.Y:F2} X[{audit.BoundsMin.X:F2}..{audit.BoundsMax.X:F2}] Z[{audit.BoundsMin.Z:F2}..{audit.BoundsMax.Z:F2}]");

            var baseBand = BandXZ(meshes, audit.BoundsMin.Y - 0.05f, 3.6f + 0.5f);
            var topBand = BandXZ(meshes, audit.BoundsMax.Y - 0.35f, audit.BoundsMax.Y + 0.05f);
            double baseArea = baseBand.Count > 0 ? (baseBand.MaxX - baseBand.MinX) * (baseBand.MaxZ - baseBand.MinZ) : 0.0;
            double topArea = topBand.Count > 0 ? (topBand.MaxX - topBand.MinX) * (topBand.MaxZ - topBand.MinZ) : baseArea;
            if (baseArea >= 130.0 && topBand.Count > 0 && topArea < baseArea * 0.7) sp++;
            else e3.Add($"hipTaper fail baseArea={baseArea:F1} topArea={topArea:F1}");

            Record("hip_four_slope", sp, 5, e3);
        }
        catch (Exception ex) { Record("hip_four_slope", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 4: dormers_2_and_3
        try
        {
            var e4 = new List<string>();
            int sp = 0;
            foreach (int k in new[] { 2, 3 })
            {
                var inp = MakeInput($"dormer-{k}", 12.0, 8.0, 3.2, 6.4, "x", "gable", dormerCount: k);
                var els = new List<MassElement>();
                RoofMassingBuilder.AppendRoofAndDormers(els, inp, inp.EaveHeightM);
                var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
                var audit = SolidMeshBuilder.AuditWatertight(meshes);
                var dormers = meshes.Where(m => m.Role == ElementRole.Dormer).ToList();
                var dBounds = dormers.Select(BoundsOf).ToList();
                bool yOk = dBounds.Count >= k && dBounds.All(b => b.Mid.Y > 3.1f && b.Mid.Y < 6.45f);
                int xClusters = CountDistinctClusters(dBounds.Select(b => b.Mid.X), 0.6f);
                if (audit.IsWatertight && dormers.Count >= k && yOk && xClusters >= k) sp++;
                else e4.Add($"k={k} wt={audit.IsWatertight} dormers={dormers.Count} yOk={yOk} xClusters={xClusters}");
            }
            Record("dormers_2_and_3", sp, 2, e4);
        }
        catch (Exception ex) { Record("dormers_2_and_3", 0, 2, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 5: ridge_axis_z_and_materials
        try
        {
            var e5 = new List<string>();
            int sp = 0;
            var inp = MakeInput("z-gable", 8.0, 12.0, 3.0, 5.8, "z", "gable",
                upperMat: MaterialClass.Brick, roofMat: MaterialClass.Slate);
            var els = new List<MassElement>();
            RoofMassingBuilder.AppendRoofAndDormers(els, inp, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight) sp++;
            else e5.Add($"notWatertight({audit.Summary})");

            var slopes = els.Where(e => e.Role == ElementRole.RoofSlope).ToList();
            var gables = els.Where(e => e.Role == ElementRole.GableEnd).ToList();
            if (slopes.Count >= 1 && gables.Count >= 2) sp++;
            else e5.Add($"slopes={slopes.Count} gables={gables.Count}");

            bool matOk = slopes.Count > 0 && slopes.All(s => s.Material == MaterialClass.Slate)
                && gables.Count > 0 && gables.All(g => g.Material == MaterialClass.Brick);
            if (matOk) sp++;
            else e5.Add("materials not preserved (expect RoofSlope=slate, GableEnd=brick)");

            bool boundsOk = Math.Abs(audit.BoundsMax.Y - 5.8f) <= 0.25f
                && audit.BoundsMin.X <= 0.05f && audit.BoundsMax.X >= 7.95f
                && audit.BoundsMin.Z <= 0.05f && audit.BoundsMax.Z >= 11.95f;
            if (boundsOk) sp++;
            else e5.Add($"bounds maxY={audit.BoundsMax.Y:F2} X[{audit.BoundsMin.X:F2}..{audit.BoundsMax.X:F2}] Z[{audit.BoundsMin.Z:F2}..{audit.BoundsMax.Z:F2}]");

            var topBand = BandXZ(meshes, audit.BoundsMax.Y - 0.45f, audit.BoundsMax.Y + 0.05f);
            float topXSpan = topBand.Count > 0 ? topBand.MaxX - topBand.MinX : 99f;
            float topZSpan = topBand.Count > 0 ? topBand.MaxZ - topBand.MinZ : 0f;
            if (topBand.Count > 0 && topZSpan > topXSpan && topZSpan >= 9.0f && topXSpan < 6.0f) sp++;
            else e5.Add($"ridgeAxisZ fail topXSpan={topXSpan:F2} topZSpan={topZSpan:F2}");

            Record("ridge_axis_z_and_materials", sp, 5, e5);
        }
        catch (Exception ex) { Record("ridge_axis_z_and_materials", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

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
