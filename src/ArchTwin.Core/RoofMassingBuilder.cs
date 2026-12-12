namespace ArchTwin.Core;

public static class RoofMassingBuilder
{
    public static void AppendRoofAndDormers(List<MassElement> elements, MassingFootprintInput input, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        double ridgeY = Math.Max(wallTopY + 0.8, input.RidgeHeightM);
        double ov = 0.35;
        double slabT = 0.22;
        double wallT = 0.28;
        string form = (input.RoofForm ?? "gable").Trim().ToLowerInvariant();
        bool alongZ = string.Equals(input.RidgeAxis, "z", StringComparison.OrdinalIgnoreCase);
        string axis = alongZ ? "z" : "x";

        if (form == "hip")
        {
            AppendHipRoof(elements, input, wallTopY, ridgeY, ov);
        }
        else if (form == "gambrel")
        {
            AppendGambrelRoof(elements, input, wallTopY, ridgeY, ov, slabT, wallT, alongZ, axis);
        }
        else
        {
            AppendGableRoof(elements, input, wallTopY, ridgeY, ov, slabT, wallT, alongZ, axis);
        }

        if (input.DormerCount > 0)
        {
            AppendDormers(elements, input, wallTopY, ridgeY, alongZ);
        }
    }

    private static void AppendHipRoof(List<MassElement> elements, MassingFootprintInput input, double wallTopY, double ridgeY, double ov)
    {
        double baseMinX = -ov;
        double baseMaxX = input.WidthM + ov;
        double baseMinZ = -ov;
        double baseMaxZ = input.DepthM + ov;
        double topY = ridgeY;

        double inset = Math.Min(input.WidthM, input.DepthM) * 0.45;
        double topMinX = baseMinX + inset;
        double topMaxX = baseMaxX - inset;
        double topMinZ = baseMinZ + inset;
        double topMaxZ = baseMaxZ - inset;

        // Ensure top dimensions are valid (topMin < topMax - 0.16)
        if (topMaxX - topMinX < 0.16)
        {
            double cx = (baseMinX + baseMaxX) * 0.5;
            topMinX = cx - 0.08;
            topMaxX = cx + 0.08;
        }
        if (topMaxZ - topMinZ < 0.16)
        {
            double cz = (baseMinZ + baseMaxZ) * 0.5;
            topMinZ = cz - 0.08;
            topMaxZ = cz + 0.08;
        }

        elements.Add(MassElement.Frustum(
            "roof-hip", ElementRole.RoofSlope, input.RoofMaterial, 99,
            baseMinX, baseMaxX, baseMinZ, baseMaxZ, wallTopY,
            topMinX, topMaxX, topMinZ, topMaxZ, topY,
            "roof:hip"));
    }

    private static void AppendGambrelRoof(List<MassElement> elements, MassingFootprintInput input, double wallTopY, double ridgeY, double ov, double slabT, double wallT, bool alongZ, string axis)
    {
        double span = alongZ ? input.WidthM : input.DepthM;
        double mid = span * 0.5;
        double knuckleU = span * 0.22;
        double knuckleY = wallTopY + (ridgeY - wallTopY) * 0.56;

        double extrudeMin = -ov;
        double extrudeMax = alongZ ? input.DepthM + ov : input.WidthM + ov;

        // Lower-near slope
        double[][] lowerNear =
        [
            [-ov, wallTopY - slabT],
            [knuckleU, knuckleY - slabT],
            [knuckleU, knuckleY],
            [-ov, wallTopY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-lower-near", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, lowerNear, "roof:gambrel:lower-near"));

        // Upper-near slope
        double[][] upperNear =
        [
            [knuckleU, knuckleY - slabT],
            [mid, ridgeY - slabT],
            [mid, ridgeY],
            [knuckleU, knuckleY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-upper-near", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, upperNear, "roof:gambrel:upper-near"));

        // Upper-far slope
        double[][] upperFar =
        [
            [mid, ridgeY - slabT],
            [span - knuckleU, knuckleY - slabT],
            [span - knuckleU, knuckleY],
            [mid, ridgeY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-upper-far", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, upperFar, "roof:gambrel:upper-far"));

        // Lower-far slope
        double[][] lowerFar =
        [
            [span - knuckleU, knuckleY - slabT],
            [span + ov, wallTopY - slabT],
            [span + ov, wallTopY],
            [span - knuckleU, knuckleY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-lower-far", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, lowerFar, "roof:gambrel:lower-far"));

        // Gable ends (closed 5-point convex polygons)
        double[][] gableProfile =
        [
            [0, wallTopY],
            [span, wallTopY],
            [span - knuckleU, knuckleY - slabT * 0.5],
            [mid, ridgeY - slabT * 0.5],
            [knuckleU, knuckleY - slabT * 0.5]
        ];

        // Near gable end
        double gableNearMin = alongZ ? 0 : 0;
        double gableNearMax = alongZ ? wallT : wallT;
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-gable-near", ElementRole.GableEnd, input.UpperWallMaterial, 99,
            alongZ ? "z" : "x", gableNearMin, gableNearMax, gableProfile, "roof:gambrel:gable-near"));

        // Far gable end
        double gableFarMin = alongZ ? input.DepthM - wallT : input.WidthM - wallT;
        double gableFarMax = alongZ ? input.DepthM : input.WidthM;
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gambrel-gable-far", ElementRole.GableEnd, input.UpperWallMaterial, 99,
            alongZ ? "z" : "x", gableFarMin, gableFarMax, gableProfile, "roof:gambrel:gable-far"));
    }

    private static void AppendGableRoof(List<MassElement> elements, MassingFootprintInput input, double wallTopY, double ridgeY, double ov, double slabT, double wallT, bool alongZ, string axis)
    {
        double span = alongZ ? input.WidthM : input.DepthM;
        double mid = span * 0.5;

        double extrudeMin = -ov;
        double extrudeMax = alongZ ? input.DepthM + ov : input.WidthM + ov;

        // Near slope
        double[][] nearSlope =
        [
            [-ov, wallTopY - slabT],
            [mid, ridgeY - slabT],
            [mid, ridgeY],
            [-ov, wallTopY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gable-near", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, nearSlope, "roof:gable:near"));

        // Far slope
        double[][] farSlope =
        [
            [mid, ridgeY - slabT],
            [span + ov, wallTopY - slabT],
            [span + ov, wallTopY],
            [mid, ridgeY]
        ];
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gable-far", ElementRole.RoofSlope, input.RoofMaterial, 99,
            axis, extrudeMin, extrudeMax, farSlope, "roof:gable:far"));

        // Gable ends (closed triangular polygons)
        double[][] gableProfile =
        [
            [0, wallTopY],
            [span, wallTopY],
            [mid, ridgeY - slabT * 0.5]
        ];

        // Near gable end
        double gableNearMin = alongZ ? 0 : 0;
        double gableNearMax = alongZ ? wallT : wallT;
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gable-gable-near", ElementRole.GableEnd, input.UpperWallMaterial, 99,
            alongZ ? "z" : "x", gableNearMin, gableNearMax, gableProfile, "roof:gable:gable-near"));

        // Far gable end
        double gableFarMin = alongZ ? input.DepthM - wallT : input.WidthM - wallT;
        double gableFarMax = alongZ ? input.DepthM : input.WidthM;
        elements.Add(MassElement.ExtrudedPoly(
            "roof-gable-gable-far", ElementRole.GableEnd, input.UpperWallMaterial, 99,
            alongZ ? "z" : "x", gableFarMin, gableFarMax, gableProfile, "roof:gable:gable-far"));
    }

    private static void AppendDormers(List<MassElement> elements, MassingFootprintInput input, double wallTopY, double ridgeY, bool alongZ)
    {
        int count = Math.Clamp(input.DormerCount, 1, 5);
        double dW = 1.4;
        double dD = 1.5;
        double dBaseY = wallTopY + 0.25;
        double dTopY = Math.Min(ridgeY - 0.15, dBaseY + 1.45);

        // Ensure dTopY > dBaseY + 0.45
        if (dTopY <= dBaseY + 0.45)
        {
            dTopY = dBaseY + 0.45;
        }

        double longSpan = alongZ ? input.DepthM : input.WidthM;

        for (int i = 0; i < count; i++)
        {
            double u_i = (i + 1.0) * longSpan / (count + 1.0);
            double cx, cz;

            if (!alongZ)
            {
                cx = u_i;
                cz = input.DepthM * 0.72;
            }
            else
            {
                cz = u_i;
                cx = input.WidthM * 0.72;
            }

            string dormerId = $"dormer-{i}";

            // Body box
            elements.Add(MassElement.Box(
                $"{dormerId}-body", ElementRole.Dormer, input.UpperWallMaterial, 99,
                cx, (dBaseY + dTopY) * 0.5, cz,
                dW, dTopY - dBaseY, dD,
                0.0, $"dormer:{i}:body"));

            // Sloped roof box (strictly <= ridgeY - 0.05)
            double roofTopY = Math.Min(dTopY + 0.15, ridgeY - 0.05);
            elements.Add(MassElement.Box(
                $"{dormerId}-roof", ElementRole.Dormer, input.RoofMaterial, 99,
                cx, (dTopY + roofTopY) * 0.5, cz,
                dW + 0.1, roofTopY - dTopY, dD + 0.1,
                0.0, $"dormer:{i}:roof"));

            // Front window box (glass)
            double winW = dW * 0.6;
            double winH = (dTopY - dBaseY) * 0.5;
            double winY = dBaseY + (dTopY - dBaseY) * 0.3;
            elements.Add(MassElement.Box(
                $"{dormerId}-window", ElementRole.Dormer, MaterialClass.Glass, 99,
                cx, winY, cz + dD * 0.5 + 0.01,
                winW, winH, 0.02,
                0.0, $"dormer:{i}:window"));
        }
    }
}
