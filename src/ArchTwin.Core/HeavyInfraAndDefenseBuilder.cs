namespace ArchTwin.Core;

public static class HeavyInfraAndDefenseBuilder
{
    public static void AppendHeavyInfraAndDefense(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        string kit = (input.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        if (kit is not ("timber_trestle" or "railroad_roundhouse" or "drawbridge" or "star_fort" or "mine_headframe" or "radar_observatory"))
            return;

        double w = input.WidthM, d = input.DepthM;
        double cx = w * 0.5, cz = d * 0.5;
        string p = input.BuildingId;

        if (kit == "timber_trestle")
        {
            double deckY = Math.Max(7.5, wallTopY);
            double deckW = Math.Clamp(d, 4.4, 6.2);
            double z0 = cz - deckW * 0.5, z1 = cz + deckW * 0.5, spread = deckW * 0.34;

            elements.Add(MassElement.Frustum($"{p}_tr_abw", ElementRole.Foundation, MaterialClass.Stone, 0, -1.8, 1.4, z0 - 1.2, z1 + 1.2, 0.0, -1.2, 1.1, z0 - 0.5, z1 + 0.5, deckY + 0.1));
            elements.Add(MassElement.Frustum($"{p}_tr_abe", ElementRole.Foundation, MaterialClass.Stone, 0, w - 1.4, w + 1.8, z0 - 1.2, z1 + 1.2, 0.0, w - 1.1, w + 1.2, z0 - 0.5, z1 + 0.5, deckY + 0.1));

            int bents = Math.Clamp((int)Math.Round(w / 5.4), 5, 7);
            double stepX = (w - 4.4) / Math.Max(1, bents - 1);
            int tiers = deckY >= 10.5 ? 2 : 1;

            for (int i = 0; i < bents; i++)
            {
                double bx = 2.2 + i * stepX;
                elements.Add(MassElement.BoxBounds($"{p}_tr_ft{i}", ElementRole.Foundation, MaterialClass.Stone, 0, bx - 0.45, bx + 0.45, 0.0, 0.55, z0 - spread - 0.3, z1 + spread + 0.3));
                elements.Add(MassElement.Frustum($"{p}_tr_on{i}", ElementRole.Column, MaterialClass.Log, 1, bx - 0.18, bx + 0.18, z0 - spread, z0 - spread + 0.34, 0.55, bx - 0.16, bx + 0.16, z0 + 0.15, z0 + 0.47, deckY - 0.32));
                elements.Add(MassElement.Frustum($"{p}_tr_os{i}", ElementRole.Column, MaterialClass.Log, 1, bx - 0.18, bx + 0.18, z1 + spread - 0.34, z1 + spread, 0.55, bx - 0.16, bx + 0.16, z1 - 0.47, z1 - 0.15, deckY - 0.32));
                elements.Add(MassElement.BoxBounds($"{p}_tr_in{i}", ElementRole.Column, MaterialClass.Timber, 1, bx - 0.15, bx + 0.15, 0.55, deckY - 0.32, cz - deckW * 0.20, cz - deckW * 0.20 + 0.30));
                elements.Add(MassElement.BoxBounds($"{p}_tr_is{i}", ElementRole.Column, MaterialClass.Timber, 1, bx - 0.15, bx + 0.15, 0.55, deckY - 0.32, cz + deckW * 0.20 - 0.30, cz + deckW * 0.20));
                elements.Add(MassElement.BoxBounds($"{p}_tr_cap{i}", ElementRole.Beam, MaterialClass.Timber, 1, bx - 0.22, bx + 0.22, deckY - 0.32, deckY, z0 - 0.25, z1 + 0.25));

                for (int t = 1; t <= tiers; t++)
                {
                    double gy = 0.55 + (deckY - 0.9) * t / (tiers + 1.0);
                    double pad = spread * (1.0 - (double)t / (tiers + 1.0));
                    elements.Add(MassElement.BoxBounds($"{p}_tr_g{i}_{t}", ElementRole.Beam, MaterialClass.Timber, 1, bx - 0.26, bx + 0.26, gy - 0.14, gy + 0.14, z0 - pad, z1 + pad));
                }

                if (i < bents - 1)
                {
                    double nx = bx + stepX, yLo = deckY * 0.34, yHi = deckY - 0.65;
                    elements.Add(MassElement.ExtrudedPoly($"{p}_tr_dn{i}", ElementRole.BridgeTruss, MaterialClass.Timber, 1, "z", z0 + 0.10, z0 + 0.34,
                        [[bx + 0.1, yLo], [nx - 0.1, yHi], [nx - 0.1, yHi + 0.28], [bx + 0.1, yLo + 0.28]]));
                    elements.Add(MassElement.ExtrudedPoly($"{p}_tr_ds{i}", ElementRole.BridgeTruss, MaterialClass.Timber, 1, "z", z1 - 0.34, z1 - 0.10,
                        [[bx + 0.1, yHi], [nx - 0.1, yLo], [nx - 0.1, yLo + 0.28], [bx + 0.1, yHi + 0.28]]));
                }
            }

            elements.Add(MassElement.BoxBounds($"{p}_tr_strn", ElementRole.Beam, MaterialClass.Timber, 2, -1.1, w + 1.1, deckY, deckY + 0.42, cz - 1.15, cz - 0.65));
            elements.Add(MassElement.BoxBounds($"{p}_tr_strs", ElementRole.Beam, MaterialClass.Timber, 2, -1.1, w + 1.1, deckY, deckY + 0.42, cz + 0.65, cz + 1.15));
            int ties = Math.Clamp((int)Math.Round(w / 1.45), 14, 24);
            for (int t = 0; t < ties; t++)
            {
                double tx = -0.8 + t * (w + 1.6) / Math.Max(1, ties - 1);
                elements.Add(MassElement.BoxBounds($"{p}_tr_tie{t}", ElementRole.FloorSlab, MaterialClass.Log, 2, tx - 0.14, tx + 0.14, deckY + 0.42, deckY + 0.62, z0 + 0.25, z1 - 0.25));
            }
            elements.Add(MassElement.BoxBounds($"{p}_tr_rn", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, -1.2, w + 1.2, deckY + 0.62, deckY + 0.80, cz - 0.82, cz - 0.68));
            elements.Add(MassElement.BoxBounds($"{p}_tr_rs", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, -1.2, w + 1.2, deckY + 0.62, deckY + 0.80, cz + 0.68, cz + 0.82));
        }
        else if (kit == "railroad_roundhouse")
        {
            double pitR = Math.Clamp(Math.Min(w, d) * 0.24, 4.8, 7.2);
            double innerR = pitR + 4.2, outerR = innerR + Math.Clamp(Math.Min(w, d) * 0.30, 6.2, 8.8);
            double stallH = Math.Clamp(wallTopY, 5.2, 7.0);
            double ox = cx, oz = cz + pitR * 0.55;

            elements.Add(MassElement.Cylinder($"{p}_rh_pitf", ElementRole.Foundation, MaterialClass.Concrete, 0, ox, 0.0, oz, pitR + 0.65, pitR + 0.65, 0.30, 20));
            for (int s = 0; s < 16; s++)
            {
                double a = (2.0 * Math.PI * s) / 16.0;
                double yaw = Math.Atan2(Math.Cos(a), Math.Sin(a)) * 180.0 / Math.PI;
                double segLen = 2.0 * (pitR + 0.35) * Math.Sin(Math.PI / 16.0) + 0.16;
                elements.Add(MassElement.Box($"{p}_rh_rim{s}", ElementRole.Foundation, MaterialClass.Stone, 0, ox + (pitR + 0.35) * Math.Cos(a), 0.62, oz + (pitR + 0.35) * Math.Sin(a), segLen, 0.64, 0.52, yaw));
            }
            elements.Add(MassElement.Cylinder($"{p}_rh_piv", ElementRole.Column, MaterialClass.WroughtIron, 1, ox, 0.30, oz, 0.75, 0.65, 0.55, 12));
            elements.Add(MassElement.Box($"{p}_rh_ttdk", ElementRole.FloorSlab, MaterialClass.Timber, 1, ox, 0.92, oz, pitR * 1.92, 0.28, 2.35, 18.0));
            elements.Add(MassElement.Box($"{p}_rh_ttgn", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, ox, 1.42, oz, pitR * 1.92, 0.95, 0.24, 18.0));
            elements.Add(MassElement.Box($"{p}_rh_ttgs", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, ox, 1.42, oz, pitR * 1.92, 0.95, 0.24, 18.0));

            int stalls = 6;
            double angStart = -152.0 * Math.PI / 180.0, stepA = (124.0 * Math.PI / 180.0) / stalls;
            string wallMat = string.IsNullOrWhiteSpace(input.LowerWallMaterial) ? MaterialClass.Brick : input.LowerWallMaterial;

            for (int i = 0; i < stalls; i++)
            {
                double a0 = angStart + i * stepA, a1 = a0 + stepA, am = (a0 + a1) * 0.5;
                double radialD = outerR - innerR, yawDeg = Math.Atan2(Math.Cos(am), Math.Sin(am)) * 180.0 / Math.PI;
                double[][] wedge = [[ox + innerR * Math.Cos(a0), oz + innerR * Math.Sin(a0)], [ox + outerR * Math.Cos(a0), oz + outerR * Math.Sin(a0)], [ox + outerR * Math.Cos(a1), oz + outerR * Math.Sin(a1)], [ox + innerR * Math.Cos(a1), oz + innerR * Math.Sin(a1)]];
                elements.Add(MassElement.ExtrudedPoly($"{p}_rh_sl{i}", ElementRole.FloorSlab, MaterialClass.Concrete, 0, "y", 0.0, 0.45, wedge));
                elements.Add(MassElement.Box($"{p}_rh_bw{i}", ElementRole.ExteriorWall, wallMat, 1, ox + outerR * Math.Cos(am), 0.45 + stallH * 0.5, oz + outerR * Math.Sin(am), 2.0 * outerR * Math.Sin(stepA * 0.5) + 0.35, stallH, 0.45, yawDeg));
                elements.Add(MassElement.Box($"{p}_rh_lin{i}", ElementRole.Beam, MaterialClass.Limestone, 1, ox + innerR * Math.Cos(am), stallH - 0.35, oz + innerR * Math.Sin(am), 2.0 * innerR * Math.Sin(stepA * 0.5) + 0.20, 1.15, 0.42, yawDeg));
                elements.Add(MassElement.ExtrudedPoly($"{p}_rh_rf{i}", ElementRole.RoofSlope, MaterialClass.Slate, 99, "y", stallH, stallH + 0.65, wedge));

                double m0 = innerR + radialD * 0.32, m1 = innerR + radialD * 0.66;
                double[][] mon = [[ox + m0 * Math.Cos(a0 + 0.01), oz + m0 * Math.Sin(a0 + 0.01)], [ox + m1 * Math.Cos(a0 + 0.01), oz + m1 * Math.Sin(a0 + 0.01)], [ox + m1 * Math.Cos(a1 - 0.01), oz + m1 * Math.Sin(a1 - 0.01)], [ox + m0 * Math.Cos(a1 - 0.01), oz + m0 * Math.Sin(a1 - 0.01)]];
                elements.Add(MassElement.ExtrudedPoly($"{p}_rh_mn{i}", ElementRole.Cupola, MaterialClass.Glass, 99, "y", stallH + 0.65, stallH + 1.85, mon));
                elements.Add(MassElement.Cylinder($"{p}_rh_sk{i}", ElementRole.Chimney, MaterialClass.WroughtIron, 99, ox + (outerR - 1.5) * Math.Cos(am), stallH + 0.65, oz + (outerR - 1.5) * Math.Sin(am), 0.30, 0.24, 2.6, 10));
                elements.Add(MassElement.Box($"{p}_rh_tk{i}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, ox + (pitR + 2.2) * Math.Cos(am), 0.52, oz + (pitR + 2.2) * Math.Sin(am), 0.22, 0.16, 4.4, yawDeg));
            }
            for (int i = 0; i <= stalls; i++)
            {
                double a = angStart + i * stepA, yawR = Math.Atan2(Math.Cos(a), Math.Sin(a)) * 180.0 / Math.PI;
                if (i == 0 || i == stalls)
                    elements.Add(MassElement.Box($"{p}_rh_ew{i}", ElementRole.ExteriorWall, wallMat, 1, ox + (innerR + outerR) * 0.5 * Math.Cos(a), 0.45 + stallH * 0.5, oz + (innerR + outerR) * 0.5 * Math.Sin(a), 0.45, stallH, outerR - innerR, yawR));
                else
                    elements.Add(MassElement.Box($"{p}_rh_col{i}", ElementRole.Column, wallMat, 1, ox + innerR * Math.Cos(a), 0.45 + stallH * 0.5, oz + innerR * Math.Sin(a), 0.55, stallH, 0.55, yawR));
            }
        }
        else if (kit == "drawbridge")
        {
            double deckY = Math.Max(4.2, wallTopY), deckW = Math.Clamp(d, 6.2, 8.8);
            double z0 = cz - deckW * 0.5, z1 = cz + deckW * 0.5, pL = w * 0.26, pR = w * 0.78;

            elements.Add(MassElement.Frustum($"{p}_db_pl", ElementRole.Foundation, MaterialClass.Concrete, 0, pL - 3.2, pL + 2.6, z0 - 1.5, z1 + 2.8, 0.0, pL - 2.6, pL + 2.2, z0 - 0.8, z1 + 2.5, deckY));
            elements.Add(MassElement.Frustum($"{p}_db_pr", ElementRole.Foundation, MaterialClass.Concrete, 0, pR - 1.8, pR + 2.2, z0 - 1.2, z1 + 1.2, 0.0, pR - 1.4, pR + 1.8, z0 - 0.6, z1 + 0.6, deckY));
            elements.Add(MassElement.Frustum($"{p}_db_abe", ElementRole.Foundation, MaterialClass.Stone, 0, w - 1.8, w + 0.4, z0 - 0.6, z1 + 0.6, 0.0, w - 1.4, w + 0.2, z0 - 0.3, z1 + 0.3, deckY));
            elements.Add(MassElement.Frustum($"{p}_db_abw", ElementRole.Foundation, MaterialClass.Stone, 0, -0.4, 1.8, z0 - 0.6, z1 + 0.6, 0.0, -0.2, 1.4, z0 - 0.3, z1 + 0.3, deckY));
            elements.Add(MassElement.BoxBounds($"{p}_db_appw", ElementRole.FloorSlab, MaterialClass.Concrete, 1, 0.0, pL + 1.4, deckY, deckY + 0.45, z0, z1));
            elements.Add(MassElement.BoxBounds($"{p}_db_appe", ElementRole.FloorSlab, MaterialClass.Concrete, 1, pR - 1.0, w, deckY, deckY + 0.45, z0, z1));
            elements.Add(MassElement.BoxBounds($"{p}_db_ohw", ElementRole.Tower, MaterialClass.Limestone, 2, pL - 2.2, pL + 0.6, deckY + 0.45, deckY + 6.4, z1 - 0.2, z1 + 2.4));
            elements.Add(MassElement.BoxBounds($"{p}_db_ohg", ElementRole.OpeningFrame, MaterialClass.Glass, 2, pL - 1.9, pL + 0.3, deckY + 4.4, deckY + 5.7, z1 - 0.32, z1 + 2.52));
            elements.Add(MassElement.Frustum($"{p}_db_ohr", ElementRole.RoofSlope, MaterialClass.CopperPatina, 99, pL - 2.5, pL + 0.9, z1 - 0.5, z1 + 2.7, deckY + 6.4, pL - 1.4, pL - 0.2, z1 + 0.6, z1 + 1.6, deckY + 8.0));

            double twrTop = deckY + 8.6;
            foreach (var (tag, tz) in new[] { ("n", z0 + 0.35), ("s", z1 - 0.35) })
            {
                elements.Add(MassElement.BoxBounds($"{p}_db_tc1{tag}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, pL - 2.2, pL - 1.5, deckY + 0.45, twrTop, tz - 0.32, tz + 0.32));
                elements.Add(MassElement.BoxBounds($"{p}_db_tc2{tag}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, pL + 0.6, pL + 1.3, deckY + 0.45, twrTop, tz - 0.32, tz + 0.32));
                elements.Add(MassElement.BoxBounds($"{p}_db_tbm{tag}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, pL - 2.4, pL + 1.5, twrTop - 0.6, twrTop + 0.2, tz - 0.34, tz + 0.34));
            }
            elements.Add(MassElement.BoxBounds($"{p}_db_cw", ElementRole.Beam, MaterialClass.Concrete, 2, pL - 3.6, pL - 0.6, deckY + 4.6, deckY + 7.6, z0 + 0.65, z1 - 0.65));

            double px0 = pL + 1.2, py0 = deckY + 0.55, leafL = Math.Max(11.0, (pR - pL) * 0.92);
            double ang = 34.0 * Math.PI / 180.0, ca = Math.Cos(ang), sa = Math.Sin(ang), nx = -sa, ny = ca, trH = 3.2;
            elements.Add(MassElement.ExtrudedPoly($"{p}_db_leaf", ElementRole.FloorSlab, MaterialClass.Metal, 2, "z", z0 + 0.15, z1 - 0.15,
                [[px0, py0], [px0 + leafL * ca, py0 + leafL * sa], [px0 + leafL * ca + 0.42 * nx, py0 + leafL * sa + 0.42 * ny], [px0 + 0.42 * nx, py0 + 0.42 * ny]]));

            foreach (var (tag, tz0, tz1) in new[] { ("n", z0 + 0.10, z0 + 0.44), ("s", z1 - 0.44, z1 - 0.10) })
            {
                elements.Add(MassElement.ExtrudedPoly($"{p}_db_tc{tag}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, "z", tz0, tz1,
                    [[px0 + trH * nx, py0 + trH * ny], [px0 + leafL * ca + 1.15 * nx, py0 + leafL * sa + 1.15 * ny], [px0 + leafL * ca + 1.50 * nx, py0 + leafL * sa + 1.50 * ny], [px0 + (trH + 0.40) * nx, py0 + (trH + 0.40) * ny]]));
                for (int k = 0; k <= 4; k++)
                {
                    double f0 = k / 4.0, h0 = trH * (1.0 - f0 * 0.60);
                    double qx0 = px0 + f0 * leafL * ca, qy0 = py0 + f0 * leafL * sa;
                    elements.Add(MassElement.ExtrudedPoly($"{p}_db_vp{tag}{k}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, "z", tz0, tz1,
                        [[qx0 - 0.14 * ca, qy0 - 0.14 * sa], [qx0 + 0.14 * ca, qy0 + 0.14 * sa], [qx0 + 0.14 * ca + h0 * nx, qy0 + 0.14 * sa + h0 * ny], [qx0 - 0.14 * ca + h0 * nx, qy0 - 0.14 * sa + h0 * ny]]));
                    if (k < 4)
                    {
                        double f1 = (k + 1) / 4.0, h1 = trH * (1.0 - f1 * 0.60);
                        double qx1 = px0 + f1 * leafL * ca, qy1 = py0 + f1 * leafL * sa;
                        elements.Add(MassElement.ExtrudedPoly($"{p}_db_dg{tag}{k}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, "z", tz0 + 0.04, tz1 - 0.04,
                            [[qx0, qy0 + 0.20 * ny], [qx1 + h1 * nx, qy1 + h1 * ny], [qx1 + (h1 - 0.26) * nx, qy1 + (h1 - 0.26) * ny], [qx0 + 0.26 * ca, qy0 + 0.26 * sa]]));
                    }
                }
            }
        }
        else if (kit == "star_fort")
        {
            int sides = 5;
            double outerR = Math.Clamp(Math.Min(w, d) * 0.36, 9.0, 13.5), wallH = Math.Clamp(wallTopY, 5.2, 7.6);
            string wallMat = string.IsNullOrWhiteSpace(input.LowerWallMaterial) ? MaterialClass.Stone : input.LowerWallMaterial;
            elements.Add(MassElement.Cylinder($"{p}_sf_base", ElementRole.Foundation, MaterialClass.Stone, 0, cx, 0.0, cz, outerR * 1.56, outerR * 1.48, 0.55, sides, -90.0));

            for (int i = 0; i < sides; i++)
            {
                double a0 = -Math.PI * 0.5 + (2.0 * Math.PI * i) / sides, am = a0 + Math.PI / sides;
                double vx = cx + outerR * Math.Cos(a0), vz = cz + outerR * Math.Sin(a0);
                double mx = cx + (outerR * Math.Cos(Math.PI / sides)) * Math.Cos(am), mz = cz + (outerR * Math.Cos(Math.PI / sides)) * Math.Sin(am);
                double segLen = 2.0 * outerR * Math.Sin(Math.PI / sides) - 1.2, yawDeg = Math.Atan2(Math.Cos(am), Math.Sin(am)) * 180.0 / Math.PI;
                elements.Add(MassElement.Box($"{p}_sf_cw{i}", ElementRole.ExteriorWall, wallMat, 1, mx, 0.55 + wallH * 0.5, mz, segLen, wallH, 2.6, yawDeg));
                elements.Add(MassElement.Box($"{p}_sf_par{i}", ElementRole.Balustrade, MaterialClass.Limestone, 2, mx + 0.85 * Math.Cos(am), 0.55 + wallH + 0.55, mz + 0.85 * Math.Sin(am), segLen, 1.10, 0.65, yawDeg));

                double rx = Math.Cos(a0), rz = Math.Sin(a0), tx = -rz, tz = rx, bTip = outerR * 0.52, bFlank = outerR * 0.26;
                double[][] bastion =
                [
                    [vx - tx * (bFlank * 0.72) - rx * 1.2, vz - tz * (bFlank * 0.72) - rz * 1.2],
                    [vx - tx * bFlank + rx * (bTip * 0.36), vz - tz * bFlank + rz * (bTip * 0.36)],
                    [vx + rx * bTip, vz + rz * bTip],
                    [vx + tx * bFlank + rx * (bTip * 0.36), vz + tz * bFlank + rz * (bTip * 0.36)],
                    [vx + tx * (bFlank * 0.72) - rx * 1.2, vz + tz * (bFlank * 0.72) - rz * 1.2],
                ];
                elements.Add(MassElement.ExtrudedPoly($"{p}_sf_bs{i}", ElementRole.Tower, wallMat, 1, "y", 0.55, 0.55 + wallH + 0.35, bastion));
                double turX = vx + rx * (bTip * 0.78), turZ = vz + rz * (bTip * 0.78);
                elements.Add(MassElement.Cylinder($"{p}_sf_bt{i}", ElementRole.Cupola, MaterialClass.Limestone, 2, turX, 0.55 + wallH + 0.35, turZ, 0.95, 1.05, 2.35, 10));
                elements.Add(MassElement.Dome($"{p}_sf_bd{i}", ElementRole.Dome, MaterialClass.CopperPatina, 99, turX, 0.55 + wallH + 2.70, turZ, 1.08, 1.15, 10, 4));
                elements.Add(MassElement.Box($"{p}_sf_cn{i}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, vx + rx * (bTip * 0.45) + tx * (bFlank * 0.58), 0.55 + wallH + 0.65, vz + rz * (bTip * 0.45) + tz * (bFlank * 0.58), 0.34, 0.34, 2.35, Math.Atan2(rx, rz) * 180.0 / Math.PI));
            }
            double magW = outerR * 0.62, magD = outerR * 0.40;
            elements.Add(MassElement.BoxBounds($"{p}_sf_mag", ElementRole.WingWall, MaterialClass.WarmPlaster, 1, cx - magW * 0.5, cx + magW * 0.5, 0.55, 0.55 + wallH * 0.72, cz - magD * 0.5, cz + magD * 0.5));
            elements.Add(MassElement.Frustum($"{p}_sf_magr", ElementRole.WingRoof, MaterialClass.Terracotta, 99, cx - magW * 0.55, cx + magW * 0.55, cz - magD * 0.55, cz + magD * 0.55, 0.55 + wallH * 0.72, cx - magW * 0.25, cx + magW * 0.25, cz - 0.1, cz + 0.1, 0.55 + wallH * 0.72 + 1.85));
        }
        else if (kit == "mine_headframe")
        {
            double towerH = Math.Max(14.5, wallTopY), tx = w * 0.42, tz = cz, baseH = 2.8, topH = 1.15;
            elements.Add(MassElement.BoxBounds($"{p}_mh_col", ElementRole.Foundation, MaterialClass.Concrete, 0, tx - baseH - 0.8, tx + baseH + 0.8, 0.0, 0.85, tz - baseH - 0.8, tz + baseH + 0.8));

            (double sx, double sz)[] corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
            for (int c = 0; c < 4; c++)
            {
                double bx = tx + corners[c].sx * baseH, bz = tz + corners[c].sz * baseH, ux = tx + corners[c].sx * topH, uz = tz + corners[c].sz * topH;
                elements.Add(MassElement.Frustum($"{p}_mh_leg{c}", ElementRole.Column, MaterialClass.WroughtIron, 1, bx - 0.22, bx + 0.22, bz - 0.22, bz + 0.22, 0.85, ux - 0.18, ux + 0.18, uz - 0.18, uz + 0.18, towerH));
            }
            for (int lv = 1; lv <= 3; lv++)
            {
                double f = lv / 4.0, y = 0.85 + (towerH - 0.85) * f, r = baseH + (topH - baseH) * f;
                elements.Add(MassElement.BoxBounds($"{p}_mh_gn{lv}", ElementRole.Beam, MaterialClass.WroughtIron, 1, tx - r, tx + r, y - 0.14, y + 0.14, tz - r - 0.14, tz - r + 0.14));
                elements.Add(MassElement.BoxBounds($"{p}_mh_gs{lv}", ElementRole.Beam, MaterialClass.WroughtIron, 1, tx - r, tx + r, y - 0.14, y + 0.14, tz + r - 0.14, tz + r + 0.14));
                elements.Add(MassElement.BoxBounds($"{p}_mh_gw{lv}", ElementRole.Beam, MaterialClass.WroughtIron, 1, tx - r - 0.14, tx - r + 0.14, y - 0.14, y + 0.14, tz - r, tz + r));
                elements.Add(MassElement.BoxBounds($"{p}_mh_ge{lv}", ElementRole.Beam, MaterialClass.WroughtIron, 1, tx + r - 0.14, tx + r + 0.14, y - 0.14, y + 0.14, tz - r, tz + r));
            }

            double hoistX = Math.Max(1.0, tx - towerH * 0.56);
            double[][] backstay = [[hoistX, 0.85], [tx - topH, towerH - 0.45], [tx - topH, towerH + 0.10], [hoistX + 0.55, 0.85]];
            elements.Add(MassElement.ExtrudedPoly($"{p}_mh_bsn", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, "z", tz - topH - 0.22, tz - topH + 0.22, backstay));
            elements.Add(MassElement.ExtrudedPoly($"{p}_mh_bss", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 1, "z", tz + topH - 0.22, tz + topH + 0.22, backstay));
            elements.Add(MassElement.BoxBounds($"{p}_mh_plat", ElementRole.FloorSlab, MaterialClass.Metal, 2, tx - topH - 0.55, tx + topH + 0.55, towerH, towerH + 0.35, tz - topH - 0.55, tz + topH + 0.55));

            var wheelPoly = new double[12][];
            for (int k = 0; k < 12; k++)
                wheelPoly[k] = [tx + 1.95 * Math.Cos(2.0 * Math.PI * k / 12.0), towerH + 2.20 + 1.95 * Math.Sin(2.0 * Math.PI * k / 12.0)];
            elements.Add(MassElement.ExtrudedPoly($"{p}_mh_shv", ElementRole.Tower, MaterialClass.BarnRed, 99, "z", tz - 0.22, tz + 0.22, wheelPoly));

            elements.Add(MassElement.BoxBounds($"{p}_mh_hh", ElementRole.WingWall, MaterialClass.Brick, 1, Math.Max(0.0, hoistX - 3.6), hoistX + 0.8, 0.0, 4.2, tz - 2.6, tz + 2.6));
            elements.Add(MassElement.Frustum($"{p}_mh_hhr", ElementRole.WingRoof, MaterialClass.Slate, 99, Math.Max(0.0, hoistX - 3.8), hoistX + 1.0, tz - 2.8, tz + 2.8, 4.2, Math.Max(0.2, hoistX - 3.4), hoistX + 0.6, tz - 0.1, tz + 0.1, 5.8));
            double binX0 = tx + baseH + 0.4, binX1 = Math.Max(binX0 + 6.5, w - 0.4), binMid = (binX0 + binX1) * 0.58;
            elements.Add(MassElement.BoxBounds($"{p}_mh_bn1", ElementRole.ExteriorWall, MaterialClass.Metal, 1, binX0, binX1, 2.2, 8.0, tz - 3.2, tz + 3.2));
            elements.Add(MassElement.BoxBounds($"{p}_mh_bn2", ElementRole.ExteriorWall, MaterialClass.Metal, 2, binX0, binMid, 8.0, 11.2, tz - 2.6, tz + 2.6));
            elements.Add(MassElement.Frustum($"{p}_mh_bnr", ElementRole.RoofSlope, MaterialClass.Slate, 99, binX0 - 0.2, binMid + 0.2, tz - 2.8, tz + 2.8, 11.2, binX0 + 0.2, binMid - 0.2, tz - 0.15, tz + 0.15, 13.0));
            elements.Add(MassElement.ExtrudedPoly($"{p}_mh_cht", ElementRole.WingWall, MaterialClass.Timber, 2, "z", tz - 1.15, tz + 1.15, [[tx + 0.2, 10.6], [binX0 + 0.4, 8.8], [binX0 + 0.4, 10.2], [tx + 0.2, 12.0]]));
            elements.Add(MassElement.BoxBounds($"{p}_mh_bl1", ElementRole.Column, MaterialClass.Concrete, 0, binX0 + 0.2, binX0 + 0.9, 0.0, 2.2, tz - 3.0, tz + 3.0));
            elements.Add(MassElement.BoxBounds($"{p}_mh_bl2", ElementRole.Column, MaterialClass.Concrete, 0, binX1 - 0.9, binX1 - 0.2, 0.0, 2.2, tz - 3.0, tz + 3.0));
        }
        else if (kit == "radar_observatory")
        {
            double domeR = Math.Clamp(Math.Min(w, d) * 0.22, 3.6, 5.4), drumH = Math.Clamp(wallTopY * 0.62, 5.2, 7.8), gantryH = Math.Max(15.5, wallTopY + 7.5);
            double dx = w * 0.34, gx = w * 0.76, gh = 1.55;

            elements.Add(MassElement.Frustum($"{p}_ro_pad", ElementRole.Foundation, MaterialClass.Concrete, 0, 0.0, w, 0.0, d, 0.0, 1.2, w - 1.2, 1.0, d - 1.0, 1.35));
            elements.Add(MassElement.Cylinder($"{p}_ro_drm", ElementRole.Tower, MaterialClass.Concrete, 1, dx, 1.35, cz, domeR + 0.2, domeR, drumH, 16));
            elements.Add(MassElement.Cylinder($"{p}_ro_rng", ElementRole.Beam, MaterialClass.Metal, 2, dx, 1.35 + drumH, cz, domeR + 0.26, domeR + 0.26, 0.45, 16));
            elements.Add(MassElement.Dome($"{p}_ro_dom", ElementRole.Dome, MaterialClass.PaintedClapboard, 99, dx, 1.80 + drumH, cz, domeR + 0.05, domeR * 0.96, 18, 6));
            elements.Add(MassElement.BoxBounds($"{p}_ro_slt", ElementRole.OpeningFrame, MaterialClass.WroughtIron, 99, dx - 0.42, dx + 0.42, 1.80 + drumH, 1.80 + drumH + domeR * 0.72, cz + domeR * 0.32, cz + domeR + 0.14));
            elements.Add(MassElement.BoxBounds($"{p}_ro_bnk", ElementRole.WingWall, MaterialClass.Concrete, 1, dx + domeR * 0.72, gx - 2.6, 1.35, 4.6, cz - 3.0, cz + 3.0));
            elements.Add(MassElement.BoxBounds($"{p}_ro_win", ElementRole.OpeningFrame, MaterialClass.Glass, 1, dx + domeR * 0.90, gx - 2.9, 3.1, 4.1, cz + 2.88, cz + 3.12));

            (double sx, double sz)[] gLegs = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
            for (int c = 0; c < 4; c++)
                elements.Add(MassElement.BoxBounds($"{p}_ro_gl{c}", ElementRole.BridgeTruss, MaterialClass.BarnRed, 1, gx + gLegs[c].sx * gh - 0.18, gx + gLegs[c].sx * gh + 0.18, 1.35, 1.35 + gantryH, cz + gLegs[c].sz * gh - 0.18, cz + gLegs[c].sz * gh + 0.18));
            for (int lv = 1; lv <= 4; lv++)
            {
                double py = 1.35 + gantryH * lv / 4.2;
                elements.Add(MassElement.BoxBounds($"{p}_ro_gp{lv}", ElementRole.FloorSlab, MaterialClass.Metal, 2, gx - gh - 0.35, gx + gh + 0.35, py, py + 0.24, cz - gh - 0.35, cz + gh + 0.35));
                if (lv >= 2)
                    elements.Add(MassElement.BoxBounds($"{p}_ro_arm{lv}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, gx - gh - 4.2, gx - gh, py + 0.15, py + 0.62, cz - 0.32, cz + 0.32));
            }
            elements.Add(MassElement.Cylinder($"{p}_ro_ant", ElementRole.Cupola, MaterialClass.Metal, 99, gx, 1.35 + gantryH, cz, 0.22, 0.08, 3.6, 8));
            elements.Add(MassElement.Dome($"{p}_ro_dsh", ElementRole.Dome, MaterialClass.PaintedClapboard, 99, gx, 1.35 + gantryH + 0.2, cz, 1.75, 0.72, 14, 4));
        }
    }
}
