using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class LandmarksAndPropsSuite
{
    private const int MaxLoc = 320;

    private static MassingFootprintInput MakeInput(string id, double w, double d, double eave, double ridge, string kit, string lowerMat = MaterialClass.Limestone)
    {
        var prov = new ProvenanceReceipt("HABS", "TEST-LP-" + id, id, "https://example.invalid/" + id, "Public Domain", "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(id, "LP " + id, id, w, d, eave, ridge, "x", "flat", lowerMat, lowerMat, MaterialClass.CopperPatina, false, false, false, null, 0, false, [], null, prov,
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

        // Seed 1: obelisk + triumphal_arch
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els1, MakeInput("ob-1", 8, 8, 22.0, 26.0, "obelisk"), 0.5, 22.0);
            var a1 = SolidMeshBuilder.AuditWatertight(els1.Select(SolidMeshBuilder.Triangulate).ToList());
            bool hasShaftAndCap = els1.Count(x => x.PrimitiveKind == "frustum") >= 2 && a1.BoundsMax.Y >= 20.0f;
            if (a1.IsWatertight && hasShaftAndCap) sp++; else e.Add($"obelisk wt={a1.IsWatertight} frustums={els1.Count(x => x.PrimitiveKind == "frustum")} maxY={a1.BoundsMax.Y:F1}");

            var els2 = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els2, MakeInput("arch-1", 14, 5, 10.0, 12.0, "triumphal_arch"), 0.5, 10.0);
            var a2 = SolidMeshBuilder.AuditWatertight(els2.Select(SolidMeshBuilder.Triangulate).ToList());
            bool hasGrandArch = els2.Any(x => x.Role == ElementRole.Arch && x.PrimitiveKind == "extruded_poly" && (x.Profile2D?.Length ?? 0) >= 7);
            if (a2.IsWatertight && hasGrandArch && els2.Count >= 6) sp++; else e.Add($"triumphal wt={a2.IsWatertight} arch={hasGrandArch} solids={els2.Count}");
            Rec("obelisk_and_triumphal_arch", sp, 2, e);
        }
        catch (Exception ex) { Rec("obelisk_and_triumphal_arch", 0, 2, [ex.Message]); }

        // Seed 2: gazebo_pavilion (octagonal raised deck + 8 columns + balustrades + tiered octagonal roof)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els, MakeInput("gaz-1", 8, 8, 4.2, 7.2, "gazebo_pavilion", MaterialClass.PaintedClapboard), 0.6, 4.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 18) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int cols = els.Count(x => x.Role == ElementRole.Column && x.PrimitiveKind == "cylinder");
            int bals = els.Count(x => x.Role == ElementRole.Balustrade);
            bool hasOctRoof = els.Any(x => x.Role == ElementRole.RoofSlope && x.PrimitiveKind == "cylinder" && x.Sides == 8);
            if (cols >= 8 && bals >= 6 && hasOctRoof) sp++; else e.Add($"cols={cols} bals={bals} octRoof={hasOctRoof}");
            Rec("gazebo_pavilion", sp, 2, e);
        }
        catch (Exception ex) { Rec("gazebo_pavilion", 0, 2, [ex.Message]); }

        // Seed 3: pueblo_terraces (3-tier stepped adobe ziggurat + protruding viga poles + circular stone kiva)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els, MakeInput("pueb-1", 22, 16, 8.5, 9.5, "pueblo_terraces", MaterialClass.WarmPlaster), 0.4, 8.5);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 18) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int tiers = els.Count(x => x.Role == ElementRole.ExteriorWall && x.StoryIndex >= 1);
            int vigas = els.Count(x => x.Role == ElementRole.Beam);
            bool hasKiva = els.Any(x => x.PrimitiveKind == "cylinder" && x.RadiusBottom >= 1.5);
            if (tiers >= 3 && vigas >= 8 && hasKiva) sp++; else e.Add($"tiers={tiers} vigas={vigas} kiva={hasKiva}");
            Rec("pueblo_terraces", sp, 2, e);
        }
        catch (Exception ex) { Rec("pueblo_terraces", 0, 2, [ex.Message]); }

        // Seed 4: historic_ship (pointed extruded_poly hull + 3 masts + yardarms + dry-dock blocks)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els, MakeInput("ship-1", 32, 8, 5.0, 22.0, "historic_ship", MaterialClass.Timber), 0.5, 5.0);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 14) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasPointedHull = els.Any(x => x.PrimitiveKind == "extruded_poly" && x.ExtrudeAxis == "y" && (x.Profile2D?.Length ?? 0) >= 6);
            int masts = els.Count(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Height >= 10.0);
            if (hasPointedHull && masts >= 3 && audit.BoundsMax.Y >= 16.0f) sp++; else e.Add($"hull={hasPointedHull} masts={masts} maxY={audit.BoundsMax.Y:F1}");
            Rec("historic_ship", sp, 2, e);
        }
        catch (Exception ex) { Rec("historic_ship", 0, 2, [ex.Message]); }

        // Seed 5: timber_pier + disabled no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(els, MakeInput("pier-1", 26, 9, 3.6, 5.2, "timber_pier", MaterialClass.Timber), 1.8, 3.6);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            int pilings = els.Count(x => x.Role == ElementRole.Column && x.PrimitiveKind == "cylinder");
            bool hasDeck = els.Any(x => x.Role == ElementRole.FloorSlab);
            if (audit.IsWatertight && pilings >= 10 && hasDeck) sp++; else e.Add($"pier wt={audit.IsWatertight} pilings={pilings} deck={hasDeck}");
            var elsOff = new List<MassElement>();
            LandmarksAndPropsBuilder.AppendLandmarksAndProps(elsOff, MakeInput("off", 10, 8, 4.0, 6.0, ""), 0.4, 4.0);
            if (elsOff.Count == 0) sp++; else e.Add($"noop failed count={elsOff.Count}");
            Rec("timber_pier_and_noop", sp, 2, e);
        }
        catch (Exception ex) { Rec("timber_pier_and_noop", 0, 2, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 LandmarksAndPropsBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
