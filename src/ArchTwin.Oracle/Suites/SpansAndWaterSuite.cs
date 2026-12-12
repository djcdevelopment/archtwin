using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class SpansAndWaterSuite
{
    private const int MaxLoc = 280;

    private static MassingFootprintInput MakeInput(string id, double w, double d, double eave, double ridge, string kit, string lowerMat = MaterialClass.Stone)
    {
        var prov = new ProvenanceReceipt("HAER", "TEST-SW-" + id, id, "https://example.invalid/" + id, "Public Domain", "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(id, "SW " + id, id, w, d, eave, ridge, "x", "flat", lowerMat, MaterialClass.Stone, MaterialClass.Slate, false, false, false, null, 0, false, [], null, prov,
            new ExtravagantFeatureSpec(Archetype: kit, WorldKitKind: kit, HasWarmInteriorLighting: false));
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) Run(
        Dictionary<string, string> paths, string? candidateTargetName, int candidateLoc)
    {
        _ = paths; _ = candidateTargetName;
        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passed = 0;

        void Rec(string name, int sp, int tot, List<string> se)
        {
            bool ok = sp == tot && se.Count == 0;
            seedScores[name] = ok ? 1.0 : Math.Round(0.85 * sp / Math.Max(1, tot), 4);
            if (ok) passed++; else errs.Add($"{name}: {string.Join(", ", se)}");
        }

        // Seed 1: stone_arch_viaduct
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            SpansAndWaterBuilder.AppendSpansAndWater(els, MakeInput("viaduct-1", 32, 8, 8.0, 9.0, "stone_arch_viaduct"), 0.5, 8.0);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 14) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int arches = els.Count(x => x.Role == ElementRole.Arch && x.PrimitiveKind == "extruded_poly" && (x.Profile2D?.Length ?? 0) >= 7);
            if (arches >= 3) sp++; else e.Add($"need >=3 semicircular ExtrudedPoly masonry arches, got {arches}");
            int piers = els.Count(x => x.Role == ElementRole.Foundation);
            bool hasDeck = els.Any(x => x.Role == ElementRole.FloorSlab);
            int parapets = els.Count(x => x.Role == ElementRole.Balustrade);
            if (piers >= 4 && hasDeck && parapets >= 2) sp++; else e.Add($"piers={piers} deck={hasDeck} parapets={parapets}");
            Rec("stone_arch_viaduct", sp, 3, e);
        }
        catch (Exception ex) { Rec("stone_arch_viaduct", 0, 3, [ex.Message]); }

        // Seed 2: suspension_bridge
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            SpansAndWaterBuilder.AppendSpansAndWater(els, MakeInput("susp-1", 36, 8, 6.0, 14.0, "suspension_bridge"), 2.0, 6.0);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 26) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int towerLegs = els.Count(x => x.Role == ElementRole.Tower);
            if (towerLegs >= 4 && audit.BoundsMax.Y >= 12.0f) sp++; else e.Add($"towers={towerLegs} maxY={audit.BoundsMax.Y:F1} (need >=4 legs, maxY>=12)");
            int cables = els.Count(x => x.Role == ElementRole.BridgeTruss && x.PrimitiveKind == "extruded_poly");
            int suspenders = els.Count(x => x.Role == ElementRole.Column);
            if (cables >= 8 && suspenders >= 8) sp++; else e.Add($"need >=8 catenary cable segments & >=8 suspenders, got cables={cables} susp={suspenders}");
            Rec("suspension_bridge", sp, 3, e);
        }
        catch (Exception ex) { Rec("suspension_bridge", 0, 3, [ex.Message]); }

        // Seed 3: dam_and_lock
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            SpansAndWaterBuilder.AppendSpansAndWater(els, MakeInput("dam-1", 28, 12, 7.5, 9.0, "dam_and_lock", MaterialClass.Concrete), 0.5, 7.5);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 10) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasSpillway = els.Any(x => x.PrimitiveKind == "frustum" && (x.BaseMaxZ - x.BaseMinZ) > (x.TopMaxZ - x.TopMinZ) + 0.8);
            bool hasMiterGates = els.Count(x => x.PrimitiveKind == "box" && Math.Abs(x.YawDeg) >= 12.0) >= 2;
            if (hasSpillway && hasMiterGates) sp++; else e.Add($"spillwayFrustum={hasSpillway} miterLockGates={hasMiterGates}");
            Rec("dam_and_lock", sp, 2, e);
        }
        catch (Exception ex) { Rec("dam_and_lock", 0, 2, [ex.Message]); }

        // Seed 4: compact aqueduct clamp safety
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            SpansAndWaterBuilder.AppendSpansAndWater(els, MakeInput("aq-small", 14, 5, 5.5, 6.5, "stone_arch_viaduct"), 0.4, 5.5);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && audit.DegenerateTriangleCount == 0 && els.Count >= 10) sp++; else e.Add(audit.Summary);
            Rec("compact_aqueduct_clamp", sp, 1, e);
        }
        catch (Exception ex) { Rec("compact_aqueduct_clamp", 0, 1, [ex.Message]); }

        // Seed 5: disabled / unrelated WorldKitKind no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            SpansAndWaterBuilder.AppendSpansAndWater(els, MakeInput("off", 12, 8, 4.0, 6.0, ""), 0.4, 4.0);
            if (els.Count == 0) sp++; else e.Add($"expected 0, got {els.Count}");
            Rec("disabled_noop", sp, 1, e);
        }
        catch (Exception ex) { Rec("disabled_noop", 0, 1, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 SpansAndWaterBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
