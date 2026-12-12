namespace ArchTwin.Core;

public static class OrthodoxChurchSilhouetteBuilder
{
    public static void AppendOrthodoxChurch(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        var s = input.Extravagant;
        if (s is null || !s.HasOnionDome) return;
        if (!string.IsNullOrWhiteSpace(s.WorldKitKind)) return;
        if (!string.Equals(s.Archetype, "church", StringComparison.OrdinalIgnoreCase)) return;

        double spanX = Math.Max(13.5, input.WidthM);
        double naveLen = Math.Clamp(spanX * 0.58, 9.2, 16.0);
        double naveW = Math.Clamp(Math.Min(input.DepthM * 0.62, naveLen * 0.62), 5.2, 8.4);
        double cz = input.DepthM * 0.5;
        double z0 = cz - naveW * 0.5, z1 = cz + naveW * 0.5;
        double bellW = Math.Clamp(naveW * 0.48, 2.8, 4.0);
        double xBell0 = 1.6, xBell1 = xBell0 + bellW, bellCx = (xBell0 + xBell1) * 0.5;
        double xNave0 = xBell1 - 0.15, xNave1 = xNave0 + naveLen, naveCx = (xNave0 + xNave1) * 0.5;
        double apseD = Math.Clamp(naveW * 0.42, 2.4, 3.8);
        double eaveY = Math.Clamp(wallTopY, 3.6, 5.4);
        double ridgeY = Math.Max(eaveY + 2.2, Math.Min(input.RidgeHeightM, eaveY + naveW * 0.44));
        string wallMat = input.LowerWallMaterial, upperMat = input.UpperWallMaterial, roofMat = input.RoofMaterial;
        string domeMat = string.IsNullOrWhiteSpace(s.DomeMaterial) ? MaterialClass.CopperPatina : s.DomeMaterial;
        string p = input.BuildingId;

        double fMinX = 0.1, fMaxX = xNave1 + apseD;
        elements.Add(MassElement.BoxBounds(p + "-found", ElementRole.Foundation, MaterialClass.Stone, 0, fMinX, fMaxX, 0.0, Math.Max(0.24, baseFloorY), z0 - 0.25, z1 + 0.25));
        elements.Add(MassElement.BoxBounds(p + "-floor", ElementRole.FloorSlab, MaterialClass.Timber, 1, xBell0, xNave1 + apseD * 0.6, Math.Max(0.20, baseFloorY - 0.12), baseFloorY + 0.06, z0 - 0.10, z1 + 0.10));

        double wt = 0.28;
        elements.Add(MassElement.BoxBounds(p + "-wall-n", ElementRole.ExteriorWall, wallMat, 1, xNave0, xNave1, baseFloorY, eaveY, z0, z0 + wt));
        elements.Add(MassElement.BoxBounds(p + "-wall-s", ElementRole.ExteriorWall, wallMat, 1, xNave0, xNave1, baseFloorY, eaveY, z1 - wt, z1));
        elements.Add(MassElement.BoxBounds(p + "-wall-w", ElementRole.ExteriorWall, wallMat, 1, xNave0, xNave0 + wt, baseFloorY, eaveY, z0, z1));
        elements.Add(MassElement.BoxBounds(p + "-wall-e", ElementRole.ExteriorWall, wallMat, 1, xNave1 - wt, xNave1, baseFloorY, eaveY, z0, z1));

        double[][] gable = [[z0, eaveY], [z1, eaveY], [cz, ridgeY - 0.06]];
        elements.Add(MassElement.ExtrudedPoly(p + "-tym-w", ElementRole.GableEnd, wallMat, 1, "x", xNave0, xNave0 + wt, gable));
        elements.Add(MassElement.ExtrudedPoly(p + "-tym-e", ElementRole.GableEnd, wallMat, 1, "x", xNave1 - wt, xNave1, gable));

        double[][] roof = [[z0 - 0.42, eaveY], [z1 + 0.42, eaveY], [cz, ridgeY]];
        elements.Add(MassElement.ExtrudedPoly(p + "-roof", ElementRole.RoofSlope, roofMat, 99, "x", xNave0 - 0.35, xNave1 + 0.35, roof));

        for (int i = 0; i < 4; i++)
        {
            double wx = xNave0 + 1.2 + i * (naveLen - 2.4) / 3.0;
            double wy = baseFloorY + Math.Min(1.9, (eaveY - baseFloorY) * 0.54);
            elements.Add(MassElement.Box(p + $"-win-n{i}", ElementRole.OpeningFrame, MaterialClass.Glass, 1, wx, wy, z0 + wt * 0.5, 1.05, 1.50, wt + 0.08));
            elements.Add(MassElement.Box(p + $"-win-s{i}", ElementRole.OpeningFrame, MaterialClass.Glass, 1, wx, wy, z1 - wt * 0.5, 1.05, 1.50, wt + 0.08));
            elements.Add(MassElement.Box(p + $"-sill-n{i}", ElementRole.Beam, MaterialClass.PaintedClapboard, 1, wx, wy - 0.80, z0 + wt * 0.5, 1.20, 0.12, wt + 0.16));
            elements.Add(MassElement.Box(p + $"-sill-s{i}", ElementRole.Beam, MaterialClass.PaintedClapboard, 1, wx, wy - 0.80, z1 - wt * 0.5, 1.20, 0.12, wt + 0.16));
        }
        elements.Add(MassElement.Box(p + "-light1", ElementRole.InteriorLight, MaterialClass.WarmPlaster, 1, naveCx - naveLen * 0.25, baseFloorY + 2.4, cz, 0.32, 0.32, 0.32));
        elements.Add(MassElement.Box(p + "-light2", ElementRole.InteriorLight, MaterialClass.WarmPlaster, 1, naveCx + naveLen * 0.25, baseFloorY + 2.4, cz, 0.32, 0.32, 0.32));

        double drumR = Math.Clamp(naveW * 0.24, 1.5, 2.3);
        elements.Add(MassElement.BoxBounds(p + "-curb", ElementRole.Tower, upperMat, 2, naveCx - drumR, naveCx + drumR, eaveY + 0.45, ridgeY + 0.45, cz - drumR, cz + drumR));
        double drumBaseY = ridgeY + 0.40;
        elements.Add(MassElement.Cylinder(p + "-drum", ElementRole.Tower, upperMat, 2, naveCx, drumBaseY, cz, drumR, drumR * 0.96, 2.6, 8));
        elements.Add(MassElement.Cylinder(p + "-clerest", ElementRole.Lantern, MaterialClass.Glass, 2, naveCx, drumBaseY + 0.90, cz, drumR * 1.00, drumR * 1.00, 0.85, 8));
        double domeBaseY = drumBaseY + 2.6;
        elements.Add(MassElement.Cylinder(p + "-dome-swell", ElementRole.Dome, domeMat, 2, naveCx, domeBaseY, cz, drumR * 0.86, drumR * 1.20, drumR * 0.58, 16));
        elements.Add(MassElement.Dome(p + "-dome-ogee", ElementRole.Dome, domeMat, 2, naveCx, domeBaseY + drumR * 0.58, cz, drumR * 1.20, drumR * 1.38, 16, 6));
        double spireBaseY = domeBaseY + drumR * 0.58 + drumR * 1.38;
        elements.Add(MassElement.Cylinder(p + "-spire", ElementRole.Dome, domeMat, 2, naveCx, spireBaseY - 0.06, cz, drumR * 0.26, 0.06, 1.18, 12));
        double crossBaseY = spireBaseY + 1.08;
        elements.Add(MassElement.Box(p + "-cross-post", ElementRole.Cupola, MaterialClass.WroughtIron, 2, naveCx, crossBaseY + 0.68, cz, 0.08, 1.36, 0.08));
        elements.Add(MassElement.Box(p + "-cross-bar", ElementRole.Cupola, MaterialClass.WroughtIron, 2, naveCx, crossBaseY + 0.96, cz, 0.68, 0.08, 0.08));
        elements.Add(MassElement.Box(p + "-cross-foot", ElementRole.Cupola, MaterialClass.WroughtIron, 2, naveCx, crossBaseY + 0.54, cz, 0.42, 0.07, 0.07));

        double belfryY0 = eaveY + 2.4, belfryY1 = eaveY + 4.4;
        elements.Add(MassElement.BoxBounds(p + "-bell-shaft", ElementRole.Tower, wallMat, 1, xBell0, xBell1, baseFloorY, belfryY0, cz - bellW * 0.5, cz + bellW * 0.5));
        double bp = bellW * 0.5 - 0.14;
        elements.Add(MassElement.Box(p + "-bpost1", ElementRole.Column, upperMat, 2, xBell0 + 0.14, belfryY0 + 1.0, cz - bp, 0.24, 2.0, 0.24));
        elements.Add(MassElement.Box(p + "-bpost2", ElementRole.Column, upperMat, 2, xBell1 - 0.14, belfryY0 + 1.0, cz - bp, 0.24, 2.0, 0.24));
        elements.Add(MassElement.Box(p + "-bpost3", ElementRole.Column, upperMat, 2, xBell0 + 0.14, belfryY0 + 1.0, cz + bp, 0.24, 2.0, 0.24));
        elements.Add(MassElement.Box(p + "-bpost4", ElementRole.Column, upperMat, 2, xBell1 - 0.14, belfryY0 + 1.0, cz + bp, 0.24, 2.0, 0.24));
        elements.Add(MassElement.BoxBounds(p + "-bell-core", ElementRole.Cupola, MaterialClass.WroughtIron, 2, bellCx - bellW * 0.22, bellCx + bellW * 0.22, belfryY0 + 0.30, belfryY1 - 0.30, cz - bellW * 0.22, cz + bellW * 0.22));
        elements.Add(MassElement.BoxBounds(p + "-bell-cornice", ElementRole.Beam, upperMat, 2, xBell0 - 0.12, xBell1 + 0.12, belfryY1, belfryY1 + 0.20, cz - bellW * 0.5 - 0.12, cz + bellW * 0.5 + 0.12));
        elements.Add(MassElement.Cylinder(p + "-bell-spire", ElementRole.RoofSlope, roofMat, 99, bellCx, belfryY1 + 0.18, cz, bellW * 0.68, 0.32, 3.25, 8));
        double bCupBaseY = belfryY1 + 3.40;
        elements.Add(MassElement.Dome(p + "-bell-cupola", ElementRole.Dome, domeMat, 2, bellCx, bCupBaseY, cz, 0.56, 0.96, 12, 5));
        elements.Add(MassElement.Box(p + "-bell-cross", ElementRole.Cupola, MaterialClass.WroughtIron, 2, bellCx, bCupBaseY + 1.25, cz, 0.07, 0.72, 0.07));
        elements.Add(MassElement.Box(p + "-bell-cross-h", ElementRole.Cupola, MaterialClass.WroughtIron, 2, bellCx, bCupBaseY + 1.38, cz, 0.36, 0.07, 0.07));

        double porchTopY = Math.Max(baseFloorY + 2.5, eaveY * 0.78);
        elements.Add(MassElement.BoxBounds(p + "-porch-deck", ElementRole.PorchDeck, MaterialClass.Timber, 1, 0.1, xBell0, 0.0, baseFloorY, cz - 1.5, cz + 1.5));
        elements.Add(MassElement.Cylinder(p + "-pcol1", ElementRole.Column, MaterialClass.PaintedClapboard, 1, 0.45, baseFloorY, cz - 1.25, 0.11, 0.10, porchTopY - baseFloorY, 8));
        elements.Add(MassElement.Cylinder(p + "-pcol2", ElementRole.Column, MaterialClass.PaintedClapboard, 1, 0.45, baseFloorY, cz + 1.25, 0.11, 0.10, porchTopY - baseFloorY, 8));
        double[][] porchRoof = [[cz - 1.7, porchTopY], [cz + 1.7, porchTopY], [cz, porchTopY + 1.05]];
        elements.Add(MassElement.ExtrudedPoly(p + "-porch-roof", ElementRole.PorticoRoof, roofMat, 99, "x", 0.0, xBell0 + 0.18, porchRoof));
        elements.Add(MassElement.Box(p + "-door", ElementRole.OpeningFrame, MaterialClass.Timber, 1, xBell0 - 0.02, baseFloorY + 1.10, cz, 0.18, 2.20, 1.05));

        double apseTopY = eaveY * 0.88;
        double apseHalfW = naveW * 0.36;
        double[][] apsePts =
        [
            [xNave1 - 0.15, cz - apseHalfW],
            [xNave1 + apseD * 0.58, cz - apseHalfW * 0.82],
            [xNave1 + apseD, cz],
            [xNave1 + apseD * 0.58, cz + apseHalfW * 0.82],
            [xNave1 - 0.15, cz + apseHalfW],
        ];
        elements.Add(MassElement.ExtrudedPoly(p + "-apse-wall", ElementRole.WingWall, wallMat, 1, "y", baseFloorY, apseTopY, apsePts));
        elements.Add(MassElement.Cylinder(p + "-apse-roof", ElementRole.RoofSlope, roofMat, 99, xNave1 + apseD * 0.38, apseTopY, cz, naveW * 0.38, 0.35, 1.85, 6));
        elements.Add(MassElement.Dome(p + "-apse-dome", ElementRole.Dome, domeMat, 2, xNave1 + apseD * 0.38, apseTopY + 1.80, cz, 0.56, 0.88, 12, 5));
    }
}
