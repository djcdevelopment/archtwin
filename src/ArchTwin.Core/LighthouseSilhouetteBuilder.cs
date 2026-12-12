namespace ArchTwin.Core;

public static class LighthouseSilhouetteBuilder
{
    public static void AppendLighthouseStation(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        var s = input.Extravagant;
        if (s is null) return;
        if (!string.IsNullOrWhiteSpace(s.WorldKitKind)) return;
        string arch = (s.Archetype ?? "").Trim().ToLowerInvariant();
        if (arch != "lighthouse") return;

        double w = Math.Max(6.5, input.WidthM), d = Math.Max(6.5, input.DepthM), cz = d * 0.5;
        bool hasCottage = w >= 11.0;
        double minDim = Math.Min(w, d);
        double baseR = Math.Clamp(minDim * 0.21, 1.85, 2.95);
        double topR = Math.Max(0.85, baseR * 0.58);
        double shaftH = Math.Clamp(Math.Max(s.TowerHeightM, w * 1.40), 18.5, 31.0);
        double tx = hasCottage ? Math.Max(baseR + 1.0, w * 0.24) : w * 0.5;
        double plinthH = Math.Max(0.65, baseFloorY + 0.35);
        string domeMat = string.IsNullOrWhiteSpace(s.DomeMaterial) ? MaterialClass.WroughtIron : s.DomeMaterial;
        string p = input.BuildingId;

        elements.Add(MassElement.Cylinder(p + "_lh_plinth_lo", ElementRole.Foundation, MaterialClass.Stone, 0, tx, 0, cz, baseR * 1.38, baseR * 1.32, plinthH * 0.55, 16));
        elements.Add(MassElement.Cylinder(p + "_lh_plinth_hi", ElementRole.Foundation, MaterialClass.Stone, 0, tx, plinthH * 0.55, cz, baseR * 1.16, baseR * 1.10, plinthH * 0.45, 16));

        elements.Add(MassElement.Cylinder(p + "_lh_shaft", ElementRole.Tower, input.LowerWallMaterial, 1, tx, plinthH, cz, baseR, topR, shaftH, 16));

        double slitW = 0.34, slitH = 0.72, slitD = 0.24;
        double[] frac = [0.22, 0.46, 0.70, 0.86];
        for (int i = 0; i < frac.Length; i++)
        {
            double yC = plinthH + shaftH * frac[i];
            double rAt = baseR + (topR - baseR) * frac[i];
            elements.Add(MassElement.Box(p + $"_lh_slit{i}", ElementRole.OpeningFrame, MaterialClass.Glass, 1, tx, yC, cz + rAt - 0.04, slitW, slitH, slitD));
        }

        double corniceY = plinthH + shaftH - 0.55;
        elements.Add(MassElement.Cylinder(p + "_lh_cornice", ElementRole.Beam, MaterialClass.Limestone, 2, tx, corniceY, cz, topR * 1.02, topR * 1.42, 0.55, 16));

        double deckY = plinthH + shaftH;
        elements.Add(MassElement.Cylinder(p + "_lh_deck", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, tx, deckY, cz, topR + 0.80, topR + 0.80, 0.20, 16));

        double railR = topR + 0.70;
        for (int i = 0; i < 8; i++)
        {
            double ang = i * Math.PI / 4.0;
            double rpx = tx + railR * Math.Cos(ang);
            double rpz = cz + railR * Math.Sin(ang);
            elements.Add(MassElement.Cylinder(p + $"_lh_post{i}", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, rpx, deckY + 0.20, rpz, 0.055, 0.055, 1.05, 6));
            double nx = tx + railR * Math.Cos(ang + Math.PI / 4.0);
            double nz = cz + railR * Math.Sin(ang + Math.PI / 4.0);
            double mx = (rpx + nx) * 0.5, mz = (rpz + nz) * 0.5;
            double len = Math.Sqrt((nx - rpx) * (nx - rpx) + (nz - rpz) * (nz - rpz));
            double yaw = Math.Atan2(-(nz - rpz), nx - rpx) * 180.0 / Math.PI;
            elements.Add(MassElement.Box(p + $"_lh_rail{i}", ElementRole.Balustrade, MaterialClass.WroughtIron, 2, mx, deckY + 1.20, mz, Math.Max(0.06, len), 0.06, 0.06, yaw));
        }

        double watchY = deckY + 0.20;
        elements.Add(MassElement.Cylinder(p + "_lh_watch", ElementRole.Tower, MaterialClass.WroughtIron, 2, tx, watchY, cz, topR * 0.88, topR * 0.88, 1.25, 16));

        double lanternY = watchY + 1.25;
        elements.Add(MassElement.Cylinder(p + "_lh_lantern", ElementRole.Lantern, MaterialClass.Glass, 2, tx, lanternY, cz, topR * 0.80, topR * 0.80, 2.20, 12));
        elements.Add(MassElement.Cylinder(p + "_lh_lens", ElementRole.InteriorLight, MaterialClass.WarmPlaster, 2, tx, lanternY + 0.40, cz, topR * 0.42, topR * 0.42, 1.30, 12));
        for (int i = 0; i < 6; i++)
        {
            double ang = i * Math.PI / 3.0;
            double mx = tx + topR * 0.82 * Math.Cos(ang);
            double mz = cz + topR * 0.82 * Math.Sin(ang);
            elements.Add(MassElement.Cylinder(p + $"_lh_mull{i}", ElementRole.WindowMullion, MaterialClass.WroughtIron, 2, mx, lanternY, mz, 0.045, 0.045, 2.20, 6));
        }

        double domeY = lanternY + 2.20;
        double domeH = Math.Clamp(topR * 1.18, 1.40, 2.35);
        elements.Add(MassElement.Dome(p + "_lh_dome", ElementRole.Dome, domeMat, 2, tx, domeY, cz, topR * 0.94, domeH, 16, 6));
        elements.Add(MassElement.Cylinder(p + "_lh_finial", ElementRole.Cupola, MaterialClass.WroughtIron, 2, tx, domeY + domeH - 0.08, cz, 0.14, 0.04, 1.40, 8));

        double porchW = Math.Max(1.6, baseR * 0.95), porchD = 1.45;
        double epx = tx, epz = cz + baseR + porchD * 0.35;
        elements.Add(MassElement.BoxBounds(p + "_lh_porch", ElementRole.PorchDeck, MaterialClass.Stone, 0, epx - porchW * 0.5, epx + porchW * 0.5, 0.0, plinthH, cz + baseR * 0.7, epz + porchD * 0.5));
        elements.Add(MassElement.BoxBounds(p + "_lh_entry_box", ElementRole.WingWall, input.LowerWallMaterial, 1, epx - porchW * 0.42, epx + porchW * 0.42, plinthH, plinthH + 2.45, cz + baseR * 0.7, epz + porchD * 0.35));
        elements.Add(MassElement.BoxBounds(p + "_lh_porch_roof", ElementRole.PorticoRoof, domeMat, 99, epx - porchW * 0.52, epx + porchW * 0.52, plinthH + 2.45, plinthH + 2.75, cz + baseR * 0.65, epz + porchD * 0.55));

        if (hasCottage)
        {
            double kx0 = tx + baseR + 1.85;
            double kx1 = Math.Max(kx0 + 5.6, w - 0.3);
            double kw = kx1 - kx0;
            double kd = Math.Clamp(d * 0.58, 4.8, 7.6);
            double kz0 = cz - kd * 0.5, kz1 = cz + kd * 0.5;
            double keave = Math.Clamp(wallTopY * 0.80, 3.2, 4.5);
            double kridge = keave + Math.Clamp(kd * 0.38, 1.9, 3.1);
            double wt = 0.26;

            double bw0 = tx + baseR * 0.78, bw1 = kx0 + 0.15;
            if (bw1 > bw0 + 0.04)
            {
                double bh = keave * 0.74;
                elements.Add(MassElement.BoxBounds(p + "_lh_breezeway", ElementRole.WingWall, input.UpperWallMaterial, 1, bw0, bw1, plinthH * 0.45, bh, cz - 0.95, cz + 0.95));
                elements.Add(MassElement.BoxBounds(p + "_lh_breezeway_roof", ElementRole.WingRoof, input.RoofMaterial, 99, bw0 - 0.1, bw1 + 0.1, bh, bh + 0.24, cz - 1.10, cz + 1.10));
            }

            elements.Add(MassElement.BoxBounds(p + "_cot_plinth", ElementRole.Foundation, MaterialClass.Stone, 0, kx0, kx1, 0, baseFloorY, kz0, kz1));
            elements.Add(MassElement.BoxBounds(p + "_cot_wall_s", ElementRole.WingWall, input.UpperWallMaterial, 1, kx0, kx1, baseFloorY, keave, kz1 - wt, kz1));
            elements.Add(MassElement.BoxBounds(p + "_cot_wall_n", ElementRole.WingWall, input.UpperWallMaterial, 1, kx0, kx1, baseFloorY, keave, kz0, kz0 + wt));
            elements.Add(MassElement.BoxBounds(p + "_cot_wall_w", ElementRole.WingWall, input.UpperWallMaterial, 1, kx0, kx0 + wt, baseFloorY, keave, kz0, kz1));
            elements.Add(MassElement.BoxBounds(p + "_cot_wall_e", ElementRole.WingWall, input.UpperWallMaterial, 1, kx1 - wt, kx1, baseFloorY, keave, kz0, kz1));

            double[][] prof = [[kz0 - 0.35, keave], [kz1 + 0.35, keave], [cz, kridge]];
            elements.Add(MassElement.ExtrudedPoly(p + "_cot_roof", ElementRole.WingRoof, input.RoofMaterial, 99, "x", kx0 - 0.35, kx1 + 0.35, prof));

            double ww = 0.95, wh = 1.25, wd = 0.34;
            double wy = baseFloorY + (keave - baseFloorY) * 0.54;
            elements.Add(MassElement.Box(p + "_cot_win_s0", ElementRole.OpeningFrame, MaterialClass.Glass, 1, kx0 + kw * 0.28, wy, kz1 - wt * 0.5, ww, wh, wd));
            elements.Add(MassElement.Box(p + "_cot_win_s1", ElementRole.OpeningFrame, MaterialClass.Glass, 1, kx0 + kw * 0.72, wy, kz1 - wt * 0.5, ww, wh, wd));
            elements.Add(MassElement.Box(p + "_cot_win_n0", ElementRole.OpeningFrame, MaterialClass.Glass, 1, kx0 + kw * 0.28, wy, kz0 + wt * 0.5, ww, wh, wd));
            elements.Add(MassElement.Box(p + "_cot_win_n1", ElementRole.OpeningFrame, MaterialClass.Glass, 1, kx0 + kw * 0.72, wy, kz0 + wt * 0.5, ww, wh, wd));

            double cpw = Math.Min(kw * 0.55, 2.8), cpd = 1.35;
            double cpx = kx0 + kw * 0.5, cpz = kz1 + cpd * 0.5;
            elements.Add(MassElement.BoxBounds(p + "_cot_porch", ElementRole.PorchDeck, MaterialClass.Timber, 1, cpx - cpw * 0.5, cpx + cpw * 0.5, 0.0, baseFloorY, kz1, kz1 + cpd));
            elements.Add(MassElement.Cylinder(p + "_cot_col_l", ElementRole.Column, MaterialClass.PaintedClapboard, 1, cpx - cpw * 0.42, baseFloorY, kz1 + cpd - 0.14, 0.09, 0.09, keave - baseFloorY, 8));
            elements.Add(MassElement.Cylinder(p + "_cot_col_r", ElementRole.Column, MaterialClass.PaintedClapboard, 1, cpx + cpw * 0.42, baseFloorY, kz1 + cpd - 0.14, 0.09, 0.09, keave - baseFloorY, 8));
            elements.Add(MassElement.BoxBounds(p + "_cot_porch_roof", ElementRole.PorticoRoof, input.RoofMaterial, 99, cpx - cpw * 0.56, cpx + cpw * 0.56, keave - 0.08, keave + 0.16, kz1 - 0.05, kz1 + cpd + 0.18));

            double chx = kx0 + kw * 0.78;
            elements.Add(MassElement.BoxBounds(p + "_cot_chimney", ElementRole.Chimney, MaterialClass.Brick, 99, chx - 0.30, chx + 0.30, keave - 0.2, kridge + 0.95, kz0 + kd * 0.22 - 0.30, kz0 + kd * 0.22 + 0.30));
            elements.Add(MassElement.Box(p + "_cot_light", ElementRole.InteriorLight, MaterialClass.WarmPlaster, 1, kx0 + kw * 0.5, baseFloorY + (keave - baseFloorY) * 0.55, cz, 0.32, 0.32, 0.32));
        }
    }
}
