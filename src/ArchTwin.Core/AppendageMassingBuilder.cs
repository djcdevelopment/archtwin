namespace ArchTwin.Core;

public static class AppendageMassingBuilder
{
    public static void AppendWingsAndPortico(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        if (input.SecondaryWing is null && !input.HasPortico && !input.HasPorch)
        {
            return;
        }

        if (input.SecondaryWing is { } wing && wing.WidthM >= 2.0 && wing.DepthM >= 2.0)
        {
            AppendSecondaryWing(elements, input, wing, baseFloorY, wallTopY);
        }

        if (input.HasPortico)
        {
            AppendClassicalPortico(elements, input, baseFloorY, wallTopY);
        }
        else if (input.HasPorch)
        {
            AppendSimplePorch(elements, input, baseFloorY, wallTopY);
        }
    }

    private static void AppendSecondaryWing(List<MassElement> elements, MassingFootprintInput input, WingInput wing, double baseFloorY, double wallTopY)
    {
        string side = wing.Side.Trim().ToLowerInvariant();
        double minX, maxX, minZ, maxZ;
        bool isEastOrWest = side is "east" or "west";

        if (side == "east")
        {
            minX = input.WidthM;
            maxX = input.WidthM + wing.WidthM;
            minZ = (input.DepthM - wing.DepthM) * 0.5;
            maxZ = minZ + wing.DepthM;
        }
        else if (side == "west")
        {
            maxX = 0.0;
            minX = -wing.WidthM;
            minZ = (input.DepthM - wing.DepthM) * 0.5;
            maxZ = minZ + wing.DepthM;
        }
        else if (side == "north")
        {
            maxZ = 0.0;
            minZ = -wing.DepthM;
            minX = (input.WidthM - wing.WidthM) * 0.5;
            maxX = minX + wing.WidthM;
        }
        else
        {
            return;
        }

        double wTopY = baseFloorY + Math.Clamp(wing.EaveHeightM, 2.2, Math.Max(2.2, wallTopY - baseFloorY));
        double wallT = 0.24;
        string prov = input.BuildingId;

        // Floor slab
        double slabMinY = Math.Max(0, baseFloorY - 0.22);
        double slabMaxY = Math.Max(0.22, baseFloorY);
        elements.Add(MassElement.BoxBounds(
            $"{input.BuildingId}-wing-floor", ElementRole.FloorSlab, MaterialClass.Stone, 1,
            minX, maxX, slabMinY, slabMaxY, minZ, maxZ, prov));

        // 3 exterior walls (skip face touching main building)
        if (isEastOrWest)
        {
            // East/West wing: skip the face at X=0 (east) or X=WidthM (west) that touches main building
            if (side == "east")
            {
                // Skip west wall (at minX = input.WidthM, touching main building east face)
                // North wall
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-n", ElementRole.WingWall, wing.WallMaterial, 1,
                    minX, maxX, baseFloorY, wTopY, minZ, minZ + wallT, prov));
                // South wall
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-s", ElementRole.WingWall, wing.WallMaterial, 1,
                    minX, maxX, baseFloorY, wTopY, maxZ - wallT, maxZ, prov));
                // East wall (outer)
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-e", ElementRole.WingWall, wing.WallMaterial, 1,
                    maxX - wallT, maxX, baseFloorY, wTopY, minZ, maxZ, prov));
            }
            else // west
            {
                // Skip east wall (at maxX = 0, touching main building west face)
                // North wall
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-n", ElementRole.WingWall, wing.WallMaterial, 1,
                    minX, maxX, baseFloorY, wTopY, minZ, minZ + wallT, prov));
                // South wall
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-s", ElementRole.WingWall, wing.WallMaterial, 1,
                    minX, maxX, baseFloorY, wTopY, maxZ - wallT, maxZ, prov));
                // West wall (outer)
                elements.Add(MassElement.BoxBounds(
                    $"{input.BuildingId}-wing-wall-w", ElementRole.WingWall, wing.WallMaterial, 1,
                    minX, minX + wallT, baseFloorY, wTopY, minZ, maxZ, prov));
            }
        }
        else // north
        {
            // Skip south wall (at maxZ = 0, touching main building north face)
            // West wall
            elements.Add(MassElement.BoxBounds(
                $"{input.BuildingId}-wing-wall-w", ElementRole.WingWall, wing.WallMaterial, 1,
                minX, minX + wallT, baseFloorY, wTopY, minZ, maxZ, prov));
            // East wall
            elements.Add(MassElement.BoxBounds(
                $"{input.BuildingId}-wing-wall-e", ElementRole.WingWall, wing.WallMaterial, 1,
                maxX - wallT, maxX, baseFloorY, wTopY, minZ, maxZ, prov));
            // North wall (outer)
            elements.Add(MassElement.BoxBounds(
                $"{input.BuildingId}-wing-wall-n", ElementRole.WingWall, wing.WallMaterial, 1,
                minX, maxX, baseFloorY, wTopY, minZ, minZ + wallT, prov));
        }

        // Wing roof
        string roofMode = wing.RoofMode.Trim().ToLowerInvariant();
        if (roofMode == "gable")
        {
            double peakY = wTopY + Math.Min(wing.WidthM, wing.DepthM) * 0.28;
            double roofT = 0.20;

            if (isEastOrWest)
            {
                double cx = (minX + maxX) * 0.5;
                double cz = (minZ + maxZ) * 0.5;
                double halfSpan = (isEastOrWest ? (side == "east" ? maxX - minX : maxX - minX) : (maxX - minX)) * 0.5;

                // Gable slopes along Z axis (extrude along Z)
                // Profile in [X, Y] space extruded along Z
                // Left slope: from eave at minZ side up to peak
                double[][] leftProfile =
                [
                    [minX, wTopY],
                    [cx, peakY],
                    [cx, peakY + roofT],
                    [minX, wTopY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-left", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "z", minZ, maxZ, leftProfile, prov));

                // Right slope: from peak down to eave at maxZ side
                double[][] rightProfile =
                [
                    [cx, peakY],
                    [maxX, wTopY],
                    [maxX, wTopY + roofT],
                    [cx, peakY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-right", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "z", minZ, maxZ, rightProfile, prov));
            }
            else // north
            {
                double cx = (minX + maxX) * 0.5;
                double cz = (minZ + maxZ) * 0.5;

                // Gable slopes along X axis (extrude along X)
                // Profile in [Z, Y] space extruded along X
                double[][] leftProfile =
                [
                    [minZ, wTopY],
                    [cz, peakY],
                    [cz, peakY + roofT],
                    [minZ, wTopY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-left", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "x", minX, maxX, leftProfile, prov));

                double[][] rightProfile =
                [
                    [cz, peakY],
                    [maxZ, wTopY],
                    [maxZ, wTopY + roofT],
                    [cz, peakY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-right", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "x", minX, maxX, rightProfile, prov));
            }

            // Outer gable end triangle
            if (isEastOrWest)
            {
                double outerX = side == "east" ? maxX : minX;
                double innerX = side == "east" ? minX : maxX;
                double cx = (minX + maxX) * 0.5;
                double cz = (minZ + maxZ) * 0.5;

                // Triangle at the outer end: extrude along X (thin slab)
                // Profile in [Z, Y]
                double[][] gableEndProfile =
                [
                    [minZ, wTopY],
                    [maxZ, wTopY],
                    [cz, peakY]
                ];
                double triMinX = side == "east" ? maxX - wallT : minX;
                double triMaxX = side == "east" ? maxX : minX + wallT;
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-gable-end", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "x", triMinX, triMaxX, gableEndProfile, prov));
            }
            else // north
            {
                double outerZ = minZ;
                double cx = (minX + maxX) * 0.5;
                double cz = (minZ + maxZ) * 0.5;

                // Triangle at the outer end (north): extrude along Z (thin slab)
                // Profile in [X, Y]
                double[][] gableEndProfile =
                [
                    [minX, wTopY],
                    [maxX, wTopY],
                    [cx, peakY]
                ];
                double triMinZ = minZ;
                double triMaxZ = minZ + wallT;
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-gable-end", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "z", triMinZ, triMaxZ, gableEndProfile, prov));
            }
        }
        else // shed roof
        {
            double roofT = 0.20;
            double overhang = 0.25;
            double highY = wTopY + 1.0;
            double lowY = wTopY;

            if (isEastOrWest)
            {
                // Shed slopes away from main wall
                // For east wing: high at minX (main wall side), low at maxX + overhang
                // For west wing: high at maxX (main wall side), low at minX - overhang
                double mainSideX, outerSideX;
                if (side == "east")
                {
                    mainSideX = minX;
                    outerSideX = maxX + overhang;
                }
                else
                {
                    mainSideX = maxX;
                    outerSideX = minX - overhang;
                }

                // Extrude along Z, profile in [X, Y]
                double[][] shedProfile =
                [
                    [mainSideX, highY],
                    [outerSideX, lowY],
                    [outerSideX, lowY + roofT],
                    [mainSideX, highY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-shed", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "z", minZ, maxZ, shedProfile, prov));
            }
            else // north
            {
                // High at maxZ (main wall side), low at minZ - overhang
                double mainSideZ = maxZ;
                double outerSideZ = minZ - overhang;

                // Extrude along X, profile in [Z, Y]
                double[][] shedProfile =
                [
                    [mainSideZ, highY],
                    [outerSideZ, lowY],
                    [outerSideZ, lowY + roofT],
                    [mainSideZ, highY + roofT]
                ];
                elements.Add(MassElement.ExtrudedPoly(
                    $"{input.BuildingId}-wing-roof-shed", ElementRole.WingRoof, input.RoofMaterial, 99,
                    "x", minX, maxX, shedProfile, prov));
            }
        }
    }

    private static void AppendClassicalPortico(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        string prov = input.BuildingId;
        double doorX = input.Openings.FirstOrDefault(o =>
            o.WallSide.Equals("south", StringComparison.OrdinalIgnoreCase) &&
            o.Kind.Equals("door", StringComparison.OrdinalIgnoreCase))?.CenterU ?? (input.WidthM * 0.5);

        double hw = Math.Clamp(input.WidthM * 0.28, 2.2, 3.6);
        double frontZ = input.DepthM + 2.4;
        double colZ = frontZ - 0.22;
        double deckTop = Math.Max(0.24, baseFloorY);
        double porticoTopY = Math.Min(wallTopY, deckTop + 4.2);

        // Deck
        elements.Add(MassElement.BoxBounds(
            $"{prov}-portico-deck", ElementRole.PorchDeck, MaterialClass.Stone, 1,
            doorX - hw, doorX + hw, 0, deckTop, input.DepthM, frontZ, prov));

        // 4 Classical Stone Columns (entasis cylindrical shafts + plinth base + capital abacus)
        double[] colXs = [doorX - hw + 0.30, doorX - hw * 0.35, doorX + hw * 0.35, doorX + hw - 0.30];
        double colH = Math.Max(0.4, porticoTopY - deckTop);
        double capH = Math.Min(0.14, colH * 0.08);
        for (int i = 0; i < colXs.Length; i++)
        {
            double cx = colXs[i];
            elements.Add(MassElement.BoxBounds(
                $"{prov}-portico-base-{i}", ElementRole.Column, MaterialClass.Limestone, 1,
                cx - 0.20, cx + 0.20, deckTop, deckTop + capH, colZ - 0.20, colZ + 0.20, prov));
            elements.Add(MassElement.Cylinder(
                $"{prov}-portico-col-{i}", ElementRole.Column, MaterialClass.Limestone, 1,
                cx, deckTop + capH, colZ, 0.165, 0.140, Math.Max(0.2, colH - capH * 2.0), 14, 0.0, prov));
            elements.Add(MassElement.BoxBounds(
                $"{prov}-portico-cap-{i}", ElementRole.Column, MaterialClass.Limestone, 1,
                cx - 0.19, cx + 0.19, porticoTopY - capH, porticoTopY, colZ - 0.19, colZ + 0.19, prov));
        }

        // Entablature beams
        double beamH = 0.28;
        // Front beam at colZ
        elements.Add(MassElement.BoxBounds(
            $"{prov}-portico-beam-front", ElementRole.Beam, MaterialClass.Timber, 1,
            doorX - hw, doorX + hw, porticoTopY, porticoTopY + beamH, colZ - 0.14, colZ + 0.14, prov));
        // Left side beam
        elements.Add(MassElement.BoxBounds(
            $"{prov}-portico-beam-left", ElementRole.Beam, MaterialClass.Timber, 1,
            doorX - hw, doorX - hw + 0.14, porticoTopY, porticoTopY + beamH, input.DepthM, colZ + 0.14, prov));
        // Right side beam
        elements.Add(MassElement.BoxBounds(
            $"{prov}-portico-beam-right", ElementRole.Beam, MaterialClass.Timber, 1,
            doorX + hw - 0.14, doorX + hw, porticoTopY, porticoTopY + beamH, input.DepthM, colZ + 0.14, prov));

        // Triangular Pediment & Roof
        double[][] pedimentProfile =
        [
            [doorX - hw - 0.2, porticoTopY + 0.28],
            [doorX + hw + 0.2, porticoTopY + 0.28],
            [doorX, porticoTopY + 1.55]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            $"{prov}-portico-pediment", ElementRole.PorticoRoof, input.RoofMaterial, 99,
            "z", input.DepthM, frontZ + 0.25, pedimentProfile, prov));

        // Entry steps: 3 solid boxes stepping down from frontZ to frontZ + 0.90
        double stepDepth = 0.30;
        double stepRise = deckTop / 3.0;
        for (int i = 0; i < 3; i++)
        {
            double stepZ = frontZ + i * stepDepth;
            double stepTopY = deckTop - i * stepRise;
            double stepBotY = Math.Max(0, stepTopY - stepRise);
            elements.Add(MassElement.BoxBounds(
                $"{prov}-portico-step-{i}", ElementRole.Stair, MaterialClass.Stone, 1,
                doorX - hw * 0.6, doorX + hw * 0.6, stepBotY, stepTopY, stepZ, stepZ + stepDepth, prov));
        }
    }

    private static void AppendSimplePorch(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        string prov = input.BuildingId;
        double frontZ = input.DepthM + 2.0;
        double colZ = frontZ - 0.20;
        double deckTop = Math.Max(0.24, baseFloorY);
        double porchTopY = Math.Min(wallTopY, deckTop + 3.5);
        double hw = Math.Clamp(input.WidthM * 0.22, 1.8, 3.0);
        double cx = input.WidthM * 0.5;

        // Porch Deck
        elements.Add(MassElement.BoxBounds(
            $"{prov}-porch-deck", ElementRole.PorchDeck, MaterialClass.Stone, 1,
            cx - hw, cx + hw, 0, deckTop, input.DepthM, frontZ, prov));

        // 3 Turned Wood Porch Columns
        double[] colXs = [cx - hw + 0.25, cx, cx + hw - 0.25];
        double postMat = input.UpperWallMaterial == MaterialClass.PaintedClapboard ? 1 : 0;
        string colMat = postMat > 0 ? MaterialClass.PaintedClapboard : MaterialClass.Timber;
        for (int i = 0; i < colXs.Length; i++)
        {
            double px = colXs[i];
            elements.Add(MassElement.Cylinder(
                $"{prov}-porch-col-{i}", ElementRole.Column, colMat, 1,
                px, deckTop, colZ, 0.11, 0.095, Math.Max(0.2, porchTopY - deckTop), 10, 0.0, prov));
        }

        // Beam
        double beamH = 0.22;
        elements.Add(MassElement.BoxBounds(
            $"{prov}-porch-beam", ElementRole.Beam, MaterialClass.Timber, 1,
            cx - hw, cx + hw, porchTopY, porchTopY + beamH, colZ - 0.10, colZ + 0.10, prov));

        // Sloped PorticoRoof (ExtrudedPoly along "x")
        // Profile in [Z, Y]: slopes from high at main wall (input.DepthM) down to low at frontZ + overhang
        double roofT = 0.15;
        double overhang = 0.20;
        double highY = porchTopY + beamH;
        double lowY = porchTopY + 0.10;
        double[][] roofProfile =
        [
            [input.DepthM, highY],
            [frontZ + overhang, lowY],
            [frontZ + overhang, lowY + roofT],
            [input.DepthM, highY + roofT]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            $"{prov}-porch-roof", ElementRole.PorticoRoof, input.RoofMaterial, 99,
            "x", cx - hw - 0.15, cx + hw + 0.15, roofProfile, prov));

        // Entry steps: 2 steps stepping down from frontZ to frontZ + 0.60
        double stepDepth = 0.30;
        double stepRise = deckTop / 2.0;
        for (int i = 0; i < 2; i++)
        {
            double stepZ = frontZ + i * stepDepth;
            double stepTopY = deckTop - i * stepRise;
            double stepBotY = Math.Max(0, stepTopY - stepRise);
            elements.Add(MassElement.BoxBounds(
                $"{prov}-porch-step-{i}", ElementRole.Stair, MaterialClass.Stone, 1,
                cx - hw * 0.5, cx + hw * 0.5, stepBotY, stepTopY, stepZ, stepZ + stepDepth, prov));
        }
    }
}
