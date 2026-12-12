using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class TrussAndCanopySuite
{
    private const int MaxLoc = 260;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge,
        ExtravagantFeatureSpec? ext,
        string lowerMat = MaterialClass.Stone,
        string upperMat = MaterialClass.Brick,
        string roofMat = MaterialClass.Slate)
    {
        var prov = new ProvenanceReceipt(
            "HAER", "TEST-TC-" + id, id, "https://example.invalid/" + id, "Public Domain",
            "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "TC " + id, id, w, d, eave, ridge, w >= d ? "x" : "z", "gable",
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

        // Seed 1: Open Warren/Pratt Truss Bridge (abutments + deck + top/bottom chords + diagonal ExtrudedPoly struts + portal cross-braces)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "truss_bridge", HasOpenTrussBridge: true);
            var inp = MakeInput("warren-truss", 28.0, 7.0, 5.4, 6.2, spec, MaterialClass.Stone, MaterialClass.WroughtIron, MaterialClass.Metal);
            var els = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els, inp, 1.4, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 22) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            int diagCount = els.Count(x => x.Role == ElementRole.BridgeTruss && x.PrimitiveKind == "extruded_poly");
            if (diagCount >= 8) sp++; else e.Add($"need >=8 diagonal ExtrudedPoly truss members, got {diagCount}");

            int abutCount = els.Count(x => x.Role == ElementRole.Foundation);
            bool hasDeck = els.Any(x => x.Role == ElementRole.FloorSlab);
            if (abutCount >= 2 && hasDeck) sp++; else e.Add($"abutments={abutCount} deck={hasDeck}");

            int portalBraces = els.Count(x => x.Role == ElementRole.Beam);
            if (portalBraces >= 3) sp++; else e.Add($"need >=3 overhead portal cross-beams, got {portalBraces}");
            Record("open_truss_bridge_diagonals", sp, 4, e);
        }
        catch (Exception ex) { Record("open_truss_bridge_diagonals", 0, 4, [ex.Message]); }

        // Seed 2: Cantilevered Railroad Depot Canopy / Lodge Overhang (projecting deck/roof + diagonal ExtrudedPoly knee-brace brackets)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "railroad_depot", HasCantileverCanopy: true);
            var inp = MakeInput("depot-canopy", 24.0, 10.0, 4.8, 7.2, spec);
            var els = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 8) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");

            int brackets = els.Count(x => x.Role == ElementRole.Beam && x.PrimitiveKind == "extruded_poly");
            bool hasCanopyRoof = els.Any(x => x.Role is ElementRole.PorticoRoof or ElementRole.RoofSlope);
            if (brackets >= 4 && hasCanopyRoof && audit.BoundsMax.Z >= (float)(inp.DepthM + 2.2)) sp++;
            else e.Add($"brackets={brackets} canopyRoof={hasCanopyRoof} maxZ={audit.BoundsMax.Z:F2} (need >={inp.DepthM + 2.2:F1})");
            Record("cantilever_depot_canopy", sp, 2, e);
        }
        catch (Exception ex) { Record("cantilever_depot_canopy", 0, 2, [ex.Message]); }

        // Seed 3: Russian Orthodox Bulbous Onion Dome (drum + lower flaring cylinder rt>rb + upper narrowing cylinder + spire finial)
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "church", HasOnionDome: true, DomeMaterial: MaterialClass.CopperPatina);
            var inp = MakeInput("orthodox-onion", 14.0, 18.0, 6.2, 9.4, spec, MaterialClass.PaintedClapboard, MaterialClass.PaintedClapboard, MaterialClass.CopperPatina);
            var els = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 4) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");

            bool hasFlareBulb = els.Any(x => x.Role == ElementRole.Dome && x.PrimitiveKind == "cylinder" && x.RadiusTop > x.RadiusBottom * 1.15);
            bool hasTaperCrown = els.Any(x => x.Role == ElementRole.Dome && x.PrimitiveKind == "cylinder" && x.RadiusBottom > x.RadiusTop * 1.4);
            if (hasFlareBulb && hasTaperCrown && audit.BoundsMax.Y >= (float)(inp.RidgeHeightM + 3.5)) sp++;
            else e.Add($"onion bulb flare={hasFlareBulb} taper={hasTaperCrown} maxY={audit.BoundsMax.Y:F2} (need >={inp.RidgeHeightM + 3.5:F1})");
            Record("orthodox_onion_dome", sp, 2, e);
        }
        catch (Exception ex) { Record("orthodox_onion_dome", 0, 2, [ex.Message]); }

        // Seed 4: Combined lodge overhang + cupola onion dome
        try
        {
            var e = new List<string>(); int sp = 0;
            var spec = new ExtravagantFeatureSpec(Archetype: "civic_hall", HasCantileverCanopy: true, HasOnionDome: true);
            var inp = MakeInput("combined-tc", 18.0, 12.0, 5.6, 8.2, spec);
            var els = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && audit.NegativeVolumeSolids == 0 && els.Count >= 12) sp++;
            else e.Add($"combined wt={audit.IsWatertight} solids={els.Count}");
            Record("combined_canopy_onion", sp, 1, e);
        }
        catch (Exception ex) { Record("combined_canopy_onion", 0, 1, [ex.Message]); }

        // Seed 5: Disabled / null no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els1, MakeInput("off-1", 10, 8, 3.6, 5.4, null), 0.4, 3.6);
            var els2 = new List<MassElement>();
            TrussAndCanopyBuilder.AppendTrussAndCanopy(els2, MakeInput("off-2", 10, 8, 3.6, 5.4, new ExtravagantFeatureSpec()), 0.4, 3.6);
            if (els1.Count == 0 && els2.Count == 0) sp++; else e.Add($"expected 0 when disabled, got {els1.Count}/{els2.Count}");
            Record("disabled_noop", sp, 1, e);
        }
        catch (Exception ex) { Record("disabled_noop", 0, 1, [ex.Message]); }

        bool allPass = passedCount == 5;
        double mean = seedScores.Values.Average();
        double bonus = allPass && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        double finalScore = Math.Round(mean + Math.Max(0.0, bonus), 4);
        string details = allPass ? $"PASS 5/5 TrussAndCanopyBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs);
        return (finalScore, allPass, seedScores, details);
    }
}
