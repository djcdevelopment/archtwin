using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class HeavyInfraAndDefenseSuite
{
    private const int MaxLoc = 340;

    private static MassingFootprintInput MakeInput(string id, double w, double d, double eave, double ridge, string kit, string lowerMat = MaterialClass.Stone)
    {
        var prov = new ProvenanceReceipt("HAER", "TEST-HI-" + id, id, "https://example.invalid/" + id, "Public Domain", "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(id, "HI " + id, id, w, d, eave, ridge, "x", "flat", lowerMat, lowerMat, MaterialClass.Metal, false, false, false, null, 0, false, [], null, prov,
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

        // Seed 1: timber_trestle (battered bents + diagonal bracing + crossties + twin steel rails)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els, MakeInput("tr-1", 32, 5.2, 10.5, 11.8, "timber_trestle", MaterialClass.Timber), 0.5, 10.5);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 40) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int frustums = els.Count(x => x.PrimitiveKind == "frustum");
            int diagonals = els.Count(x => x.Role == ElementRole.BridgeTruss && x.PrimitiveKind == "extruded_poly");
            int rails = els.Count(x => x.Role == ElementRole.BridgeTruss && x.Material == MaterialClass.WroughtIron);
            if (frustums >= 10 && diagonals >= 8 && rails >= 2 && audit.BoundsMax.Y >= 10.5f) sp++; else e.Add($"frustums={frustums} diags={diagonals} rails={rails} maxY={audit.BoundsMax.Y:F1}");
            Rec("timber_trestle", sp, 2, e);
        }
        catch (Exception ex) { Rec("timber_trestle", 0, 2, [ex.Message]); }

        // Seed 2: railroad_roundhouse (curved stall arc + circular turntable pit + rotating steel bridge + smokejacks)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els, MakeInput("rh-1", 30, 24, 6.2, 9.0, "railroad_roundhouse", MaterialClass.Brick), 0.5, 6.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 45) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int stacks = els.Count(x => x.Role == ElementRole.Chimney && x.PrimitiveKind == "cylinder");
            int wedges = els.Count(x => x.PrimitiveKind == "extruded_poly" && x.ExtrudeAxis == "y");
            bool hasTurntable = els.Any(x => x.Role == ElementRole.FloorSlab && Math.Abs(x.YawDeg) > 5.0);
            if (stacks >= 5 && wedges >= 12 && hasTurntable) sp++; else e.Add($"stacks={stacks} wedges={wedges} tt={hasTurntable}");
            Rec("railroad_roundhouse", sp, 2, e);
        }
        catch (Exception ex) { Rec("railroad_roundhouse", 0, 2, [ex.Message]); }

        // Seed 3: drawbridge (river piers + counterweight + raised angled bascule truss leaf)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els, MakeInput("db-1", 34, 7.6, 5.2, 16.5, "drawbridge", MaterialClass.Concrete), 0.5, 5.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 26) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int trussPolys = els.Count(x => x.Role == ElementRole.BridgeTruss && x.PrimitiveKind == "extruded_poly");
            bool hasLiftedLeaf = els.Any(x => x.Role == ElementRole.FloorSlab && x.PrimitiveKind == "extruded_poly") && audit.BoundsMax.Y >= 13.0f;
            if (trussPolys >= 12 && hasLiftedLeaf) sp++; else e.Add($"trussPolys={trussPolys} lifted={hasLiftedLeaf} maxY={audit.BoundsMax.Y:F1}");
            Rec("drawbridge", sp, 2, e);
        }
        catch (Exception ex) { Rec("drawbridge", 0, 2, [ex.Message]); }

        // Seed 4: star_fort (5 projecting bastion salients + bartizan turrets + iron cannons + courtyard magazine)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els, MakeInput("sf-1", 32, 32, 6.2, 9.5, "star_fort", MaterialClass.Stone), 0.5, 6.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 26) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");
            int bastions = els.Count(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "extruded_poly" && (x.Profile2D?.Length ?? 0) >= 5);
            int turrets = els.Count(x => x.Role == ElementRole.Dome && x.PrimitiveKind == "dome");
            int cannons = els.Count(x => x.Role == ElementRole.BridgeTruss && x.Material == MaterialClass.WroughtIron);
            if (bastions >= 5 && turrets >= 5 && cannons >= 5) sp++; else e.Add($"bastions={bastions} turrets={turrets} cannons={cannons}");
            Rec("star_fort", sp, 2, e);
        }
        catch (Exception ex) { Rec("star_fort", 0, 2, [ex.Message]); }

        // Seed 5: mine_headframe + radar_observatory + disabled no-op
        try
        {
            var e = new List<string>(); int sp = 0;
            var els1 = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els1, MakeInput("mh-1", 24, 12, 16.5, 20.5, "mine_headframe", MaterialClass.WroughtIron), 0.5, 16.5);
            var a1 = SolidMeshBuilder.AuditWatertight(els1.Select(SolidMeshBuilder.Triangulate).ToList());
            bool hasSheaveAndBackstay = els1.Any(x => x.PrimitiveKind == "extruded_poly" && (x.Profile2D?.Length ?? 0) >= 10)
                && els1.Count(x => x.PrimitiveKind == "frustum") >= 4 && a1.BoundsMax.Y >= 18.0f;
            if (a1.IsWatertight && hasSheaveAndBackstay) sp++; else e.Add($"headframe wt={a1.IsWatertight} sheave={hasSheaveAndBackstay} maxY={a1.BoundsMax.Y:F1}");

            var els2 = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(els2, MakeInput("ro-1", 26, 16, 10.5, 20.0, "radar_observatory", MaterialClass.Concrete), 0.5, 10.5);
            var a2 = SolidMeshBuilder.AuditWatertight(els2.Select(SolidMeshBuilder.Triangulate).ToList());
            bool hasDomeAndGantry = els2.Count(x => x.PrimitiveKind == "dome") >= 2 && els2.Count(x => x.Role == ElementRole.BridgeTruss) >= 7 && a2.BoundsMax.Y >= 17.0f;
            if (a2.IsWatertight && hasDomeAndGantry) sp++; else e.Add($"radar wt={a2.IsWatertight} domeGantry={hasDomeAndGantry} maxY={a2.BoundsMax.Y:F1}");

            var elsOff = new List<MassElement>();
            HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(elsOff, MakeInput("off", 10, 8, 4.0, 6.0, ""), 0.4, 4.0);
            if (elsOff.Count == 0) sp++; else e.Add($"noop failed count={elsOff.Count}");
            Rec("headframe_radar_and_noop", sp, 3, e);
        }
        catch (Exception ex) { Rec("headframe_radar_and_noop", 0, 3, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 HeavyInfraAndDefenseBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
