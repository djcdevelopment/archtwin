namespace ArchTwin.Core;

public static class ExtravagantFormBuilder
{
    public static void AppendExtravagantFeatures(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Extravagant is null) return;
        var s = input.Extravagant;
        double w = input.WidthM, d = input.DepthM;
        string arch = (s.Archetype ?? "standard").Trim().ToLowerInvariant();
        string p = input.BuildingId;
        string domeMat = string.IsNullOrWhiteSpace(s.DomeMaterial) ? MaterialClass.CopperPatina : s.DomeMaterial;

        bool isPolygonalBody = arch is "octagon_house" or "round_barn";
        if (s.HasTower && !isPolygonalBody)
        {
            double tx, tz;
            string pos = s.TowerPosition.Trim().ToLowerInvariant();
            if (pos == "front_center") { tx = w * 0.5; tz = Math.Max(0.8, d - Math.Min(s.TowerRadiusM * 0.6, d * 0.25)); }
            else if (pos == "corner_se") { tx = w - 0.35; tz = d - 0.35; }
            else if (pos == "corner_sw") { tx = 0.35; tz = d - 0.35; }
            else if (pos == "corner_ne") { tx = w - 0.35; tz = 0.35; }
            else if (pos == "corner_nw") { tx = 0.35; tz = 0.35; }
            else { tx = w * 0.5; tz = d * 0.5; }
            double r = Math.Clamp(s.TowerRadiusM, 0.9, Math.Max(1.2, Math.Min(w, d) * 0.45));
            int sides = Math.Clamp(s.TowerSides, 4, 24);
            double h = Math.Max(4.0, s.TowerHeightM);
            if (arch == "lighthouse")
            {
                double topR = Math.Max(0.55, r * 0.62), topY = baseFloorY + h;
                elements.Add(MassElement.Cylinder(p + "_t1", ElementRole.Tower, input.LowerWallMaterial, 1, tx, baseFloorY, tz, r, topR, h, sides));
                elements.Add(MassElement.Cylinder(p + "_t2", ElementRole.Balustrade, MaterialClass.WroughtIron, 1, tx, topY - 0.15, tz, topR + 0.55, topR + 0.55, 0.22, 16));
                elements.Add(MassElement.Cylinder(p + "_t3", ElementRole.Lantern, MaterialClass.Glass, 1, tx, topY + 0.05, tz, topR * 0.82, topR * 0.82, 2.1, 12));
                elements.Add(MassElement.Dome(p + "_t4", ElementRole.Dome, domeMat, 1, tx, topY + 2.15, tz, topR * 0.90, Math.Max(1.1, s.DomeHeightM * 0.8), 16, 6));
            }
            else if (arch == "church" || (sides == 4 && s.HasSpire))
            {
                double tH = Math.Max(h, input.RidgeHeightM + 1.8 - baseFloorY), tTop = baseFloorY + tH;
                elements.Add(MassElement.Cylinder(p + "_t1", ElementRole.Tower, input.UpperWallMaterial, 1, tx, baseFloorY, tz, r, r * 0.95, tH, 4, 45));
                elements.Add(MassElement.Cylinder(p + "_t2", ElementRole.Cupola, MaterialClass.PaintedClapboard, 1, tx, tTop, tz, r * 0.72, r * 0.72, 2.4, 8));
                elements.Add(MassElement.Cylinder(p + "_t3", ElementRole.Tower, input.RoofMaterial, 1, tx, tTop + 2.4, tz, r * 0.72, 0.06, Math.Max(6.5, s.SpireHeightM), 8));
            }
            else
            {
                double tH = Math.Max(h, wallTopY - baseFloorY + 2.2), tTop = baseFloorY + tH;
                elements.Add(MassElement.Cylinder(p + "_t1", ElementRole.Tower, input.UpperWallMaterial, 1, tx, baseFloorY, tz, r, r, tH, sides));
                if (s.HasSpire) elements.Add(MassElement.Cylinder(p + "_t2", ElementRole.RoofSlope, input.RoofMaterial, 1, tx, tTop, tz, r + 0.25, 0.06, Math.Max(2.8, s.SpireHeightM), sides));
                else if (s.HasDome) elements.Add(MassElement.Dome(p + "_t2", ElementRole.Dome, domeMat, 1, tx, tTop, tz, r + 0.15, Math.Max(1.4, r * 0.85), 16, 6));
                else elements.Add(MassElement.Cylinder(p + "_t2", ElementRole.RoofSlope, input.RoofMaterial, 1, tx, tTop, tz, r + 0.2, 0.08, 1.8, sides));
            }
        }

        if (isPolygonalBody)
        {
            // Authentic rooftop cupola / belvedere sitting cleanly on the octagonal/round roof peak
            double cupR = Math.Clamp(Math.Min(w, d) * 0.14, 0.9, 2.2);
            double cupY = Math.Max(wallTopY + 0.8, input.RidgeHeightM - 0.25);
            int cSides = arch == "octagon_house" ? 8 : 12;
            elements.Add(MassElement.Cylinder(p + "_oct_cup_base", ElementRole.Cupola, MaterialClass.PaintedClapboard, 99, w * 0.5, cupY, d * 0.5, cupR, cupR, 0.65, cSides));
            elements.Add(MassElement.Cylinder(p + "_oct_cup_glass", ElementRole.Lantern, MaterialClass.Glass, 99, w * 0.5, cupY + 0.65, d * 0.5, cupR * 0.88, cupR * 0.88, 1.05, cSides));
            elements.Add(MassElement.Cylinder(p + "_oct_cup_roof", ElementRole.Cupola, domeMat, 99, w * 0.5, cupY + 1.70, d * 0.5, cupR * 1.15, 0.08, 1.15, cSides));
        }

        if (s.HasDome && arch != "lighthouse" && !isPolygonalBody && !(s.HasTower && !s.HasCupola))
        {
            double dr = Math.Clamp(s.DomeRadiusM, 1.4, Math.Max(1.5, Math.Min(w, d) * 0.42));
            double dh = Math.Clamp(s.DomeHeightM, 1.8, 8.0);
            double drumH = Math.Clamp(dr * 0.55, 1.6, 3.2);
            double drumY = Math.Max(wallTopY, input.RidgeHeightM - 0.6);
            elements.Add(MassElement.Cylinder(p + "_d1", ElementRole.Tower, MaterialClass.Limestone, 1, w * 0.5, drumY, d * 0.5, dr * 1.05, dr * 1.02, drumH, 16));
            elements.Add(MassElement.Dome(p + "_d2", ElementRole.Dome, domeMat, 1, w * 0.5, drumY + drumH, d * 0.5, dr, dh, 16, 6));
            if (s.HasCupola)
            {
                elements.Add(MassElement.Cylinder(p + "_d3", ElementRole.Cupola, MaterialClass.Limestone, 1, w * 0.5, drumY + drumH + dh - 0.15, d * 0.5, dr * 0.28, dr * 0.28, 1.6, 8));
                elements.Add(MassElement.Dome(p + "_d4", ElementRole.Cupola, domeMat, 1, w * 0.5, drumY + drumH + dh + 1.35, d * 0.5, dr * 0.30, 0.85, 8, 4));
            }
        }
        else if (!s.HasDome && s.HasCupola && !s.HasTower)
        {
            elements.Add(MassElement.Cylinder(p + "_c1", ElementRole.Cupola, MaterialClass.Limestone, 1, w * 0.5, input.RidgeHeightM - 0.2, d * 0.5, 0.8, 0.8, 1.6, 8));
            elements.Add(MassElement.Dome(p + "_c2", ElementRole.Cupola, domeMat, 1, w * 0.5, input.RidgeHeightM + 1.3, d * 0.5, 0.85, 0.85, 8, 4));
        }

        if (s.IsMansardRoof)
        {
            double topY = Math.Max(input.RidgeHeightM, wallTopY + 2.6);
            double ix = Math.Min(0.65, w * 0.25), iz = Math.Min(0.65, d * 0.25);
            elements.Add(MassElement.Frustum(p + "_m1", ElementRole.RoofSlope, input.RoofMaterial, 99, -0.35, w + 0.35, -0.35, d + 0.35, wallTopY, ix, w - ix, iz, d - iz, topY));
            elements.Add(MassElement.BoxBounds(p + "_m2", ElementRole.RoofSlope, MaterialClass.WroughtIron, 99, ix, w - ix, topY, topY + 0.18, iz, d - iz));
        }

        if (s.HasWrapPorch)
        {
            double pw = 2.1, deckTop = Math.Max(0.24, baseFloorY);
            double pTop = Math.Min(wallTopY - 0.1, deckTop + 3.0);
            string postMat = input.UpperWallMaterial is MaterialClass.Limestone or MaterialClass.Stone
                ? MaterialClass.Limestone : MaterialClass.PaintedClapboard;
            elements.Add(MassElement.BoxBounds(p + "_pd1", ElementRole.PorchDeck, MaterialClass.Timber, 1, 0, w + pw, 0, deckTop, d, d + pw));
            elements.Add(MassElement.BoxBounds(p + "_pd2", ElementRole.PorchDeck, MaterialClass.Timber, 1, w, w + pw, 0, deckTop, 0, d));
            for (int i = 0; i < 4; i++)
            {
                double x = 0.25 + i * (w + pw - 0.5) / 3.0;
                elements.Add(MassElement.Cylinder(p + "_pc" + i, ElementRole.Column, postMat, 1, x, deckTop, d + pw - 0.20, 0.11, 0.095, Math.Max(0.2, pTop - deckTop), 10));
                double z = 0.25 + i * (d - 0.5) / 3.0;
                elements.Add(MassElement.Cylinder(p + "_pe" + i, ElementRole.Column, postMat, 1, w + pw - 0.20, deckTop, z, 0.11, 0.095, Math.Max(0.2, pTop - deckTop), 10));
            }
            elements.Add(MassElement.BoxBounds(p + "_pb1", ElementRole.Beam, MaterialClass.Timber, 1, 0, w + pw, pTop, pTop + 0.22, d, d + pw));
            elements.Add(MassElement.BoxBounds(p + "_pb2", ElementRole.Beam, MaterialClass.Timber, 1, w, w + pw, pTop, pTop + 0.22, 0, d));
            elements.Add(MassElement.BoxBounds(p + "_pr1", ElementRole.PorticoRoof, input.RoofMaterial, 99, -0.15, w + pw + 0.15, pTop + 0.22, pTop + 0.44, d, d + pw + 0.2));
            elements.Add(MassElement.BoxBounds(p + "_pr2", ElementRole.PorticoRoof, input.RoofMaterial, 99, w, w + pw + 0.2, pTop + 0.22, pTop + 0.44, -0.15, d + 0.15));
        }

        if (s.BayWindowCount > 0)
        {
            int n = Math.Clamp(s.BayWindowCount, 1, 4);
            double bMinY = baseFloorY + 0.15, bMaxY = Math.Min(wallTopY - 0.25, baseFloorY + 2.6);
            for (int i = 0; i < n; i++)
            {
                double cx = (i + 1.0) * w / (n + 1.0);
                elements.Add(MassElement.BoxBounds(p + "_bw" + i + "a", ElementRole.ExteriorWall, input.UpperWallMaterial, 1, cx - 0.85, cx + 0.85, bMinY, bMinY + 0.75, d, d + 0.75));
                elements.Add(MassElement.BoxBounds(p + "_bw" + i + "b", ElementRole.OpeningFrame, MaterialClass.Glass, 1, cx - 0.75, cx + 0.75, bMinY + 0.75, bMaxY - 0.2, d + 0.05, d + 0.70));
                elements.Add(MassElement.BoxBounds(p + "_bw" + i + "c", ElementRole.RoofSlope, input.RoofMaterial, 1, cx - 0.95, cx + 0.95, bMaxY - 0.2, bMaxY + 0.08, d, d + 0.85));
            }
        }

        if (arch == "covered_bridge")
        {
            elements.Add(MassElement.BoxBounds(p + "_bd1", ElementRole.FloorSlab, MaterialClass.Timber, 1, -0.3, w + 0.3, Math.Max(0, baseFloorY - 0.25), baseFloorY + 0.1, 0, d));
            elements.Add(MassElement.BoxBounds(p + "_ba1", ElementRole.Foundation, MaterialClass.Stone, 1, -1.2, 0.2, 0, baseFloorY, 0, d));
            elements.Add(MassElement.BoxBounds(p + "_ba2", ElementRole.Foundation, MaterialClass.Stone, 1, w - 0.2, w + 1.2, 0, baseFloorY, 0, d));
            for (int i = 0; i < 5; i++)
            {
                double x = i * w / 4.0;
                elements.Add(MassElement.BoxBounds(p + "_bt" + i + "n", ElementRole.BridgeTruss, MaterialClass.Timber, 1, x - 0.12, x + 0.12, baseFloorY, wallTopY, 0.1, 0.34));
                elements.Add(MassElement.BoxBounds(p + "_bt" + i + "s", ElementRole.BridgeTruss, MaterialClass.Timber, 1, x - 0.12, x + 0.12, baseFloorY, wallTopY, d - 0.34, d - 0.1));
            }
            elements.Add(MassElement.BoxBounds(p + "_bc1", ElementRole.BridgeTruss, MaterialClass.Timber, 1, 0, w, wallTopY - 0.24, wallTopY, 0.1, 0.34));
            elements.Add(MassElement.BoxBounds(p + "_bc2", ElementRole.BridgeTruss, MaterialClass.Timber, 1, 0, w, baseFloorY, baseFloorY + 0.24, 0.1, 0.34));
            elements.Add(MassElement.BoxBounds(p + "_bc3", ElementRole.BridgeTruss, MaterialClass.Timber, 1, 0, w, wallTopY - 0.24, wallTopY, d - 0.34, d - 0.1));
            elements.Add(MassElement.BoxBounds(p + "_bc4", ElementRole.BridgeTruss, MaterialClass.Timber, 1, 0, w, baseFloorY, baseFloorY + 0.24, d - 0.34, d - 0.1));
        }

        if (s.SecondWing is { } w2 && w2.WidthM >= 2.0 && w2.DepthM >= 2.0)
        {
            double minX, maxX, minZ, maxZ;
            string side = w2.Side.Trim().ToLowerInvariant();
            if (side == "west") { minX = -w2.WidthM; maxX = 0; minZ = 0; maxZ = w2.DepthM; }
            else if (side == "east") { minX = w; maxX = w + w2.WidthM; minZ = 0; maxZ = w2.DepthM; }
            else if (side == "north") { minX = 0; maxX = w2.WidthM; minZ = -w2.DepthM; maxZ = 0; }
            else { minX = 0; maxX = w2.WidthM; minZ = d; maxZ = d + w2.DepthM; }
            double wTop = baseFloorY + Math.Clamp(w2.EaveHeightM, 2.2, Math.Max(2.2, wallTopY - baseFloorY));
            elements.Add(MassElement.BoxBounds(p + "_w2s", ElementRole.FloorSlab, MaterialClass.Stone, 1, minX, maxX, baseFloorY - 0.2, baseFloorY, minZ, maxZ));
            elements.Add(MassElement.BoxBounds(p + "_w2w1", ElementRole.WingWall, w2.WallMaterial, 1, minX, maxX, baseFloorY, wTop, minZ, minZ + 0.24));
            elements.Add(MassElement.BoxBounds(p + "_w2w2", ElementRole.WingWall, w2.WallMaterial, 1, minX, maxX, baseFloorY, wTop, maxZ - 0.24, maxZ));
            elements.Add(MassElement.BoxBounds(p + "_w2w3", ElementRole.WingWall, w2.WallMaterial, 1, minX, minX + 0.24, baseFloorY, wTop, minZ, maxZ));
            elements.Add(MassElement.Frustum(p + "_w2r", ElementRole.WingRoof, input.RoofMaterial, 99, minX - 0.2, maxX + 0.2, minZ - 0.2, maxZ + 0.2, wTop, minX + 0.3, maxX - 0.3, minZ + 0.3, maxZ - 0.3, wTop + 1.4));
        }

        if (s.HasWarmInteriorLighting)
        {
            double ly = baseFloorY + Math.Min(2.4, Math.Max(1.4, (wallTopY - baseFloorY) * 0.72));
            for (int i = 0; i < 3; i++)
                elements.Add(MassElement.Box(p + "_li" + i, ElementRole.InteriorLight, MaterialClass.WarmPlaster, 1, w * (0.25 + 0.25 * i), ly, d * 0.5, 0.36, 0.28, 0.36));
        }
    }
}
