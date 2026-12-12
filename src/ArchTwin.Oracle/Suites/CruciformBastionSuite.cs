using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class CruciformBastionSuite
{
    private const int MaxLoc = 280;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge,
        ExtravagantFeatureSpec? ext,
        string lowerMat = MaterialClass.Stone,
        string upperMat = MaterialClass.Stone,
        string roofMat = MaterialClass.Slate)
    {
        var prov = new ProvenanceReceipt(
            "HABS", "TEST-CB-" + id, id, "https://example.invalid/" + id, "Public Domain",
            "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "CB " + id, id, w, d, eave, ridge, w >= d ? "x" : "z", "gable",
            lowerMat, upperMat, roofMat, true, false, false, null, 0, false, [], null, prov, ext);
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) Run(
        Dictionary<string, string> paths, string? candidateTargetName, int candidateLoc)
    {
        _ = paths; _ = candidateTargetName;
        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passedCount = 0;

        void Record(string name, int sp, int tot, List<string> se)
        {
            bool ok = sp == tot && se.Count == 0;
            seedScores[name] = ok ? 1.0 : Math.Round(0.85 * sp / Math.Max(1, tot), 4);
            if (ok) passedCount++; else errs.Add($"{name}: {string.Join(", ", se)}");
        }

        // Seed 1: Cruciform church/mission (East + West transept wings + North apse + domed apse cap + crossing lantern)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "church", HasCruciformPlan: true, HasFortBastion: false);
            var inp = MakeInput("mission-cruciform", 16.0, 24.0, 7.2, 11.4, spec, MaterialClass.WarmPlaster, MaterialClass.WarmPlaster, MaterialClass.Terracotta);
            var els = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 10) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            // Transepts must extend beyond both X < -2.0 and X > w + 2.0
            if (audit.BoundsMin.X <= -2.0f && audit.BoundsMax.X >= (float)(inp.WidthM + 2.0)) sp++;
            else e.Add($"transepts must project E/W beyond main nave (minX={audit.BoundsMin.X:F2}, maxX={audit.BoundsMax.X:F2})");

            // Apse cylinder + dome extending beyond Z < -1.0
            bool hasApseCyl = els.Any(x => x.PrimitiveKind == "cylinder" && x.Center is { Length: 3 } && x.Center[2] <= 0.5);
            bool hasApseDome = els.Any(x => x.PrimitiveKind == "dome");
            if (hasApseCyl && hasApseDome && audit.BoundsMin.Z <= -1.2f) sp++;
            else e.Add($"missing polygonal apse cylinder+dome north of Z=0 (cyl={hasApseCyl}, dome={hasApseDome}, minZ={audit.BoundsMin.Z:F2})");

            bool hasTranseptRoof = els.Count(x => x.Role is ElementRole.WingRoof or ElementRole.RoofSlope) >= 2;
            if (hasTranseptRoof) sp++; else e.Add("missing pitched transept roofs");
            Record("cruciform_transept_and_apse", sp, 4, e);
        }
        catch (Exception ex) { Record("cruciform_transept_and_apse", 0, 4, [ex.Message]); }

        // Seed 2: Fortification bastions (4 corner polygonal watchtowers + crenellated merlons + arched sally port)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "fort", HasCruciformPlan: false, HasFortBastion: true);
            var inp = MakeInput("frontier-fort", 24.0, 20.0, 5.6, 7.0, spec, MaterialClass.Stone, MaterialClass.Stone, MaterialClass.Slate);
            var els = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 18) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            int cornerTowers = els.Count(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Height >= 4.0);
            if (cornerTowers >= 4) sp++; else e.Add($"need >=4 corner polygonal bastion towers, got {cornerTowers}");

            int merlons = els.Count(x => x.Role == ElementRole.Balustrade && x.PrimitiveKind == "box");
            if (merlons >= 8) sp++; else e.Add($"need >=8 crenellated parapet merlons (Role=Balustrade), got {merlons}");

            bool hasSallyPortArch = els.Any(x => x.Role == ElementRole.Arch && x.PrimitiveKind == "extruded_poly");
            if (hasSallyPortArch) sp++; else e.Add("missing arched masonry sally-port gatehouse (Role=Arch, ExtrudedPoly)");
            Record("fort_4corner_bastions_merlons", sp, 4, e);
        }
        catch (Exception ex) { Record("fort_4corner_bastions_merlons", 0, 4, [ex.Message]); }

        // Seed 3: Combined fortified mission (both Cruciform + FortBastion enabled)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "church", HasCruciformPlan: true, HasFortBastion: true);
            var inp = MakeInput("fortified-mission", 20.0, 18.0, 6.4, 9.6, spec);
            var els = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && audit.NegativeVolumeSolids == 0 && els.Count >= 26) sp++;
            else e.Add($"combined wt={audit.IsWatertight} solids={els.Count}");
            Record("combined_fortified_cruciform", sp, 1, e);
        }
        catch (Exception ex) { Record("combined_fortified_cruciform", 0, 1, [ex.Message]); }

        // Seed 4: Compact footprint clamp safety
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "fort", HasCruciformPlan: true, HasFortBastion: true);
            var inp = MakeInput("small-fort", 8.0, 7.0, 3.6, 5.2, spec);
            var els = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els, inp, 0.4, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && audit.DegenerateTriangleCount == 0) sp++; else e.Add($"small clamp audit: {audit.Summary}");
            Record("small_footprint_clamp", sp, 1, e);
        }
        catch (Exception ex) { Record("small_footprint_clamp", 0, 1, [ex.Message]); }

        // Seed 5: Disabled / null no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els1, MakeInput("off-1", 10, 8, 3.6, 5.4, null), 0.4, 3.6);
            var els2 = new List<MassElement>();
            CruciformAndBastionBuilder.AppendCruciformAndBastions(els2, MakeInput("off-2", 10, 8, 3.6, 5.4, new ExtravagantFeatureSpec()), 0.4, 3.6);
            if (els1.Count == 0 && els2.Count == 0) sp++; else e.Add($"expected 0 when disabled, got {els1.Count}/{els2.Count}");
            Record("disabled_noop", sp, 1, e);
        }
        catch (Exception ex) { Record("disabled_noop", 0, 1, [ex.Message]); }

        bool allPass = passedCount == 5;
        double mean = seedScores.Values.Average();
        double bonus = allPass && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        double finalScore = Math.Round(mean + Math.Max(0.0, bonus), 4);
        string details = allPass ? $"PASS 5/5 CruciformAndBastionBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs);
        return (finalScore, allPass, seedScores, details);
    }
}
