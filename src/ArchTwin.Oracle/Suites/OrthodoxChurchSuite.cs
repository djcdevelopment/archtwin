using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class OrthodoxChurchSuite
{
    private const int MaxLoc = 260;

    private static MassingFootprintInput MakeInput(
        string id, double w, double d, double eave, double ridge,
        string lowerMat = MaterialClass.PaintedClapboard, string roofMat = MaterialClass.CopperPatina,
        string domeMat = MaterialClass.CopperPatina, bool hasOnionDome = true,
        string arch = "church", string worldKit = "")
    {
        var prov = new ProvenanceReceipt("HABS", "TEST-OC-" + id, id, "https://example.invalid/" + id,
            "Public Domain", "Sheet 5", 4.0, 25.0, "SOLVED", "parametric", [id], "2026-12-12T00:00:00Z");
        return new MassingFootprintInput(
            id, "OC " + id, id, w, d, eave, ridge, "x", "gable",
            lowerMat, lowerMat, roofMat, true, false, false, null, 0, false, [], null, prov,
            new ExtravagantFeatureSpec(
                Archetype: arch, HasOnionDome: hasOnionDome, DomeMaterial: domeMat,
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

        // Seed 1: St. George Pribilof (elongated gable nave + front-offset bell tower + octagonal tambour + bulbous onion dome + east apse)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(els, MakeInput("ak0257", 18.0, 10.0, 4.2, 7.2), 0.45, 4.2);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 28) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            var gableRoof = els.FirstOrDefault(x => x.Role == ElementRole.RoofSlope && x.PrimitiveKind == "extruded_poly" && x.ExtrudeAxis == "x");
            bool elongatedNave = gableRoof is not null && (gableRoof.ExtrudeMax - gableRoof.ExtrudeMin) >= 8.5;
            bool hasOctDrum = els.Any(x => x.Role == ElementRole.Tower && x.PrimitiveKind == "cylinder" && x.Sides == 8);
            bool hasOnionDome = els.Any(x => x.Role == ElementRole.Dome && x.Material == MaterialClass.CopperPatina);
            if (elongatedNave && hasOctDrum && hasOnionDome && audit.BoundsMax.Y >= 12.0f) sp++;
            else e.Add($"nave={elongatedNave} octDrum={hasOctDrum} dome={hasOnionDome} maxY={audit.BoundsMax.Y:F1}");

            double midX = gableRoof is not null ? (gableRoof.ExtrudeMin + gableRoof.ExtrudeMax) * 0.5 : 9.0;
            bool hasOffsetBellTower = els.Any(x => (x.Role is ElementRole.Tower or ElementRole.Cupola) && x.Center is not null && Math.Abs(x.Center[0] - midX) >= 3.2);
            bool hasApse = els.Any(x => (x.Role is ElementRole.WingWall or ElementRole.ExteriorWall or ElementRole.RoofSlope)
                && ((x.Center is not null && x.Center[0] > midX + 3.5) || (x.ExtrudeAxis == "y" && x.Profile2D is not null)));
            if (hasOffsetBellTower && hasApse) sp++;
            else e.Add($"offsetBellTower={hasOffsetBellTower} apse={hasApse}");
            Rec("st_george_pribilof", sp, 3, e);
        }
        catch (Exception ex) { Rec("st_george_pribilof", 0, 3, [ex.Message]); }

        // Seed 2: St. Michael's Sitka Cathedral (rhythmic glazed nave windows + front entry porch + Orthodox cross finial + interior glow)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(els, MakeInput("ak0004", 22.0, 14.0, 5.0, 8.5), 0.45, 5.0);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 32) sp++; else e.Add($"wt={audit.IsWatertight} solids={els.Count}");
            int wins = els.Count(x => x.Role == ElementRole.OpeningFrame && x.Material == MaterialClass.Glass);
            bool hasPorch = els.Any(x => x.Role == ElementRole.PorchDeck) && els.Any(x => x.Role == ElementRole.PorticoRoof);
            bool hasCross = els.Count(x => x.Role == ElementRole.Cupola && x.PrimitiveKind == "box") >= 2;
            bool hasGlow = els.Any(x => x.Role == ElementRole.InteriorLight);
            if (wins >= 6 && hasPorch && hasCross && hasGlow) sp++;
            else e.Add($"wins={wins} porch={hasPorch} cross={hasCross} glow={hasGlow}");
            Rec("sitka_cathedral_details", sp, 2, e);
        }
        catch (Exception ex) { Rec("sitka_cathedral_details", 0, 2, [ex.Message]); }

        // Seed 3: Holy Ascension Unalaska (distinct terracotta nave roof vs copper_patina onion domes)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(els,
                MakeInput("ak0101", 14.0, 9.0, 3.8, 6.4, MaterialClass.PaintedClapboard, MaterialClass.Terracotta, MaterialClass.CopperPatina),
                0.45, 3.8);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            bool redNaveRoof = els.Any(x => x.Role == ElementRole.RoofSlope && x.Material == MaterialClass.Terracotta);
            bool greenDome = els.Any(x => x.Role == ElementRole.Dome && x.Material == MaterialClass.CopperPatina);
            if (audit.IsWatertight && redNaveRoof && greenDome && audit.TotalVolumeM3 > 120.0) sp++;
            else e.Add($"wt={audit.IsWatertight} redRoof={redNaveRoof} greenDome={greenDome} vol={audit.TotalVolumeM3:F1}");
            Rec("holy_ascension_materials", sp, 1, e);
        }
        catch (Exception ex) { Rec("holy_ascension_materials", 0, 1, [ex.Message]); }

        // Seed 4: Narrow/square extreme aspect clamping (w=11, d=15 -> watertight, elongated nave still holds)
        try
        {
            var e = new List<string>(); int sp = 0;
            var els = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(els, MakeInput("sq-1", 11.0, 15.0, 4.0, 6.8), 0.45, 4.0);
            var audit = SolidMeshBuilder.AuditWatertight(els.Select(SolidMeshBuilder.Triangulate).ToList());
            if (audit.IsWatertight && els.Count >= 24 && audit.BoundsMax.X - audit.BoundsMin.X >= 10.0f) sp++;
            else e.Add($"wt={audit.IsWatertight} solids={els.Count} spanX={audit.BoundsMax.X - audit.BoundsMin.X:F1}");
            Rec("aspect_clamping", sp, 1, e);
        }
        catch (Exception ex) { Rec("aspect_clamping", 0, 1, [ex.Message]); }

        // Seed 5: Fail-closed no-op on non-Orthodox churches & world kits
        try
        {
            var e = new List<string>(); int sp = 0;
            var e1 = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(e1, MakeInput("c1", 16, 10, 5, 8, hasOnionDome: false), 0.45, 5.0);
            var e2 = new List<MassElement>();
            OrthodoxChurchSilhouetteBuilder.AppendOrthodoxChurch(e2, MakeInput("w1", 18, 12, 5, 8, hasOnionDome: true, worldKit: "star_fort"), 0.45, 5.0);
            if (e1.Count == 0 && e2.Count == 0) sp++; else e.Add($"noop failed c1={e1.Count} w1={e2.Count}");
            Rec("non_orthodox_noop", sp, 1, e);
        }
        catch (Exception ex) { Rec("non_orthodox_noop", 0, 1, [ex.Message]); }

        bool okAll = passed == 5;
        double bonus = okAll && candidateLoc > 0 && candidateLoc <= MaxLoc ? 0.02 * (1.0 - (double)candidateLoc / (MaxLoc * 1.5)) : 0.0;
        return (Math.Round(seedScores.Values.Average() + Math.Max(0, bonus), 4), okAll, seedScores,
            okAll ? $"PASS 5/5 OrthodoxChurchSilhouetteBuilder seeds (loc={candidateLoc})" : string.Join(" | ", errs));
    }
}
