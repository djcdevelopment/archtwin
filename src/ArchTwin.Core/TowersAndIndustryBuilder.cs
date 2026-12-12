namespace ArchTwin.Core;

public static class TowersAndIndustryBuilder
{
    public static void AppendTowersAndIndustry(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        string kit = (input.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        if (kit is not ("water_tower" or "fire_lookout" or "windmill" or "blast_furnace" or "watermill_wheel"))
            return;

        double w = input.WidthM, d = input.DepthM;
        double cx = w * 0.5, cz = d * 0.5;
        string p = input.BuildingId;

        if (kit == "water_tower")
        {
            double legH = Math.Max(6.5, wallTopY * 0.62);
            double tankR = Math.Clamp(Math.Min(w, d) * 0.34, 2.0, 3.4);
            double tankH = Math.Clamp(tankR * 1.65, 3.6, 5.6);
            double legR = tankR * 0.72;

            (double sx, double sz)[] signs = [(-1, -1), (1, -1), (-1, 1), (1, 1)];
            for (int i = 0; i < 4; i++)
            {
                double lx = cx + signs[i].sx * legR, lz = cz + signs[i].sz * legR;
                elements.Add(MassElement.BoxBounds($"{p}_wt_f{i}", ElementRole.Foundation, MaterialClass.Stone, 0, lx - 0.38, lx + 0.38, 0.0, 0.55, lz - 0.38, lz + 0.38));
                elements.Add(MassElement.Cylinder($"{p}_wt_leg{i}", ElementRole.Column, MaterialClass.WroughtIron, 1, lx, 0.55, lz, 0.19, 0.16, legH, 10));
            }
            elements.Add(MassElement.Cylinder($"{p}_wt_riser", ElementRole.Column, MaterialClass.WroughtIron, 1, cx, 0.0, cz, 0.40, 0.38, legH + 0.6, 12));

            for (int t = 1; t <= 2; t++)
            {
                double by = 0.55 + legH * (t / 3.0);
                elements.Add(MassElement.BoxBounds($"{p}_wt_bn{t}", ElementRole.Beam, MaterialClass.WroughtIron, 1, cx - legR, cx + legR, by, by + 0.18, cz - legR - 0.09, cz - legR + 0.09));
                elements.Add(MassElement.BoxBounds($"{p}_wt_bs{t}", ElementRole.Beam, MaterialClass.WroughtIron, 1, cx - legR, cx + legR, by, by + 0.18, cz + legR - 0.09, cz + legR + 0.09));
                elements.Add(MassElement.BoxBounds($"{p}_wt_bw{t}", ElementRole.Beam, MaterialClass.WroughtIron, 1, cx - legR - 0.09, cx - legR + 0.09, by, by + 0.18, cz - legR, cz + legR));
                elements.Add(MassElement.BoxBounds($"{p}_wt_be{t}", ElementRole.Beam, MaterialClass.WroughtIron, 1, cx + legR - 0.09, cx + legR + 0.09, by, by + 0.18, cz - legR, cz + legR));
            }

            double platY = 0.55 + legH;
            elements.Add(MassElement.Cylinder($"{p}_wt_plat", ElementRole.PorchDeck, MaterialClass.Timber, 2, cx, platY, cz, tankR + 0.58, tankR + 0.58, 0.26, 16));
            elements.Add(MassElement.Cylinder($"{p}_wt_tank", ElementRole.Tower, MaterialClass.Timber, 2, cx, platY + 0.26, cz, tankR, tankR, tankH, 16));
            for (int h = 0; h < 3; h++)
            {
                double hy = platY + 0.26 + tankH * (0.20 + h * 0.30);
                elements.Add(MassElement.Cylinder($"{p}_wt_hoop{h}", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, cx, hy, cz, tankR + 0.06, tankR + 0.06, 0.10, 16));
            }
            elements.Add(MassElement.Cylinder($"{p}_wt_roof", ElementRole.RoofSlope, MaterialClass.Shingle, 99, cx, platY + 0.26 + tankH, cz, tankR + 0.42, 0.06, Math.Max(2.1, tankR * 0.95), 16));
        }
        else if (kit == "fire_lookout")
        {
            double towerH = Math.Max(12.5, wallTopY);
            double baseR = Math.Clamp(Math.Min(w, d) * 0.42, 2.4, 3.6);
            const double topR = 1.65;

            (double sx, double sz)[] signs = [(-1, -1), (1, -1), (-1, 1), (1, 1)];
            for (int i = 0; i < 4; i++)
            {
                double fx = cx + signs[i].sx * baseR, fz = cz + signs[i].sz * baseR;
                elements.Add(MassElement.BoxBounds($"{p}_fl_f{i}", ElementRole.Foundation, MaterialClass.Stone, 0, fx - 0.42, fx + 0.42, 0.0, 0.48, fz - 0.42, fz + 0.42));
            }

            for (int t = 0; t < 4; t++)
            {
                double y0 = 0.45 + t * (towerH - 0.45) / 4.0;
                double y1 = 0.45 + (t + 1) * (towerH - 0.45) / 4.0;
                double r0 = baseR + (topR - baseR) * (t / 4.0);
                double r1 = baseR + (topR - baseR) * ((t + 1) / 4.0);
                double rm = (r0 + r1) * 0.5;

                for (int i = 0; i < 4; i++)
                {
                    double lx = cx + signs[i].sx * rm, lz = cz + signs[i].sz * rm;
                    elements.Add(MassElement.BoxBounds($"{p}_fl_leg_{t}_{i}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, lx - 0.11, lx + 0.11, y0, y1, lz - 0.11, lz + 0.11));
                }
                elements.Add(MassElement.BoxBounds($"{p}_fl_hn{t}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, cx - r1, cx + r1, y1 - 0.16, y1, cz - r1 - 0.08, cz - r1 + 0.08));
                elements.Add(MassElement.BoxBounds($"{p}_fl_hs{t}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, cx - r1, cx + r1, y1 - 0.16, y1, cz + r1 - 0.08, cz + r1 + 0.08));

                double[][] diagA = [[cx - r0, y0], [cx - r0 + 0.14, y0], [cx + r1, y1], [cx + r1 - 0.14, y1]];
                double[][] diagB = [[cx + r0 - 0.14, y0], [cx + r0, y0], [cx - r1 + 0.14, y1], [cx - r1, y1]];
                elements.Add(MassElement.ExtrudedPoly($"{p}_fl_dn{t}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, "z", cz - rm - 0.06, cz - rm + 0.06, diagA));
                elements.Add(MassElement.ExtrudedPoly($"{p}_fl_ds{t}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, "z", cz + rm - 0.06, cz + rm + 0.06, diagB));

                double[][] stairProf = t % 2 == 0
                    ? [[cx - 0.85, y0], [cx - 0.55, y0], [cx + 0.85, y1], [cx + 0.55, y1]]
                    : [[cx + 0.55, y0], [cx + 0.85, y0], [cx - 0.55, y1], [cx - 0.85, y1]];
                elements.Add(MassElement.ExtrudedPoly($"{p}_fl_st{t}", ElementRole.Stair, MaterialClass.Timber, 1, "z", cz - 0.42, cz + 0.42, stairProf));
            }

            double cw = topR + 0.92;
            elements.Add(MassElement.BoxBounds($"{p}_fl_cat", ElementRole.PorchDeck, MaterialClass.Timber, 2, cx - cw, cx + cw, towerH, towerH + 0.24, cz - cw, cz + cw));
            elements.Add(MassElement.BoxBounds($"{p}_fl_rn", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, cx - cw, cx + cw, towerH + 0.92, towerH + 1.06, cz - cw, cz - cw + 0.12));
            elements.Add(MassElement.BoxBounds($"{p}_fl_rs", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, cx - cw, cx + cw, towerH + 0.92, towerH + 1.06, cz + cw - 0.12, cz + cw));
            elements.Add(MassElement.BoxBounds($"{p}_fl_rw", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, cx - cw, cx - cw + 0.12, towerH + 0.92, towerH + 1.06, cz - cw, cz + cw));
            elements.Add(MassElement.BoxBounds($"{p}_fl_re", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, cx + cw - 0.12, cx + cw, towerH + 0.92, towerH + 1.06, cz - cw, cz + cw));

            double cab = topR - 0.05;
            elements.Add(MassElement.BoxBounds($"{p}_fl_cw", ElementRole.ExteriorWall, MaterialClass.PaintedClapboard, 2, cx - cab, cx + cab, towerH + 0.24, towerH + 1.05, cz - cab, cz + cab));
            elements.Add(MassElement.BoxBounds($"{p}_fl_gl", ElementRole.Lantern, MaterialClass.Glass, 2, cx - cab + 0.06, cx + cab - 0.06, towerH + 1.05, towerH + 2.60, cz - cab + 0.06, cz + cab - 0.06));
            elements.Add(MassElement.Frustum($"{p}_fl_rf", ElementRole.RoofSlope, MaterialClass.Metal, 99, cx - cab - 0.55, cx + cab + 0.55, cz - cab - 0.55, cz + cab + 0.55, towerH + 2.60, cx - 0.18, cx + 0.18, cz - 0.18, cz + 0.18, towerH + 3.95));
        }
        else if (kit == "windmill")
        {
            double towerH = Math.Max(8.5, wallTopY);
            double rb = Math.Clamp(Math.Min(w, d) * 0.36, 2.2, 3.6);
            double rt = rb * 0.54;
            double hubY = 0.8 + towerH + 0.22;

            elements.Add(MassElement.Cylinder($"{p}_wm_pl", ElementRole.Foundation, MaterialClass.Stone, 0, cx, 0.0, cz, rb + 0.28, rb + 0.24, 0.80, 8, 22.5));
            elements.Add(MassElement.Cylinder($"{p}_wm_tw", ElementRole.Tower, MaterialClass.Shingle, 1, cx, 0.80, cz, rb, rt, towerH, 8, 22.5));
            elements.Add(MassElement.BoxBounds($"{p}_wm_dr", ElementRole.OpeningFrame, MaterialClass.Timber, 1, cx - 0.55, cx + 0.55, 0.80, 2.95, cz + rb - 0.35, cz + rb + 0.20));
            elements.Add(MassElement.BoxBounds($"{p}_wm_tail", ElementRole.Beam, MaterialClass.Timber, 1, cx - 0.14, cx + 0.14, 1.2, towerH + 0.4, cz - rb - 0.8, cz - rt + 0.2));
            elements.Add(MassElement.Dome($"{p}_wm_cap", ElementRole.Dome, MaterialClass.Shingle, 99, cx, 0.80 + towerH, cz, rt + 0.24, rt * 1.15, 12, 5));
            elements.Add(MassElement.BoxBounds($"{p}_wm_sh", ElementRole.Beam, MaterialClass.Timber, 2, cx - 0.26, cx + 0.26, hubY - 0.26, hubY + 0.26, cz + rt * 0.55, cz + rt + 1.28));

            double sailLen = Math.Max(4.8, towerH * 0.62);
            double zMin = cz + rt + 0.96, zMax = cz + rt + 1.18;
            for (int k = 0; k < 4; k++)
            {
                double ang = (45.0 + k * 90.0) * Math.PI / 180.0;
                double dx = Math.Cos(ang), dy = Math.Sin(ang);
                double nx = -dy, ny = dx;
                double x0 = cx + dx * 0.35, y0 = hubY + dy * 0.35;
                double x1 = cx + dx * sailLen, y1 = hubY + dy * sailLen;
                double[][] blade =
                [
                    [x0 + nx * 0.12, y0 + ny * 0.12],
                    [x1 + nx * 0.12, y1 + ny * 0.12],
                    [x1 - nx * 0.78, y1 - ny * 0.78],
                    [x0 - nx * 0.78, y0 - ny * 0.78],
                ];
                elements.Add(MassElement.ExtrudedPoly($"{p}_wm_sail{k}", ElementRole.BridgeTruss, MaterialClass.Timber, 2, "z", zMin, zMax, blade));
            }
        }
        else if (kit == "blast_furnace")
        {
            double stackH = Math.Max(8.5, wallTopY);
            double baseW = Math.Clamp(w * 0.52, 4.8, 7.6);
            double topW = baseW * 0.56;
            double fx = w * 0.42;

            elements.Add(MassElement.Frustum($"{p}_bf_st", ElementRole.Tower, MaterialClass.Stone, 1,
                fx - baseW * 0.5, fx + baseW * 0.5, cz - baseW * 0.5, cz + baseW * 0.5, 0.0,
                fx - topW * 0.5, fx + topW * 0.5, cz - topW * 0.5, cz + topW * 0.5, stackH));
            elements.Add(MassElement.BoxBounds($"{p}_bf_col", ElementRole.Balustrade, MaterialClass.Brick, 2,
                fx - topW * 0.54, fx + topW * 0.54, stackH, stackH + 1.15, cz - topW * 0.54, cz + topW * 0.54));
            elements.Add(MassElement.BoxBounds($"{p}_bf_hr", ElementRole.Hearth, MaterialClass.HearthMasonry, 1,
                fx - 1.15, fx + 1.15, 0.0, 2.2, cz + baseW * 0.35, cz + baseW * 0.55));

            double archW = 1.65, archBaseY = 1.75, archTopY = 3.55, archRise = 1.10;
            var archProf = new double[9][];
            archProf[0] = [fx + archW, archTopY];
            archProf[1] = [fx - archW, archTopY];
            archProf[2] = [fx - archW, archBaseY];
            for (int k = 0; k < 5; k++)
                archProf[3 + k] = [fx + archW * 0.78 * Math.Cos(Math.PI - k * Math.PI / 4.0), archBaseY + archRise * Math.Sin(k * Math.PI / 4.0)];
            archProf[8] = [fx + archW, archBaseY];
            elements.Add(MassElement.ExtrudedPoly($"{p}_bf_arch", ElementRole.Arch, MaterialClass.Stone, 1, "z", cz + baseW * 0.44, cz + baseW * 0.62, archProf));

            elements.Add(MassElement.Cylinder($"{p}_bf_ch", ElementRole.Chimney, MaterialClass.Brick, 2, w * 0.85, 0.0, cz, 1.15, 0.65, Math.Max(12.5, stackH + 4.5), 12));
            elements.Add(MassElement.BoxBounds($"{p}_bf_flue", ElementRole.Beam, MaterialClass.Brick, 1, fx + topW * 0.45, w * 0.85, 2.2, 3.6, cz - 0.55, cz + 0.55));
            elements.Add(MassElement.BoxBounds($"{p}_bf_shed", ElementRole.WingWall, MaterialClass.Brick, 1, fx - 1.8, fx + 1.8, 0.0, 3.4, cz + baseW * 0.52, cz + baseW * 0.52 + 2.4));
            elements.Add(MassElement.BoxBounds($"{p}_bf_br", ElementRole.FloorSlab, MaterialClass.Timber, 2, 0.0, fx - topW * 0.42, stackH - 0.55, stackH - 0.25, cz - 1.1, cz + 1.1));
            elements.Add(MassElement.BoxBounds($"{p}_bf_bl", ElementRole.Column, MaterialClass.Timber, 1, 0.25, 0.65, 0.0, stackH - 0.55, cz - 0.95, cz - 0.55));
            elements.Add(MassElement.BoxBounds($"{p}_bf_br2", ElementRole.Column, MaterialClass.Timber, 1, 0.25, 0.65, 0.0, stackH - 0.55, cz + 0.55, cz + 0.95));
        }
        else if (kit == "watermill_wheel")
        {
            double wy = Math.Max(2.2, baseFloorY + 1.8);
            double wz = d * 0.5;
            double wr = Math.Clamp(wallTopY * 0.44, 1.5, 2.4);

            elements.Add(MassElement.BoxBounds($"{p}_mw_pit", ElementRole.Foundation, MaterialClass.Stone, 0, w, w + 1.45, 0.0, Math.Max(0.45, baseFloorY), wz - wr - 0.5, wz + wr + 0.5));
            elements.Add(MassElement.BoxBounds($"{p}_mw_ax", ElementRole.Beam, MaterialClass.WroughtIron, 1, w - 0.30, w + 1.38, wy - 0.18, wy + 0.18, wz - 0.18, wz + 0.18));

            for (int k = 0; k < 8; k++)
            {
                double a0 = k * Math.PI / 4.0, a1 = (k + 1) * Math.PI / 4.0;
                double c0 = Math.Cos(a0), s0 = Math.Sin(a0), c1 = Math.Cos(a1), s1 = Math.Sin(a1);
                double nx = -s0, ny = c0;
                double[][] spoke =
                [
                    [wz + nx * 0.08, wy + ny * 0.08],
                    [wz + c0 * wr + nx * 0.08, wy + s0 * wr + ny * 0.08],
                    [wz + c0 * wr - nx * 0.08, wy + s0 * wr - ny * 0.08],
                    [wz - nx * 0.08, wy - ny * 0.08],
                ];
                elements.Add(MassElement.ExtrudedPoly($"{p}_mw_sp{k}", ElementRole.BridgeTruss, MaterialClass.Timber, 1, "x", w + 0.48, w + 0.82, spoke));

                double rIn = wr - 0.32;
                double[][] rim =
                [
                    [wz + c0 * rIn, wy + s0 * rIn],
                    [wz + c0 * wr, wy + s0 * wr],
                    [wz + c1 * wr, wy + s1 * wr],
                    [wz + c1 * rIn, wy + s1 * rIn],
                ];
                elements.Add(MassElement.ExtrudedPoly($"{p}_mw_rm{k}", ElementRole.BridgeTruss, MaterialClass.Timber, 1, "x", w + 0.25, w + 1.05, rim));
            }
            elements.Add(MassElement.BoxBounds($"{p}_mw_fl", ElementRole.Beam, MaterialClass.Timber, 2, w + 0.22, w + 1.08, wy + wr + 0.12, wy + wr + 0.58, 0.0, wz + 0.55));
        }
    }
}
