using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class LighthouseStationSuite
{
    private const int MaxLoc = 260;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge, double towerH,
        string lowerMat = MaterialClass.Brick, string upperMat = MaterialClass.PaintedClapboard,
        string roofMat = MaterialClass.Slate, string domeMat = MaterialClass.WroughtIron,
        string arch = "lighthouse", string worldKit = "")
    {
        var prov = new ProvenanceReceipt("HABS", "TEST-LH-" + id, id, "https://example.invalid/" + id,
            "Public Domain", "Sheet 1", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "LH " + id, id, w, d, eave, ridge, "x", "gable",
            lowerMat, upperMat, roofMat, true, false, false, null, 0, false, [], null, prov,
            new ExtravagantFeatureSpec(
                Archetype: arch, HasTower: arch == "lighthouse", TowerRadiusM: 2.6, TowerHeightM: towerH,
                TowerSides: 16, TowerPosition: "center", HasDome: arch == "lighthouse",
                DomeRadiusM: 1.7, DomeHeightM: 1.8, DomeMaterial: domeMat,
                HasWarmInteriorLighting: true, WorldKitKind: worldKit));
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

        // Seed 1: Bodie Island tall tapered lighthouse + gallery + glazed lantern + offset keeper cottage
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(els, MakeInput("nc0497", 18.0, 11.0, 5.0, 7.6, 26.0), 0.45, 5.0);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 24) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            var shaft = els.FirstOrDefault(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Height >= 18.0);
            bool goodTaper = shaft is not null && shaft.Sides >= 12 && shaft.RadiusBottom >= 1.5 && (shaft.RadiusTop / shaft.RadiusBottom) <= 0.70;
            bool hasGallery = els.Count(x => x.Role == ElementRole.Balustrade) >= 6;
            bool hasLantern = els.Any(x => x.Role == ElementRole.Lantern && x.Material == MaterialClass.Glass);
            bool hasCap = els.Any(x => x.Role == ElementRole.Dome && x.Material == MaterialClass.WroughtIron);
            if (goodTaper && hasGallery && hasLantern && hasCap && audit.BoundsMax.Y >= 24.0f) sp++;
            else e.Add($"taper={goodTaper} gal={hasGallery} lantern={hasLantern} cap={hasCap} maxY={audit.BoundsMax.Y:F1}");

            bool hasCottageRoof = els.Any(x => (x.Role is ElementRole.WingRoof or ElementRole.RoofSlope) && x.PrimitiveKind == "extruded_poly");
            bool hasCottageWalls = els.Count(x => x.Role is ElementRole.WingWall or ElementRole.ExteriorWall) >= 3;
            bool hasCottageWins = els.Count(x => x.Role == ElementRole.OpeningFrame && x.Material == MaterialClass.Glass) >= 2;
            if (hasCottageRoof && hasCottageWalls && hasCottageWins) sp++;
            else e.Add($"cottage roof={hasCottageRoof} walls={hasCottageWalls} wins={hasCottageWins}");
            Rec("bodie_island_station", sp, 3, e);
        }
        catch (Exception ex) { Rec("bodie_island_station", 0, 3, [ex.Message]); }

        // Seed 2: Grosse Point material fidelity (stone shaft, terracotta roof/dome, warm glow)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(els,
                MakeInput("il0901", 16.0, 10.5, 5.2, 8.0, 22.0, MaterialClass.Stone, MaterialClass.Brick, MaterialClass.Terracotta, MaterialClass.Terracotta),
                0.45, 5.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 22) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");
            bool stoneShaft = els.Any(x => x.Role == ElementRole.Tower && x.Material == MaterialClass.Stone && x.Height >= 16.0);
            bool redDome = els.Any(x => x.Role == ElementRole.Dome && x.Material == MaterialClass.Terracotta);
            bool redRoof = els.Any(x => (x.Role is ElementRole.WingRoof or ElementRole.RoofSlope) && x.Material == MaterialClass.Terracotta);
            bool hasGlow = els.Any(x => x.Role == ElementRole.InteriorLight);
            if (stoneShaft && redDome && redRoof && hasGlow) sp++;
            else e.Add($"stoneShaft={stoneShaft} redDome={redDome} redRoof={redRoof} glow={hasGlow}");
            Rec("grosse_point_materials", sp, 2, e);
        }
        catch (Exception ex) { Rec("grosse_point_materials", 0, 2, [ex.Message]); }

        // Seed 3: Standalone compact harbor lighthouse (Cedar Point / Boca Chita: w < 11 -> centered tower, no bloated cottage)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(els,
                MakeInput("ma0894", 8.5, 8.5, 4.4, 6.2, 18.5, MaterialClass.Stone, MaterialClass.Stone, MaterialClass.Slate, MaterialClass.CopperPatina),
                0.45, 4.4);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            var shaft = els.FirstOrDefault(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Height >= 14.0);
            bool centered = shaft is not null && shaft.Center is not null && Math.Abs(shaft.Center[0] - 4.25) <= 0.8;
            bool hasPlinth = els.Any(x => x.Role == ElementRole.Foundation);
            if (audit.IsWatertight && centered && hasPlinth && audit.BoundsMax.Y >= 19.0f) sp++;
            else e.Add($"wt={audit.IsWatertight} centered={centered} plinth={hasPlinth} maxY={audit.BoundsMax.Y:F1}");
            Rec("compact_harbor_tower", sp, 1, e);
        }
        catch (Exception ex) { Rec("compact_harbor_tower", 0, 1, [ex.Message]); }

        // Seed 4: Block Island brick station + chimney + oil-house breezeway
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(els,
                MakeInput("ri0392", 14.5, 10.0, 4.8, 7.4, 20.0, MaterialClass.Brick, MaterialClass.Brick, MaterialClass.Slate, MaterialClass.WroughtIron),
                0.45, 4.8);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            bool hasChimney = els.Any(x => x.Role == ElementRole.Chimney);
            bool hasEntry = els.Any(x => x.Role is ElementRole.PorchDeck or ElementRole.PorticoRoof or ElementRole.WingWall);
            if (audit.IsWatertight && audit.TotalVolumeM3 > 50.0 && hasChimney && hasEntry) sp++;
            else e.Add($"wt={audit.IsWatertight} vol={audit.TotalVolumeM3:F1} chim={hasChimney} entry={hasEntry}");
            Rec("block_island_station", sp, 1, e);
        }
        catch (Exception ex) { Rec("block_island_station", 0, 1, [ex.Message]); }

        // Seed 5: Fail-closed no-op on non-lighthouse archetypes & standalone world kits
        try
        {
            var e = new List<string>(); int sp = 0;
            var e1 = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(e1, MakeInput("c1", 16, 10, 5, 8, 12, arch: "church"), 0.45, 5.0);
            var e2 = new List<MassElement>();
            LighthouseSilhouetteBuilder.AppendLighthouseStation(e2, MakeInput("w1", 20, 20, 6, 8, 12, arch: "lighthouse", worldKit: "star_fort"), 0.45, 6.0);
            if (e1.Count == 0 && e2.Count == 0) sp++; else e.Add($"noop failed c1={e1.Count} w1={e2.Count}");
            Rec("non_lighthouse_noop", sp, 1, e);
        }
        catch (Exception ex) { Rec("non_lighthouse_noop", 0, 1, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 LighthouseSilhouetteBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
