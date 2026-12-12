namespace ArchTwin.Core;

public static class CruciformAndBastionBuilder
{
    public static void AppendCruciformAndBastions(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        var s = input.Extravagant;
        if (s is null || (!s.HasCruciformPlan && !s.HasFortBastion))
            return;

        double w = input.WidthM;
        double d = input.DepthM;
        string p = input.BuildingId;
        double wallT = 0.28;
        double roofTop = Math.Max(wallTopY + 1.4, input.RidgeHeightM);

        if (s.HasCruciformPlan)
        {
            double trProj = Math.Clamp(w * 0.34, 2.4, 6.8);
            double trDepth = Math.Clamp(d * 0.36, 3.2, 8.5);
            double zMid = d * 0.5;
            double tz0 = zMid - trDepth * 0.5;
            double tz1 = zMid + trDepth * 0.5;
            double trEave = Math.Max(baseFloorY + 2.2, wallTopY * 0.92);
            double trRidge = trEave + Math.Max(1.2, (roofTop - wallTopY) * 0.85);

            AppendTranseptWing(elements, p, "w", -trProj, 0.20, tz0, tz1, baseFloorY, trEave, trRidge, wallT, true, input.UpperWallMaterial, input.RoofMaterial);
            AppendTranseptWing(elements, p, "e", w - 0.20, w + trProj, tz0, tz1, baseFloorY, trEave, trRidge, wallT, false, input.UpperWallMaterial, input.RoofMaterial);

            double apseR = Math.Clamp(w * 0.28, 1.8, 4.6);
            double apseH = Math.Max(2.2, trEave - baseFloorY);
            elements.Add(MassElement.Cylinder(p + "_cb_apse_f", ElementRole.Foundation, MaterialClass.Stone, 0, w * 0.5, 0.0, 0.0, apseR + 0.12, apseR + 0.12, baseFloorY, 10));
            elements.Add(MassElement.Cylinder(p + "_cb_apse_w", ElementRole.WingWall, input.UpperWallMaterial, 1, w * 0.5, baseFloorY, 0.0, apseR, apseR, apseH, 10));
            elements.Add(MassElement.Dome(p + "_cb_apse_d", ElementRole.Dome, input.RoofMaterial, 99, w * 0.5, baseFloorY + apseH, 0.0, apseR + 0.15, Math.Max(1.2, apseR * 0.65), 12, 5));

            double cupR = Math.Clamp(Math.Min(w, d) * 0.075, 0.65, 1.45);
            elements.Add(MassElement.Cylinder(p + "_cb_lan_c", ElementRole.Cupola, MaterialClass.Limestone, 99, w * 0.5, roofTop - 0.25, zMid, cupR, cupR, 1.45, 8));
            elements.Add(MassElement.Dome(p + "_cb_lan_d", ElementRole.Dome, MaterialClass.CopperPatina, 99, w * 0.5, roofTop + 1.15, zMid, cupR * 1.08, cupR * 0.85, 10, 4));
        }

        if (s.HasFortBastion)
        {
            string fortMat = input.LowerWallMaterial is MaterialClass.Stone or MaterialClass.Brick or MaterialClass.Limestone or MaterialClass.Concrete
                ? input.LowerWallMaterial : MaterialClass.Stone;

            double bR = Math.Clamp(Math.Min(w, d) * 0.14, 1.15, 2.6);
            double bH = Math.Max(4.2, wallTopY + 1.15);

            (double cx, double cz)[] corners = [(0.0, 0.0), (w, 0.0), (0.0, d), (w, d)];
            for (int i = 0; i < corners.Length; i++)
            {
                var (cx, cz) = corners[i];
                elements.Add(MassElement.Cylinder(p + "_fb_t" + i, ElementRole.Tower, fortMat, 1, cx, 0.0, cz, bR * 1.14, bR, bH, 8));
                elements.Add(MassElement.Cylinder(p + "_fb_c" + i, ElementRole.Balustrade, MaterialClass.Limestone, 2, cx, bH - 0.15, cz, bR * 1.16, bR * 1.16, 0.55, 8));
            }

            int merlonCount = Math.Clamp((int)Math.Floor(w / 2.2), 4, 10);
            double spanX = Math.Max(1.6, w - 2.0 * bR);
            double stepX = spanX / merlonCount;
            double mW = Math.Min(0.85, stepX * 0.52);
            for (int i = 0; i < merlonCount; i++)
            {
                double mx = bR + (i + 0.5) * stepX;
                elements.Add(MassElement.BoxBounds(p + "_fb_mn" + i, ElementRole.Balustrade, fortMat, 2, mx - mW * 0.5, mx + mW * 0.5, wallTopY, wallTopY + 0.72, 0.0, 0.36));
                elements.Add(MassElement.BoxBounds(p + "_fb_ms" + i, ElementRole.Balustrade, fortMat, 2, mx - mW * 0.5, mx + mW * 0.5, wallTopY, wallTopY + 0.72, d - 0.36, d));
            }

            double gateHalfW = Math.Clamp(w * 0.12, 0.95, 1.85);
            double pierW = 0.72;
            double gateArchBase = Math.Min(wallTopY - 0.95, baseFloorY + 2.45);
            double gateTopY = Math.Min(wallTopY + 0.35, gateArchBase + 1.15);
            double gx = w * 0.5;

            elements.Add(MassElement.BoxBounds(p + "_fb_gpL", ElementRole.ExteriorWall, fortMat, 1, gx - gateHalfW - pierW, gx - gateHalfW, 0.0, gateTopY, d - 0.10, d + 0.85));
            elements.Add(MassElement.BoxBounds(p + "_fb_gpR", ElementRole.ExteriorWall, fortMat, 1, gx + gateHalfW, gx + gateHalfW + pierW, 0.0, gateTopY, d - 0.10, d + 0.85));

            double archRise = Math.Min(0.75, Math.Max(0.28, gateTopY - gateArchBase - 0.22));
            double clearR = gateHalfW * 0.88;
            var archPts = new double[9][];
            archPts[0] = [gx + gateHalfW + 0.05, gateTopY];
            archPts[1] = [gx - gateHalfW - 0.05, gateTopY];
            archPts[2] = [gx - gateHalfW - 0.05, gateArchBase];
            for (int k = 0; k < 5; k++)
            {
                double ang = Math.PI - k * (Math.PI / 4.0);
                archPts[3 + k] = [gx + clearR * Math.Cos(ang), gateArchBase + archRise * Math.Sin(k * (Math.PI / 4.0))];
            }
            archPts[8] = [gx + gateHalfW + 0.05, gateArchBase];
            elements.Add(MassElement.ExtrudedPoly(p + "_fb_arch", ElementRole.Arch, MaterialClass.Limestone, 1, "z", d - 0.10, d + 0.85, archPts));
        }
    }

    private static void AppendTranseptWing(
        List<MassElement> elements, string p, string side,
        double x0, double x1, double tz0, double tz1,
        double baseFloorY, double trEave, double trRidge, double wallT,
        bool outerIsMinX, string wallMat, string roofMat)
    {
        elements.Add(MassElement.BoxBounds($"{p}_cb_fs_{side}", ElementRole.FloorSlab, MaterialClass.Stone, 1, x0, x1, 0.0, baseFloorY, tz0, tz1));
        elements.Add(MassElement.BoxBounds($"{p}_cb_wn_{side}", ElementRole.WingWall, wallMat, 1, x0, x1, baseFloorY, trEave, tz0, tz0 + wallT));
        elements.Add(MassElement.BoxBounds($"{p}_cb_ws_{side}", ElementRole.WingWall, wallMat, 1, x0, x1, baseFloorY, trEave, tz1 - wallT, tz1));
        double ox0 = outerIsMinX ? x0 : x1 - wallT;
        double ox1 = outerIsMinX ? x0 + wallT : x1;
        elements.Add(MassElement.BoxBounds($"{p}_cb_wo_{side}", ElementRole.WingWall, wallMat, 1, ox0, ox1, baseFloorY, trEave, tz0 + wallT, tz1 - wallT));

        double zMid = (tz0 + tz1) * 0.5;
        double[][] roofProfile = [[tz0 - 0.30, trEave], [tz1 + 0.30, trEave], [zMid, trRidge]];
        elements.Add(MassElement.ExtrudedPoly($"{p}_cb_wr_{side}", ElementRole.WingRoof, roofMat, 99, "x", x0 - 0.25, x1 + 0.25, roofProfile));
    }
}
