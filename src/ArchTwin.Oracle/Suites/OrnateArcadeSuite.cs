using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class OrnateArcadeSuite
{
    private const int MaxLoc = 260;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge,
        ExtravagantFeatureSpec? ext,
        string lowerMat = MaterialClass.Limestone,
        string upperMat = MaterialClass.Limestone,
        string roofMat = MaterialClass.Slate)
    {
        var prov = new ProvenanceReceipt(
            "HABS", "TEST-ARC-" + id, id, "https://example.invalid/" + id, "Public Domain",
            "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "Arcade " + id, id, w, d, eave, ridge, w >= d ? "x" : "z", "hip",
            lowerMat, upperMat, roofMat, true, false, false, null, 0, false, [], null, prov, ext);
    }

    private static (Vector3 Min, Vector3 Max) BoundsOf(IReadOnlyList<ElementMesh> meshes)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var m in meshes)
            foreach (var v in m.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        return (min, max);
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

        // Seed 1: 5-bay civic arched colonnade (columns + true ExtrudedPoly arches + entablature + roof)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "civic_hall", HasOrnateArcade: true, ArcadeBays: 5, IsDoubleTierArcade: false);
            var inp = MakeInput("civic-arcade-5", 22.0, 14.0, 7.2, 10.0, spec);
            var els = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 12) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            int colCount = els.Count(x => x.Role == ElementRole.Column && x.PrimitiveKind == "cylinder");
            if (colCount >= 6) sp++; else e.Add($"need >=6 cylinder columns for 5 bays, got {colCount}");

            int archCount = els.Count(x => x.Role == ElementRole.Arch && x.PrimitiveKind == "extruded_poly" && (x.Profile2D?.Length ?? 0) >= 7);
            if (archCount >= 5) sp++; else e.Add($"need >=5 curved ExtrudedPoly arches (>=7 profile pts), got {archCount}");

            var (minB, maxB) = BoundsOf(meshes);
            if (maxB.Z >= (float)(inp.DepthM + 1.8) && minB.X <= 1.0f && maxB.X >= (float)(inp.WidthM - 1.0)) sp++;
            else e.Add($"arcade must project south beyond d={inp.DepthM} and span facade width (minX={minB.X:F2}, maxX={maxB.X:F2}, maxZ={maxB.Z:F2})");
            Record("civic_5bay_arched_colonnade", sp, 4, e);
        }
        catch (Exception ex) { Record("civic_5bay_arched_colonnade", 0, 4, [ex.Message]); }

        // Seed 2: Double-tier Southern veranda with upper gallery deck, 2nd-story columns & balustrades
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "grand_estate", HasOrnateArcade: true, ArcadeBays: 6, IsDoubleTierArcade: true);
            var inp = MakeInput("double-veranda-6", 24.0, 16.0, 7.6, 10.6, spec, MaterialClass.Brick, MaterialClass.PaintedClapboard, MaterialClass.Metal);
            var els = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 22) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");

            int l1Cols = els.Count(x => x.Role == ElementRole.Column && x.StoryIndex == 1);
            int l2Cols = els.Count(x => x.Role == ElementRole.Column && x.StoryIndex >= 2);
            if (l1Cols >= 7 && l2Cols >= 7) sp++; else e.Add($"need 2 tiers of >=7 columns each, got l1={l1Cols} l2={l2Cols}");

            int balCount = els.Count(x => x.Role == ElementRole.Balustrade);
            bool hasUpperDeck = els.Any(x => x.Role == ElementRole.PorchDeck && x.StoryIndex >= 2);
            if (balCount >= 4 && hasUpperDeck) sp++; else e.Add($"balustrades={balCount} upperDeck={hasUpperDeck}");

            var (_, maxB) = BoundsOf(meshes);
            if (maxB.Y >= (float)(inp.EaveHeightM - 0.2)) sp++; else e.Add($"double-tier maxY={maxB.Y:F2} < eave {inp.EaveHeightM:F2}");
            Record("double_tier_veranda_balustrade", sp, 4, e);
        }
        catch (Exception ex) { Record("double_tier_veranda_balustrade", 0, 4, [ex.Message]); }

        // Seed 3: Compact 3-bay storefront / mission loggia
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "railroad_depot", HasOrnateArcade: true, ArcadeBays: 3, IsDoubleTierArcade: false);
            var inp = MakeInput("depot-arcade-3", 12.0, 8.0, 4.0, 6.2, spec, MaterialClass.Brick, MaterialClass.Brick, MaterialClass.Terracotta);
            var els = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els, inp, 0.35, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 9) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");
            bool hasArches = els.Count(x => x.Role == ElementRole.Arch) >= 3;
            bool hasRoof = els.Any(x => x.Role is ElementRole.PorticoRoof or ElementRole.RoofSlope);
            if (hasArches && hasRoof) sp++; else e.Add($"arches={hasArches} roof={hasRoof}");
            Record("compact_3bay_loggia", sp, 2, e);
        }
        catch (Exception ex) { Record("compact_3bay_loggia", 0, 2, [ex.Message]); }

        // Seed 4: Wide 8-bay municipal market hall (clamp & spacing sanity)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "civic_hall", HasOrnateArcade: true, ArcadeBays: 12, IsDoubleTierArcade: true);
            var inp = MakeInput("market-wide", 36.0, 18.0, 8.4, 11.5, spec);
            var els = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && audit.NegativeVolumeSolids == 0 && audit.DegenerateTriangleCount == 0) sp++;
            else e.Add($"audit failed: {audit.Summary}");
            if (els.Count(x => x.Role == ElementRole.Arch) is >= 5 and <= 10) sp++;
            else e.Add($"expected clamped 5..10 bays for wide facade, got {els.Count(x => x.Role == ElementRole.Arch)} arches");
            Record("wide_market_arcade_clamp", sp, 2, e);
        }
        catch (Exception ex) { Record("wide_market_arcade_clamp", 0, 2, [ex.Message]); }

        // Seed 5: Disabled / null no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els1, MakeInput("off-1", 10, 8, 3.6, 5.4, null), 0.4, 3.6);
            var els2 = new List<MassElement>();
            OrnateArcadeBuilder.AppendOrnateArcade(els2, MakeInput("off-2", 10, 8, 3.6, 5.4, new ExtravagantFeatureSpec(HasOrnateArcade: false)), 0.4, 3.6);
            if (els1.Count == 0 && els2.Count == 0) sp++; else e.Add($"expected 0 elements when disabled, got {els1.Count}/{els2.Count}");
            Record("disabled_noop", sp, 1, e);
        }
        catch (Exception ex) { Record("disabled_noop", 0, 1, [ex.Message]); }

        bool allPass = passedCount == 5;
        double mean = seedScores.Values.Average();
        double bonus = allPass && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        double finalScore = Math.Round(mean + Math.Max(0.0, bonus), 4);
        string details = allPass ? $"PASS 5/5 OrnateArcadeBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs);
        return (finalScore, allPass, seedScores, details);
    }
}
