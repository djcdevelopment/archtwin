using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class BatteredGradeSuite
{
    private const int MaxLoc = 220;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge,
        ExtravagantFeatureSpec? ext,
        string lowerMat = MaterialClass.Stone,
        string upperMat = MaterialClass.WarmPlaster,
        string roofMat = MaterialClass.Terracotta)
    {
        var prov = new ProvenanceReceipt(
            "HABS", "TEST-BAT-" + id, id, "https://example.invalid/" + id, "Public Domain",
            "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "Battered " + id, id, w, d, eave, ridge, w >= d ? "x" : "z", "flat",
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

        // Seed 1: Battered sloping frustum stone plinth flaring wider than building footprint
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "civic_hall", HasBatteredGrade: true, HasCornerButtresses: false);
            var inp = MakeInput("hillside-lodge", 20.0, 14.0, 6.2, 8.8, spec);
            var els = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 3) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            bool hasBatteredFrustum = els.Any(x =>
                x.Role == ElementRole.Foundation && x.PrimitiveKind == "frustum" &&
                (x.BaseMaxX - x.BaseMinX) > (x.TopMaxX - x.TopMinX) + 0.35 &&
                (x.BaseMaxZ - x.BaseMinZ) > (x.TopMaxZ - x.TopMinZ) + 0.35);
            if (hasBatteredFrustum) sp++; else e.Add("missing flared battered frustum foundation (base > top by >0.35m on X & Z)");

            bool hasSteppedTerrace = els.Count(x => x.Role == ElementRole.Foundation) >= 2;
            if (hasSteppedTerrace && audit.BoundsMin.X <= -0.45f && audit.BoundsMax.X >= (float)(inp.WidthM + 0.45)) sp++;
            else e.Add($"need stepped terrace & wide flare (foundations={els.Count(x => x.Role == ElementRole.Foundation)}, minX={audit.BoundsMin.X:F2}, maxX={audit.BoundsMax.X:F2})");
            Record("battered_hillside_plinth", sp, 3, e);
        }
        catch (Exception ex) { Record("battered_hillside_plinth", 0, 3, [ex.Message]); }

        // Seed 2: Mission / Pueblo corner tapered masonry buttresses (4+ battered corner frustums)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "church", HasBatteredGrade: true, HasCornerButtresses: true);
            var inp = MakeInput("mission-adobe", 18.0, 12.0, 6.5, 8.2, spec, MaterialClass.WarmPlaster, MaterialClass.WarmPlaster, MaterialClass.Terracotta);
            var els = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 6) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");

            int buttresses = els.Count(x =>
                x.PrimitiveKind == "frustum" &&
                x.Role is ElementRole.ExteriorWall or ElementRole.Foundation &&
                x.TopY >= inp.EaveHeightM * 0.65 &&
                (x.BaseMaxX - x.BaseMinX) > (x.TopMaxX - x.TopMinX) + 0.08);
            if (buttresses >= 4) sp++; else e.Add($"need >=4 tall tapered corner buttress frustums (TopY>=65% eave), got {buttresses}");
            Record("mission_corner_buttresses", sp, 2, e);
        }
        catch (Exception ex) { Record("mission_corner_buttresses", 0, 2, [ex.Message]); }

        // Seed 3: Buttresses only (without full terraced grade)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "fort", HasBatteredGrade: false, HasCornerButtresses: true);
            var inp = MakeInput("fort-buttress-only", 16.0, 14.0, 5.4, 7.0, spec, MaterialClass.Stone, MaterialClass.Stone, MaterialClass.Slate);
            var els = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 4) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");
            Record("buttresses_only_mode", sp, 1, e);
        }
        catch (Exception ex) { Record("buttresses_only_mode", 0, 1, [ex.Message]); }

        // Seed 4: Stepped entry stairs & retaining apron at South front
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "grand_estate", HasBatteredGrade: true, HasCornerButtresses: true);
            var inp = MakeInput("grand-terrace", 28.0, 18.0, 8.0, 11.2, spec, MaterialClass.Limestone, MaterialClass.Limestone, MaterialClass.Slate);
            var els = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && audit.NegativeVolumeSolids == 0) sp++; else e.Add($"wt={audit.IsWatertight}");
            bool hasSteps = els.Any(x => x.Role == ElementRole.Stair) || els.Count(x => x.Role == ElementRole.Foundation) >= 3;
            if (hasSteps) sp++; else e.Add("missing stepped entry stair or multi-course terrace");
            Record("grand_stepped_terrace", sp, 2, e);
        }
        catch (Exception ex) { Record("grand_stepped_terrace", 0, 2, [ex.Message]); }

        // Seed 5: Disabled / null no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els1, MakeInput("off-1", 10, 8, 3.6, 5.4, null), 0.4, 3.6);
            var els2 = new List<MassElement>();
            BatteredGradeBuilder.AppendBatteredGrade(els2, MakeInput("off-2", 10, 8, 3.6, 5.4, new ExtravagantFeatureSpec()), 0.4, 3.6);
            if (els1.Count == 0 && els2.Count == 0) sp++; else e.Add($"expected 0 when disabled, got {els1.Count}/{els2.Count}");
            Record("disabled_noop", sp, 1, e);
        }
        catch (Exception ex) { Record("disabled_noop", 0, 1, [ex.Message]); }

        bool allPass = passedCount == 5;
        double mean = seedScores.Values.Average();
        double bonus = allPass && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        double finalScore = Math.Round(mean + Math.Max(0.0, bonus), 4);
        string details = allPass ? $"PASS 5/5 BatteredGradeBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs);
        return (finalScore, allPass, seedScores, details);
    }
}
