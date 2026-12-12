namespace ArchTwin.Core;

public static class LandmarksAndPropsBuilder
{
    public static void AppendLandmarksAndProps(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        string kit = (input.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        if (kit is not ("obelisk" or "triumphal_arch" or "gazebo_pavilion" or "pueblo_terraces" or "historic_ship" or "timber_pier"))
            return;

        double w = input.WidthM, d = input.DepthM;
        double cx = w * 0.5, cz = d * 0.5;
        string p = input.BuildingId;

        if (kit == "obelisk")
        {
            double shaftH = Math.Max(18.0, wallTopY);
            double baseR = Math.Clamp(Math.Min(w, d) * 0.24, 1.4, 2.6);
            double topR = baseR * 0.62;

            elements.Add(MassElement.BoxBounds($"{p}_ob_b1", ElementRole.Foundation, MaterialClass.Limestone, 0, cx - baseR * 2.0, cx + baseR * 2.0, 0.0, 0.45, cz - baseR * 2.0, cz + baseR * 2.0));
            elements.Add(MassElement.BoxBounds($"{p}_ob_b2", ElementRole.Foundation, MaterialClass.Limestone, 0, cx - baseR * 1.45, cx + baseR * 1.45, 0.45, 1.10, cz - baseR * 1.45, cz + baseR * 1.45));
            elements.Add(MassElement.Frustum($"{p}_ob_sh", ElementRole.Tower, MaterialClass.Limestone, 1, cx - baseR, cx + baseR, cz - baseR, cz + baseR, 1.10, cx - topR, cx + topR, cz - topR, cz + topR, 1.10 + shaftH));
            elements.Add(MassElement.Frustum($"{p}_ob_cap", ElementRole.RoofSlope, MaterialClass.Limestone, 99, cx - topR, cx + topR, cz - topR, cz + topR, 1.10 + shaftH, cx - 0.04, cx + 0.04, cz - 0.04, cz + 0.04, 1.10 + shaftH + topR * 2.4));
        }
        else if (kit == "triumphal_arch")
        {
            double archH = Math.Max(7.5, wallTopY);
            double archD = Math.Clamp(d, 3.2, 6.0);
            double clearHalf = Math.Clamp(w * 0.22, 1.8, 3.6);
            double springY = archH * 0.52;
            double archRise = Math.Min(clearHalf * 0.92, archH - springY - 0.75);

            elements.Add(MassElement.BoxBounds($"{p}_ta_pl", ElementRole.Foundation, MaterialClass.Stone, 0, 0.0, cx - clearHalf + 0.15, 0.0, 0.50, -0.2, archD + 0.2));
            elements.Add(MassElement.BoxBounds($"{p}_ta_pr", ElementRole.Foundation, MaterialClass.Stone, 0, cx + clearHalf - 0.15, w, 0.0, 0.50, -0.2, archD + 0.2));
            elements.Add(MassElement.BoxBounds($"{p}_ta_wl", ElementRole.ExteriorWall, MaterialClass.Limestone, 1, 0.2, cx - clearHalf, 0.50, archH, 0.0, archD));
            elements.Add(MassElement.BoxBounds($"{p}_ta_wr", ElementRole.ExteriorWall, MaterialClass.Limestone, 1, cx + clearHalf, w - 0.2, 0.50, archH, 0.0, archD));

            var archProf = new double[9][];
            archProf[0] = [cx + clearHalf + 0.05, archH];
            archProf[1] = [cx - clearHalf - 0.05, archH];
            archProf[2] = [cx - clearHalf - 0.05, springY];
            for (int k = 0; k < 5; k++)
                archProf[3 + k] = [cx + clearHalf * 0.94 * Math.Cos(Math.PI - k * Math.PI / 4.0), springY + archRise * Math.Sin(k * Math.PI / 4.0)];
            archProf[8] = [cx + clearHalf + 0.05, springY];
            elements.Add(MassElement.ExtrudedPoly($"{p}_ta_arch", ElementRole.Arch, MaterialClass.Limestone, 1, "z", 0.0, archD, archProf));

            elements.Add(MassElement.BoxBounds($"{p}_ta_cor", ElementRole.Beam, MaterialClass.Limestone, 2, -0.35, w + 0.35, archH, archH + 0.55, -0.35, archD + 0.35));
            elements.Add(MassElement.BoxBounds($"{p}_ta_att", ElementRole.ExteriorWall, MaterialClass.Limestone, 2, 0.45, w - 0.45, archH + 0.55, archH + 2.20, 0.20, archD - 0.20));
        }
        else if (kit == "gazebo_pavilion")
        {
            double rad = Math.Clamp(Math.Min(w, d) * 0.44, 2.8, 5.2);
            double deckY = Math.Max(0.65, baseFloorY);
            double eaveY = deckY + Math.Clamp(wallTopY - deckY, 2.8, 3.8);

            elements.Add(MassElement.Cylinder($"{p}_gz_fnd", ElementRole.Foundation, MaterialClass.Stone, 0, cx, 0.0, cz, rad + 0.12, rad + 0.10, deckY - 0.14, 8, 22.5));
            elements.Add(MassElement.Cylinder($"{p}_gz_dk", ElementRole.PorchDeck, MaterialClass.Timber, 1, cx, deckY - 0.14, cz, rad + 0.06, rad + 0.06, 0.14, 8, 22.5));

            for (int st = 0; st < 3; st++)
            {
                double sh = deckY / 3.0;
                elements.Add(MassElement.BoxBounds($"{p}_gz_st{st}", ElementRole.Stair, MaterialClass.Timber, 1, cx - 0.95, cx + 0.95, 0.0, (st + 1) * sh, cz + rad - 0.15, cz + rad + 0.95 - st * 0.30));
            }

            double colR = rad - 0.24;
            for (int i = 0; i < 8; i++)
            {
                double a = (i + 0.5) * Math.PI / 4.0;
                double vx = cx + Math.Cos(a) * colR;
                double vz = cz + Math.Sin(a) * colR;
                elements.Add(MassElement.Cylinder($"{p}_gz_c{i}", ElementRole.Column, MaterialClass.PaintedClapboard, 1, vx, deckY, vz, 0.12, 0.10, eaveY - deckY, 10));
            }

            double edgeLen = 2.0 * colR * Math.Sin(Math.PI / 8.0) - 0.24;
            double edgeR = colR * Math.Cos(Math.PI / 8.0);
            for (int i = 0; i < 8; i++)
            {
                double midAng = i * Math.PI / 4.0;
                if (i == 2) continue; // South front stair opening (+Z)
                double mx = cx + Math.Cos(midAng) * edgeR;
                double mz = cz + Math.Sin(midAng) * edgeR;
                double yawDeg = Math.Atan2(Math.Cos(midAng), Math.Sin(midAng)) * 180.0 / Math.PI;
                elements.Add(MassElement.Box($"{p}_gz_b{i}", ElementRole.Balustrade, MaterialClass.PaintedClapboard, 1, mx, deckY + 0.48, mz, Math.Max(0.4, edgeLen), 0.85, 0.12, yawDeg));
            }

            elements.Add(MassElement.Cylinder($"{p}_gz_r1", ElementRole.RoofSlope, MaterialClass.CopperPatina, 99, cx, eaveY, cz, rad + 0.48, rad * 0.52, 1.35, 8, 22.5));
            elements.Add(MassElement.Cylinder($"{p}_gz_r2", ElementRole.RoofSlope, MaterialClass.CopperPatina, 99, cx, eaveY + 1.35, cz, rad * 0.52, 0.08, 1.45, 8, 22.5));
            elements.Add(MassElement.Cylinder($"{p}_gz_fin", ElementRole.Cupola, MaterialClass.CopperPatina, 99, cx, eaveY + 2.75, cz, 0.18, 0.04, 0.75, 8));
        }
        else if (kit == "pueblo_terraces")
        {
            const string adobeMat = MaterialClass.WarmPlaster;
            elements.Add(MassElement.Frustum($"{p}_pb_pl", ElementRole.Foundation, MaterialClass.Stone, 0, -1.2, w + 1.2, -1.2, d + 1.2, -0.55, -0.1, w + 0.1, -0.1, d + 0.1, 0.45));
            elements.Add(MassElement.BoxBounds($"{p}_pb_t1", ElementRole.ExteriorWall, adobeMat, 1, 0.0, w, 0.45, 3.25, 0.0, d));
            elements.Add(MassElement.BoxBounds($"{p}_pb_t2", ElementRole.ExteriorWall, adobeMat, 2, w * 0.14, w * 0.86, 3.25, 6.05, 0.4, d * 0.68));
            elements.Add(MassElement.BoxBounds($"{p}_pb_t3", ElementRole.ExteriorWall, adobeMat, 3, w * 0.28, w * 0.72, 6.05, 8.55, 0.6, d * 0.42));

            int vCount = Math.Clamp((int)Math.Round(w / 2.4), 6, 10);
            for (int i = 0; i < vCount; i++)
            {
                double vx = 1.0 + i * (w - 2.0) / Math.Max(1, vCount - 1);
                elements.Add(MassElement.BoxBounds($"{p}_pb_v1_{i}", ElementRole.Beam, MaterialClass.Log, 1, vx - 0.10, vx + 0.10, 2.85, 3.05, d - 0.2, d + 0.65));
                if (vx > w * 0.18 && vx < w * 0.82)
                    elements.Add(MassElement.BoxBounds($"{p}_pb_v2_{i}", ElementRole.Beam, MaterialClass.Log, 2, vx - 0.10, vx + 0.10, 5.65, 5.85, d * 0.68 - 0.2, d * 0.68 + 0.65));
            }
            elements.Add(MassElement.Box($"{p}_pb_lad1", ElementRole.Stair, MaterialClass.Log, 1, w * 0.34, 2.05, d + 0.55, 0.65, 3.5, 0.14, 0.0));
            elements.Add(MassElement.Box($"{p}_pb_lad2", ElementRole.Stair, MaterialClass.Log, 2, w * 0.62, 4.75, d * 0.68 + 0.45, 0.65, 3.3, 0.14, 0.0));

            double kivaR = Math.Clamp(Math.Min(w, d) * 0.16, 1.8, 3.0);
            elements.Add(MassElement.Cylinder($"{p}_pb_kiva", ElementRole.Tower, MaterialClass.Stone, 1, w * 0.78, 0.0, d + kivaR + 0.8, kivaR, kivaR, 1.65, 16));
        }
        else if (kit == "historic_ship")
        {
            double hullL = Math.Max(22.0, w);
            double beam = Math.Clamp(d, 5.5, 9.5);
            double hullH = Math.Clamp(wallTopY, 3.8, 5.6);
            const double cy = 0.90;

            for (int c = 0; c < 5; c++)
            {
                double bx = hullL * (0.14 + c * 0.18);
                elements.Add(MassElement.BoxBounds($"{p}_sh_cr{c}", ElementRole.Foundation, MaterialClass.Stone, 0, bx - 0.45, bx + 0.45, 0.0, cy, cz - beam * 0.26, cz + beam * 0.26));
            }

            double[][] hullPlan =
            [
                [hullL, cz],
                [hullL * 0.80, cz + beam * 0.44],
                [hullL * 0.50, cz + beam * 0.50],
                [hullL * 0.08, cz + beam * 0.38],
                [0.0, cz + beam * 0.26],
                [0.0, cz - beam * 0.26],
                [hullL * 0.08, cz - beam * 0.38],
                [hullL * 0.50, cz - beam * 0.50],
                [hullL * 0.80, cz - beam * 0.44],
            ];
            elements.Add(MassElement.ExtrudedPoly($"{p}_sh_hull", ElementRole.ExteriorWall, MaterialClass.Timber, 1, "y", cy, cy + hullH, hullPlan));
            elements.Add(MassElement.BoxBounds($"{p}_sh_qd", ElementRole.FloorSlab, MaterialClass.PaintedClapboard, 2, 0.4, hullL * 0.24, cy + hullH, cy + hullH + 1.45, cz - beam * 0.26, cz + beam * 0.26));
            elements.Add(MassElement.BoxBounds($"{p}_sh_dh", ElementRole.WingWall, MaterialClass.PaintedClapboard, 2, hullL * 0.36, hullL * 0.62, cy + hullH, cy + hullH + 1.55, cz - beam * 0.22, cz + beam * 0.22));
            elements.Add(MassElement.BoxBounds($"{p}_sh_bn", ElementRole.Balustrade, MaterialClass.Timber, 2, hullL * 0.10, hullL * 0.80, cy + hullH, cy + hullH + 0.72, cz - beam * 0.42, cz - beam * 0.36));
            elements.Add(MassElement.BoxBounds($"{p}_sh_bs", ElementRole.Balustrade, MaterialClass.Timber, 2, hullL * 0.10, hullL * 0.80, cy + hullH, cy + hullH + 0.72, cz + beam * 0.36, cz + beam * 0.42));

            (double fx, double mh)[] masts = [(0.24, 13.5), (0.50, 16.5), (0.76, 12.5)];
            for (int m = 0; m < 3; m++)
            {
                double mx = hullL * masts[m].fx;
                double mh = masts[m].mh;
                elements.Add(MassElement.Cylinder($"{p}_sh_m{m}", ElementRole.Tower, MaterialClass.Timber, 2, mx, cy + hullH, cz, 0.28, 0.11, mh, 10));
                double yL = cy + hullH + mh * 0.42, yU = cy + hullH + mh * 0.74;
                elements.Add(MassElement.BoxBounds($"{p}_sh_yl{m}", ElementRole.Beam, MaterialClass.Timber, 2, mx - 0.12, mx + 0.12, yL, yL + 0.22, cz - beam * 0.82, cz + beam * 0.82));
                elements.Add(MassElement.BoxBounds($"{p}_sh_yu{m}", ElementRole.Beam, MaterialClass.Timber, 2, mx - 0.10, mx + 0.10, yU, yU + 0.18, cz - beam * 0.56, cz + beam * 0.56));
            }
            elements.Add(MassElement.BoxBounds($"{p}_sh_bow", ElementRole.Beam, MaterialClass.Timber, 2, hullL - 1.5, hullL + 5.2, cy + hullH + 0.2, cy + hullH + 0.52, cz - 0.16, cz + 0.16));
        }
        else if (kit == "timber_pier")
        {
            double deckY = Math.Max(1.6, baseFloorY);
            int colsX = Math.Clamp((int)Math.Round(w / 3.8), 5, 8);
            double stepX = (w - 0.8) / Math.Max(1, colsX - 1);
            double[] rowZs = [0.45, cz, d - 0.45];
            for (int ix = 0; ix < colsX; ix++)
            {
                double px = 0.4 + ix * stepX;
                for (int rz = 0; rz < 3; rz++)
                    elements.Add(MassElement.Cylinder($"{p}_tp_p_{ix}_{rz}", ElementRole.Column, MaterialClass.Log, 0, px, 0.0, rowZs[rz], 0.19, 0.18, deckY, 8));
                elements.Add(MassElement.BoxBounds($"{p}_tp_cap_{ix}", ElementRole.Beam, MaterialClass.Timber, 1, px - 0.16, px + 0.16, deckY - 0.22, deckY, 0.1, d - 0.1));
            }

            elements.Add(MassElement.BoxBounds($"{p}_tp_dk", ElementRole.FloorSlab, MaterialClass.Timber, 1, -0.2, w + 0.2, deckY, deckY + 0.26, 0.0, d));
            for (int b = 0; b < 3; b++)
            {
                double bx = w * (0.28 + b * 0.28);
                elements.Add(MassElement.Cylinder($"{p}_tp_bn{b}", ElementRole.Balustrade, MaterialClass.WroughtIron, 1, bx, deckY + 0.26, 0.35, 0.16, 0.18, 0.62, 10));
                elements.Add(MassElement.Cylinder($"{p}_tp_bs{b}", ElementRole.Balustrade, MaterialClass.WroughtIron, 1, bx, deckY + 0.26, d - 0.35, 0.16, 0.18, 0.62, 10));
            }

            double shedX = Math.Max(4.2, w * 0.32), shedTop = deckY + 3.45;
            elements.Add(MassElement.BoxBounds($"{p}_tp_shw", ElementRole.WingWall, MaterialClass.BarnRed, 1, 0.4, shedX, deckY + 0.26, shedTop, 0.9, d - 0.9));
            double[][] shedRoof = [[0.5, shedTop], [d - 0.5, shedTop], [cz, shedTop + 1.45]];
            elements.Add(MassElement.ExtrudedPoly($"{p}_tp_shr", ElementRole.WingRoof, MaterialClass.Metal, 99, "x", 0.1, shedX + 0.3, shedRoof));
        }
    }
}
