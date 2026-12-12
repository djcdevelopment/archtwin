using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class TowersAndIndustrySuite
{
    private const int MaxLoc = 300;

    private static MassingFootprintInput MakeInput(string id, double w, double d, double eave, double ridge, string kit, string lowerMat = MaterialClass.Timber)
    {
        var prov = new ProvenanceReceipt("HAER", "TEST-TI-" + id, id, "https://example.invalid/" + id, "Public Domain", "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(id, "TI " + id, id, w, d, eave, ridge, "x", "gable", lowerMat, lowerMat, MaterialClass.Shingle, false, false, false, null, 0, false, [], null, prov,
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

        // Seed 1: water_tower (trestle legs + banded elevated cylindrical tank + conical roof)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(els, MakeInput("wt-1", 8, 8, 12.0, 16.0, "water_tower"), 0.4, 12.0);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 14) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasElevatedTank = els.Any(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Center is { Length: 3 } && x.Center[1] >= 5.0 && x.RadiusBottom >= 1.6);
            bool hasConicalCap = els.Any(x => x.Role == ElementRole.RoofSlope && x.PrimitiveKind == "cylinder" && x.RadiusTop < x.RadiusBottom * 0.25);
            int legs = els.Count(x => x.Role is ElementRole.Column or ElementRole.BridgeTruss);
            if (hasElevatedTank && hasConicalCap && legs >= 4) sp++; else e.Add($"tank={hasElevatedTank} cap={hasConicalCap} legs={legs}");
            Rec("water_tower", sp, 2, e);
        }
        catch (Exception ex) { Rec("water_tower", 0, 2, [ex.Message]); }

        // Seed 2: fire_lookout (braced open tower + glazed top cab + catwalk + stairs)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(els, MakeInput("fl-1", 7, 7, 15.0, 18.5, "fire_lookout", MaterialClass.WroughtIron), 0.4, 15.0);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 22) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasGlassCab = els.Any(x => x.Material == MaterialClass.Glass && x.Role is ElementRole.Lantern or ElementRole.OpeningFrame);
            int braces = els.Count(x => x.Role == ElementRole.BridgeTruss);
            bool hasStairs = els.Count(x => x.Role == ElementRole.Stair) >= 3;
            if (hasGlassCab && braces >= 8 && hasStairs && audit.BoundsMax.Y >= 14.0f) sp++;
            else e.Add($"cab={hasGlassCab} braces={braces} stairs={hasStairs} maxY={audit.BoundsMax.Y:F1}");
            Rec("fire_lookout", sp, 2, e);
        }
        catch (Exception ex) { Rec("fire_lookout", 0, 2, [ex.Message]); }

        // Seed 3: windmill (tapered octagonal smock tower + boat cap + 4 angled lattice sails)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(els, MakeInput("wm-1", 9, 9, 10.0, 14.0, "windmill"), 0.4, 10.0);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 10) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasOctTower = els.Any(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Sides == 8 && x.RadiusTop < x.RadiusBottom);
            int sails = els.Count(x => x.Role == ElementRole.BridgeTruss && x.PrimitiveKind == "extruded_poly");
            if (hasOctTower && sails >= 4) sp++; else e.Add($"octTower={hasOctTower} angledSailPolys={sails} (need >=4)");
            Rec("windmill_sails", sp, 2, e);
        }
        catch (Exception ex) { Rec("windmill_sails", 0, 2, [ex.Message]); }

        // Seed 4: blast_furnace (truncated stone pyramid stack + arched casting opening + tall smokestack)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(els, MakeInput("bf-1", 12, 12, 10.5, 16.0, "blast_furnace", MaterialClass.Stone), 0.4, 10.5);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);
            if (audit.IsWatertight && els.Count >= 9) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            bool hasPyramidStack = els.Any(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "frustum" && (x.BaseMaxX - x.BaseMinX) > (x.TopMaxX - x.TopMinX) + 1.2);
            bool hasSmokestack = els.Any(x => x.Role == ElementRole.Chimney && x.PrimitiveKind == "cylinder" && x.Height >= 10.0);
            bool hasTuyereArch = els.Any(x => x.Role == ElementRole.Arch && x.PrimitiveKind == "extruded_poly");
            if (hasPyramidStack && hasSmokestack && hasTuyereArch) sp++; else e.Add($"stack={hasPyramidStack} chimney={hasSmokestack} arch={hasTuyereArch}");
            Rec("blast_furnace", sp, 2, e);
        }
        catch (Exception ex) { Rec("blast_furnace", 0, 2, [ex.Message]); }

        // Seed 5: watermill_wheel attachment + disabled no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(els, MakeInput("mw-1", 14, 10, 5.2, 7.8, "watermill_wheel"), 0.45, 5.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 10 && audit.BoundsMax.X >= 14.8f) sp++; else e.Add($"wheel wt={audit.IsWatertight} solids={els.Count} maxX={audit.BoundsMax.X:F2}");
            var elsOff = new List<MassElement>();
            TowersAndIndustryBuilder.AppendTowersAndIndustry(elsOff, MakeInput("off", 10, 8, 4.0, 6.0, ""), 0.4, 4.0);
            if (elsOff.Count == 0) sp++; else e.Add($"noop failed count={elsOff.Count}");
            Rec("watermill_wheel_and_noop", sp, 2, e);
        }
        catch (Exception ex) { Rec("watermill_wheel_and_noop", 0, 2, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 TowersAndIndustryBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
