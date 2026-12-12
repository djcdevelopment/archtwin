using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class ExtravagantFormSuite
{
    private const int MaxLoc = 480;

    private static MassingFootprintInput MakeInput(
        string id,
        double widthM,
        double depthM,
        double eaveM,
        double ridgeM,
        ExtravagantFeatureSpec? extravagant,
        string roofForm = "gable",
        string lowerMat = MaterialClass.Limestone,
        string upperMat = MaterialClass.PaintedClapboard,
        string roofMat = MaterialClass.Slate)
    {
        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "TEST-EXT-" + id,
            BuildingId: id,
            SourceUrl: "https://example.invalid/" + id,
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 5.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "SOLVED",
            CompilationMethod: "parametric",
            EvidenceTags: [id],
            CompiledAtUtc: "2026-12-12T00:00:00Z");

        return new MassingFootprintInput(
            BuildingId: id,
            Title: "Extravagant Test " + id,
            Subtitle: id,
            WidthM: widthM,
            DepthM: depthM,
            EaveHeightM: eaveM,
            RidgeHeightM: ridgeM,
            RidgeAxis: widthM >= depthM ? "x" : "z",
            RoofForm: roofForm,
            LowerWallMaterial: lowerMat,
            UpperWallMaterial: upperMat,
            RoofMaterial: roofMat,
            HasFoundationPlinth: true,
            HasPorch: false,
            HasPortico: false,
            ChimneySide: null,
            DormerCount: 0,
            IncludeInterior: false,
            Openings: [],
            SecondaryWing: null,
            Provenance: prov,
            Extravagant: extravagant);
    }

    private static (Vector3 Min, Vector3 Max, Vector3 Mid) BoundsOf(ElementMesh m)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var v in m.Vertices)
        {
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        return (min, max, (min + max) * 0.5f);
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) Run(
        Dictionary<string, string> paths,
        string? candidateTargetName,
        int candidateLoc)
    {
        _ = paths;
        _ = candidateTargetName;

        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passedCount = 0;

        void Record(string name, int subPassed, int subTotal, List<string> seedErrs)
        {
            bool ok = subPassed == subTotal && seedErrs.Count == 0;
            double s = ok ? 1.0 : Math.Round(0.85 * subPassed / Math.Max(1, subTotal), 4);
            seedScores[name] = s;
            if (ok) passedCount++;
            else errs.Add($"{name}: {string.Join(", ", seedErrs)}");
        }

        // Seed 1: lighthouse_tower_lantern
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            var spec = new ExtravagantFeatureSpec(
                Archetype: "lighthouse",
                HasTower: true,
                TowerRadiusM: 2.6,
                TowerHeightM: 16.0,
                TowerSides: 16,
                TowerPosition: "center",
                HasDome: true,
                DomeRadiusM: 1.9,
                DomeHeightM: 1.6,
                DomeMaterial: MaterialClass.CopperPatina,
                HasWarmInteriorLighting: false);
            var inp = MakeInput("lighthouse-1", 8.0, 8.0, 4.0, 6.0, spec);
            var els = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(els, inp, 0.4, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 4) sp++;
            else e1.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            bool hasTaperedShaft = els.Any(e =>
                e.Role == ElementRole.Tower &&
                e.PrimitiveKind == "cylinder" &&
                e.RadiusTop < e.RadiusBottom &&
                e.Height >= 10.0);
            if (hasTaperedShaft) sp++;
            else e1.Add("missing tapered cylinder ElementRole.Tower shaft (RadiusTop < RadiusBottom, Height >= 10m)");

            bool hasGlassLantern = els.Any(e =>
                e.Role == ElementRole.Lantern &&
                e.PrimitiveKind == "cylinder" &&
                e.Material == MaterialClass.Glass);
            bool hasGalleryIron = els.Any(e =>
                e.Material == MaterialClass.WroughtIron &&
                (e.Role == ElementRole.Lantern || e.Role == ElementRole.Balustrade));
            if (hasGlassLantern && hasGalleryIron) sp++;
            else e1.Add($"lantern check glassCyl={hasGlassLantern} ironGallery={hasGalleryIron}");

            bool hasDomeCap = els.Any(e =>
                e.Role == ElementRole.Dome &&
                e.PrimitiveKind == "dome" &&
                e.Material == MaterialClass.CopperPatina);
            if (hasDomeCap && audit.BoundsMax.Y >= 15.4f) sp++;
            else e1.Add($"dome={hasDomeCap} maxY={audit.BoundsMax.Y:F2} (need >= 15.40)");

            Record("lighthouse_tower_lantern", sp, 4, e1);
        }
        catch (Exception ex) { Record("lighthouse_tower_lantern", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 2: courthouse_rotunda_dome
        try
        {
            var e2 = new List<string>();
            int sp = 0;
            var spec = new ExtravagantFeatureSpec(
                Archetype: "courthouse",
                HasDome: true,
                DomeRadiusM: 4.0,
                DomeHeightM: 4.2,
                DomeMaterial: MaterialClass.CopperPatina,
                HasCupola: true,
                HasWarmInteriorLighting: false);
            var inp = MakeInput("courthouse-1", 20.0, 14.0, 8.5, 11.2, spec, roofForm: "hip");
            var els = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 3) sp++;
            else e2.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            bool hasDrum = els.Any(e =>
                e.PrimitiveKind == "cylinder" &&
                e.Material == MaterialClass.Limestone &&
                e.Center is { Length: 3 } &&
                e.Center[1] >= inp.EaveHeightM - 0.5);
            if (hasDrum) sp++;
            else e2.Add("missing Limestone cylinder classical drum at/above wallTopY");

            var domeMeshes = meshes.Where(m => m.Role == ElementRole.Dome).ToList();
            bool hasDomePrim = els.Any(e =>
                e.Role == ElementRole.Dome &&
                e.PrimitiveKind == "dome" &&
                e.Material == MaterialClass.CopperPatina);
            float domeMaxY = domeMeshes.Count > 0 ? domeMeshes.Max(m => BoundsOf(m).Max.Y) : 0f;
            float domeMinY = domeMeshes.Count > 0 ? domeMeshes.Min(m => BoundsOf(m).Min.Y) : 0f;
            if (hasDomePrim && domeMinY >= (float)(inp.EaveHeightM - 0.1) && domeMaxY > (float)(inp.EaveHeightM + 3.0)) sp++;
            else e2.Add($"dome prim={hasDomePrim} minY={domeMinY:F2} maxY={domeMaxY:F2} (wallTopY={inp.EaveHeightM:F2})");

            var cupolaMeshes = meshes.Where(m => m.Role == ElementRole.Cupola).ToList();
            float cupolaMaxY = cupolaMeshes.Count > 0 ? cupolaMeshes.Max(m => BoundsOf(m).Max.Y) : 0f;
            if (cupolaMeshes.Count >= 1 && cupolaMaxY > domeMaxY + 0.4f) sp++;
            else e2.Add($"cupola count={cupolaMeshes.Count} maxY={cupolaMaxY:F2} (need > domeMaxY+0.4={domeMaxY + 0.4f:F2})");

            Record("courthouse_rotunda_dome", sp, 4, e2);
        }
        catch (Exception ex) { Record("courthouse_rotunda_dome", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 3: mansard_victorian_turret
        try
        {
            var e3 = new List<string>();
            int sp = 0;
            var spec = new ExtravagantFeatureSpec(
                Archetype: "mansard_mansion",
                HasTower: true,
                TowerRadiusM: 2.0,
                TowerHeightM: 10.0,
                TowerSides: 8,
                TowerPosition: "corner_se",
                HasSpire: true,
                SpireHeightM: 4.5,
                HasWrapPorch: true,
                IsMansardRoof: true,
                BayWindowCount: 2,
                HasWarmInteriorLighting: false);
            var inp = MakeInput("mansard-1", 16.0, 12.0, 6.4, 9.2, spec, roofForm: "hip");
            var els = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 12) sp++;
            else e3.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            bool hasMansard = els.Any(e =>
                e.PrimitiveKind == "frustum" &&
                e.Role == ElementRole.RoofSlope &&
                e.BaseY >= inp.EaveHeightM - 0.3 &&
                e.TopY > inp.EaveHeightM + 1.0);
            if (hasMansard) sp++;
            else e3.Add("missing mansard frustum roof crown (Role=RoofSlope)");

            var turretEl = els.FirstOrDefault(e =>
                e.Role == ElementRole.Tower &&
                e.PrimitiveKind == "cylinder" &&
                e.Sides == 8 &&
                e.Center is { Length: 3 } &&
                e.Center[0] > inp.WidthM * 0.65 &&
                e.Center[2] > inp.DepthM * 0.65);
            bool hasSpire = els.Any(e =>
                e.PrimitiveKind == "cylinder" &&
                e.RadiusTop < e.RadiusBottom * 0.35 &&
                e.Height >= 2.0 &&
                e.Center is { Length: 3 } &&
                e.Center[1] >= inp.EaveHeightM);
            if (turretEl is not null && hasSpire) sp++;
            else e3.Add($"turretSE={turretEl is not null} conicalSpire={hasSpire}");

            bool hasPorchDeck = els.Any(e => e.Role == ElementRole.PorchDeck);
            int porchCols = els.Count(e => e.Role == ElementRole.Column);
            var porchRoofBounds = meshes
                .Where(m => m.Role == ElementRole.PorticoRoof)
                .Select(BoundsOf)
                .ToList();
            bool southPorch = porchRoofBounds.Any(b => b.Max.Z > (float)(inp.DepthM + 0.5));
            bool sidePorch = porchRoofBounds.Any(b => b.Max.X > (float)(inp.WidthM + 0.5) || b.Min.X < -0.5f);
            if (hasPorchDeck && porchCols >= 6 && southPorch && sidePorch) sp++;
            else e3.Add($"wrapPorch deck={hasPorchDeck} cols={porchCols}(>=6) southRoof={southPorch} sideRoof={sidePorch}");

            int bayWalls = els.Count(e => e.Role == ElementRole.ExteriorWall);
            int bayGlass = els.Count(e => e.Material == MaterialClass.Glass);
            if (bayWalls >= 2 && bayGlass >= 2) sp++;
            else e3.Add($"bayWindows walls={bayWalls}(>=2) glass={bayGlass}(>=2)");

            Record("mansard_victorian_turret", sp, 5, e3);
        }
        catch (Exception ex) { Record("mansard_victorian_turret", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 4: church_steeple_spire
        try
        {
            var e4 = new List<string>();
            int sp = 0;
            var spec = new ExtravagantFeatureSpec(
                Archetype: "church",
                HasTower: true,
                TowerRadiusM: 2.2,
                TowerHeightM: 12.5,
                TowerSides: 4,
                TowerPosition: "front_center",
                HasSpire: true,
                SpireHeightM: 10.0,
                HasWarmInteriorLighting: false);
            var inp = MakeInput("church-1", 12.0, 20.0, 6.0, 10.5, spec);
            var els = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(els, inp, 0.45, inp.EaveHeightM);
            var meshes = els.Select(SolidMeshBuilder.Triangulate).ToList();
            var audit = SolidMeshBuilder.AuditWatertight(meshes);

            if (audit.IsWatertight && els.Count >= 3) sp++;
            else e4.Add($"wt={audit.IsWatertight} solids={els.Count} ({audit.Summary})");

            var towerMeshes = meshes.Where(m => m.Role == ElementRole.Tower).ToList();
            bool hasSquareTower = els.Any(e =>
                e.Role == ElementRole.Tower &&
                ((e.PrimitiveKind == "cylinder" && e.Sides == 4) || e.PrimitiveKind == "box"));
            float towerMaxY = towerMeshes.Count > 0 ? towerMeshes.Max(m => BoundsOf(m).Max.Y) : 0f;
            if (hasSquareTower && towerMaxY > (float)inp.RidgeHeightM) sp++;
            else e4.Add($"squareTower={hasSquareTower} towerMaxY={towerMaxY:F2} (need > ridge {inp.RidgeHeightM:F2})");

            bool hasOctBelfry = els.Any(e =>
                e.PrimitiveKind == "cylinder" &&
                e.Sides == 8 &&
                e.Center is { Length: 3 } &&
                e.Center[1] >= inp.RidgeHeightM - 0.5);
            if (hasOctBelfry) sp++;
            else e4.Add("missing octagonal belfry cylinder (Sides==8) above ridge");

            bool hasSlenderSpire = els.Any(e =>
                e.PrimitiveKind == "cylinder" &&
                e.RadiusTop < e.RadiusBottom * 0.35 &&
                e.Height >= 6.0);
            if (hasSlenderSpire && audit.BoundsMax.Y >= (float)(inp.RidgeHeightM + 8.0)) sp++;
            else e4.Add($"spire={hasSlenderSpire} maxY={audit.BoundsMax.Y:F2} (need >= {inp.RidgeHeightM + 8.0:F2})");

            Record("church_steeple_spire", sp, 4, e4);
        }
        catch (Exception ex) { Record("church_steeple_spire", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 5: bridge_truss_second_wing_lights
        try
        {
            var e5 = new List<string>();
            int sp = 0;

            // 5a. Covered bridge + warm interior lighting
            var bridgeSpec = new ExtravagantFeatureSpec(
                Archetype: "covered_bridge",
                HasWarmInteriorLighting: true);
            var bridgeInp = MakeInput("bridge-1", 24.0, 6.5, 4.2, 6.8, bridgeSpec);
            var bridgeEls = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(bridgeEls, bridgeInp, 0.4, bridgeInp.EaveHeightM);
            var bridgeMeshes = bridgeEls.Select(SolidMeshBuilder.Triangulate).ToList();
            var bridgeAudit = SolidMeshBuilder.AuditWatertight(bridgeMeshes);

            int trusses = bridgeEls.Count(e => e.Role == ElementRole.BridgeTruss);
            bool hasTimberDeck = bridgeEls.Any(e =>
                e.Role == ElementRole.FloorSlab &&
                e.Material == MaterialClass.Timber);
            if (bridgeAudit.IsWatertight && trusses >= 4 && hasTimberDeck) sp++;
            else e5.Add($"bridge wt={bridgeAudit.IsWatertight} trusses={trusses}(>=4) timberDeck={hasTimberDeck}");

            var lights = bridgeMeshes.Where(m => m.Role == ElementRole.InteriorLight).Select(BoundsOf).ToList();
            int validLights = lights.Count(b =>
                b.Mid.X > 0f && b.Mid.X < (float)bridgeInp.WidthM &&
                b.Mid.Z > 0f && b.Mid.Z < (float)bridgeInp.DepthM &&
                (b.Max.X - b.Min.X) <= 1.2f &&
                (b.Max.Y - b.Min.Y) <= 1.2f &&
                (b.Max.Z - b.Min.Z) <= 1.2f);
            if (validLights >= 2) sp++;
            else e5.Add($"interiorLights valid={validLights}(>=2) total={lights.Count}");

            // 5b. SecondWing
            var wingSpec = new ExtravagantFeatureSpec(
                Archetype: "standard",
                SecondWing: new WingInput("west", 5.0, 4.5, 3.6, MaterialClass.Brick, "gable"),
                HasWarmInteriorLighting: false);
            var wingInp = MakeInput("wing2-1", 12.0, 9.0, 4.8, 7.6, wingSpec);
            var wingEls = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(wingEls, wingInp, 0.4, wingInp.EaveHeightM);
            var wingMeshes = wingEls.Select(SolidMeshBuilder.Triangulate).ToList();
            var wingAudit = SolidMeshBuilder.AuditWatertight(wingMeshes);
            int wWalls = wingEls.Count(e => e.Role == ElementRole.WingWall && e.Material == MaterialClass.Brick);
            int wRoofs = wingEls.Count(e => e.Role == ElementRole.WingRoof);
            if (wingAudit.IsWatertight && wWalls >= 1 && wRoofs >= 1 && wingAudit.BoundsMin.X < -4.0f) sp++;
            else e5.Add($"secondWing wt={wingAudit.IsWatertight} walls={wWalls} roofs={wRoofs} minX={wingAudit.BoundsMin.X:F2}");

            // 5c. Null noop
            var noopInp = MakeInput("noop-ext", 10.0, 8.0, 3.6, 6.2, extravagant: null);
            var noopEls = new List<MassElement>();
            ExtravagantFormBuilder.AppendExtravagantFeatures(noopEls, noopInp, 0.2, noopInp.EaveHeightM);
            if (noopEls.Count == 0) sp++;
            else e5.Add($"null noop emitted {noopEls.Count} elements (must be 0)");

            Record("bridge_truss_second_wing_lights", sp, 4, e5);
        }
        catch (Exception ex) { Record("bridge_truss_second_wing_lights", 0, 4, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        bool allPassed = passedCount == 5 && errs.Count == 0;
        double bonus = allPassed && candidateLoc > 0 && candidateLoc <= MaxLoc
            ? Math.Round(0.03 * Math.Clamp((double)(MaxLoc - candidateLoc) / MaxLoc, 0.0, 1.0), 4)
            : 0.0;
        double totalScore = allPassed
            ? Math.Round(1.0 + bonus, 4)
            : Math.Round(Math.Min(0.95, seedScores.Values.Sum() * 0.20), 4);

        string details = allPassed
            ? $"PASS({passedCount}/5 loc={candidateLoc} bonus=+{bonus:F4})"
            : $"FAIL({passedCount}/5 loc={candidateLoc}): {string.Join(" | ", errs)}";
        return (totalScore, allPassed, seedScores, details);
    }
}
