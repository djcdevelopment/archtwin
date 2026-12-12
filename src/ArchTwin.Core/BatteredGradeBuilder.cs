namespace ArchTwin.Core;

public static class BatteredGradeBuilder
{
    public static void AppendBatteredGrade(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        var s = input.Extravagant;
        if (s is null || (!s.HasBatteredGrade && !s.HasCornerButtresses))
            return;

        double w = input.WidthM, d = input.DepthM;
        string p = input.BuildingId;
        string baseMat = input.LowerWallMaterial is MaterialClass.Stone or MaterialClass.Limestone or MaterialClass.Brick or MaterialClass.Concrete
            ? input.LowerWallMaterial : MaterialClass.Stone;
        string butMat = input.LowerWallMaterial is MaterialClass.WarmPlaster or MaterialClass.Brick or MaterialClass.Limestone or MaterialClass.Stone
            ? input.LowerWallMaterial : MaterialClass.Stone;

        if (s.HasBatteredGrade)
        {
            elements.Add(MassElement.Frustum(p + "_bg_t0", ElementRole.Foundation, MaterialClass.Stone, 0,
                -1.10, w + 1.10, -1.10, d + 1.10, -0.55,
                -0.75, w + 0.75, -0.75, d + 0.75, 0.0));
            double batTopY = Math.Max(baseFloorY + 0.55, Math.Min(wallTopY * 0.30, baseFloorY + 1.15));
            elements.Add(MassElement.Frustum(p + "_bg_p1", ElementRole.Foundation, baseMat, 0,
                -0.65, w + 0.65, -0.65, d + 0.65, 0.0,
                -0.05, w + 0.05, -0.05, d + 0.05, batTopY));

            double stepH = (baseFloorY + 0.55) / 4.0;
            double stepD = 0.40;
            double sw = Math.Min(1.6, w * 0.28);
            for (int i = 0; i < 4; i++)
            {
                double yTop = -0.55 + (i + 1) * stepH;
                double zOuter = d + 1.90 - i * stepD;
                double zInner = d + 0.25;
                elements.Add(MassElement.BoxBounds(p + $"_bg_st{i}", ElementRole.Stair, MaterialClass.Stone, 1,
                    w * 0.5 - sw, w * 0.5 + sw, -0.55, yTop, zInner, zOuter));
            }
        }

        if (s.HasCornerButtresses && !s.HasFortBastion)
        {
            double butTopY = Math.Max(baseFloorY + 1.8, wallTopY * 0.85);
            double[] cornersX = [0.0, w, 0.0, w];
            double[] cornersZ = [0.0, 0.0, d, d];
            for (int i = 0; i < 4; i++)
            {
                double cx = cornersX[i], cz = cornersZ[i];
                double oX0 = cx == 0.0 ? -0.80 : w - 0.40;
                double oX1 = cx == 0.0 ? 0.40 : w + 0.80;
                double oZ0 = cz == 0.0 ? -0.80 : d - 0.40;
                double oZ1 = cz == 0.0 ? 0.40 : d + 0.80;
                double tX0 = cx == 0.0 ? -0.22 : w - 0.30;
                double tX1 = cx == 0.0 ? 0.30 : w + 0.22;
                double tZ0 = cz == 0.0 ? -0.22 : d - 0.30;
                double tZ1 = cz == 0.0 ? 0.30 : d + 0.22;
                elements.Add(MassElement.Frustum(p + $"_bt{i}", ElementRole.ExteriorWall, butMat, 1,
                    oX0, oX1, oZ0, oZ1, 0.0, tX0, tX1, tZ0, tZ1, butTopY));
            }
            if (w >= 14.0)
            {
                double mx = w * 0.5;
                elements.Add(MassElement.Frustum(p + "_btN", ElementRole.ExteriorWall, butMat, 1,
                    mx - 0.65, mx + 0.65, -0.80, 0.15, 0.0, mx - 0.35, mx + 0.35, -0.22, 0.15, butTopY));
                if (!s.HasOrnateArcade && !input.HasPortico && !input.HasPorch)
                    elements.Add(MassElement.Frustum(p + "_btS", ElementRole.ExteriorWall, butMat, 1,
                        mx - 0.65, mx + 0.65, d - 0.15, d + 0.80, 0.0, mx - 0.35, mx + 0.35, d - 0.15, d + 0.22, butTopY));
            }
        }
    }
}
