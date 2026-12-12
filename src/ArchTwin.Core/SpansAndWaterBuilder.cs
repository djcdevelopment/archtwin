namespace ArchTwin.Core;

public static class SpansAndWaterBuilder
{
    public static void AppendSpansAndWater(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        string kit = (input.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        if (kit is not ("stone_arch_viaduct" or "suspension_bridge" or "dam_and_lock"))
            return;

        double w = input.WidthM, d = input.DepthM;
        string p = input.BuildingId;
        string stoneMat = input.LowerWallMaterial is MaterialClass.Stone or MaterialClass.Limestone or MaterialClass.Concrete or MaterialClass.Brick
            ? input.LowerWallMaterial : MaterialClass.Stone;

        if (kit == "stone_arch_viaduct")
        {
            int arches = Math.Clamp((int)Math.Round(w / 7.5), 3, 5);
            double deckY = Math.Max(4.5, wallTopY);
            double pierW = Math.Clamp(w / (arches * 6.0), 0.9, 1.8);
            double spanStep = (w - pierW) / arches;

            for (int i = 0; i <= arches; i++)
            {
                double px = i * spanStep;
                elements.Add(MassElement.BoxBounds($"{p}_va_p{i}", ElementRole.Foundation, stoneMat, 0, px, px + pierW, 0, deckY - 0.15, -0.25, d + 0.25));
                elements.Add(MassElement.Cylinder($"{p}_va_p{i}_n", ElementRole.Foundation, stoneMat, 0, px + pierW * 0.5, 0, -0.25, pierW * 0.52, pierW * 0.42, deckY * 0.55, 8));
                elements.Add(MassElement.Cylinder($"{p}_va_p{i}_s", ElementRole.Foundation, stoneMat, 0, px + pierW * 0.5, 0, d + 0.25, pierW * 0.52, pierW * 0.42, deckY * 0.55, 8));
            }

            for (int i = 0; i < arches; i++)
            {
                double x0 = i * spanStep + pierW - 0.05;
                double x1 = (i + 1) * spanStep + 0.05;
                double cx = (x0 + x1) * 0.5;
                double archBaseY = Math.Max(1.2, deckY * 0.42);
                double archRise = Math.Min((x1 - x0) * 0.44, deckY - archBaseY - 0.45);
                double rClear = (x1 - x0) * 0.46;

                var profile = new double[9][];
                profile[0] = [x1, deckY];
                profile[1] = [x0, deckY];
                profile[2] = [x0, archBaseY];
                for (int k = 0; k < 5; k++)
                    profile[3 + k] = [cx + rClear * Math.Cos(Math.PI - k * Math.PI / 4.0), archBaseY + archRise * Math.Sin(k * Math.PI / 4.0)];
                profile[8] = [x1, archBaseY];

                elements.Add(MassElement.ExtrudedPoly($"{p}_va_a{i}", ElementRole.Arch, stoneMat, 1, "z", 0.0, d, profile));
            }

            elements.Add(MassElement.BoxBounds($"{p}_va_dk", ElementRole.FloorSlab, MaterialClass.Concrete, 2, -0.4, w + 0.4, deckY, deckY + 0.32, -0.2, d + 0.2));
            elements.Add(MassElement.BoxBounds($"{p}_va_par_n", ElementRole.Balustrade, MaterialClass.Limestone, 2, -0.4, w + 0.4, deckY + 0.32, deckY + 1.25, -0.20, 0.22));
            elements.Add(MassElement.BoxBounds($"{p}_va_par_s", ElementRole.Balustrade, MaterialClass.Limestone, 2, -0.4, w + 0.4, deckY + 0.32, deckY + 1.25, d - 0.22, d + 0.20));
        }
        else if (kit == "suspension_bridge")
        {
            double deckY = Math.Max(2.2, baseFloorY + 1.2);
            double towerH = Math.Max(13.5, Math.Max(input.RidgeHeightM, deckY + 10.5));
            double tx1 = w * 0.22, tx2 = w * 0.78;

            elements.Add(MassElement.BoxBounds($"{p}_sb_anch_w", ElementRole.Foundation, MaterialClass.Stone, 0, -2.0, 1.2, 0, deckY + 0.8, 0, d));
            elements.Add(MassElement.BoxBounds($"{p}_sb_anch_e", ElementRole.Foundation, MaterialClass.Stone, 0, w - 1.2, w + 2.0, 0, deckY + 0.8, 0, d));

            elements.Add(MassElement.BoxBounds($"{p}_sb_deck", ElementRole.FloorSlab, MaterialClass.Concrete, 1, -0.8, w + 0.8, deckY - 0.35, deckY + 0.15, 0, d));
            elements.Add(MassElement.BoxBounds($"{p}_sb_gr_n", ElementRole.Balustrade, MaterialClass.WroughtIron, 1, -0.8, w + 0.8, deckY + 0.15, deckY + 1.10, 0, 0.12));
            elements.Add(MassElement.BoxBounds($"{p}_sb_gr_s", ElementRole.Balustrade, MaterialClass.WroughtIron, 1, -0.8, w + 0.8, deckY + 0.15, deckY + 1.10, d - 0.12, d));

            double[] towerXs = [tx1, tx2];
            for (int t = 0; t < 2; t++)
            {
                double tx = towerXs[t];
                elements.Add(MassElement.BoxBounds($"{p}_sb_t{t}_ln", ElementRole.Tower, MaterialClass.WroughtIron, 2, tx - 0.45, tx + 0.45, 0, towerH, -0.2, 0.75));
                elements.Add(MassElement.BoxBounds($"{p}_sb_t{t}_ls", ElementRole.Tower, MaterialClass.WroughtIron, 2, tx - 0.45, tx + 0.45, 0, towerH, d - 0.75, d + 0.2));
                elements.Add(MassElement.BoxBounds($"{p}_sb_t{t}_cbt", ElementRole.Beam, MaterialClass.WroughtIron, 2, tx - 0.45, tx + 0.45, towerH - 1.2, towerH - 0.4, -0.2, d + 0.2));
                elements.Add(MassElement.BoxBounds($"{p}_sb_t{t}_cbm", ElementRole.Beam, MaterialClass.WroughtIron, 2, tx - 0.45, tx + 0.45, deckY + (towerH - deckY) * 0.52, deckY + (towerH - deckY) * 0.52 + 0.45, -0.2, d + 0.2));
            }

            double midX = (tx1 + tx2) * 0.5;
            double halfSpan = (tx2 - tx1) * 0.5;

            double CableY(double x)
            {
                if (x <= tx1) return deckY + 0.8 + (towerH - deckY - 0.8) * Math.Pow(Math.Max(0, x / tx1), 1.4);
                if (x < tx2) { double u = (x - midX) / halfSpan; return deckY + 1.1 + (towerH - deckY - 1.1) * u * u; }
                return deckY + 0.8 + (towerH - deckY - 0.8) * Math.Pow(Math.Max(0, (w - x) / (w - tx2)), 1.4);
            }

            double[] cableZs = [0.28, d - 0.28];
            const int segs = 12;
            for (int c = 0; c < 2; c++)
            {
                double cz = cableZs[c];
                for (int s = 0; s < segs; s++)
                {
                    double x0 = s * w / segs, x1 = (s + 1) * w / segs;
                    double y0 = CableY(x0), y1 = CableY(x1);
                    double[][] profile = [[x0, y0 - 0.12], [x1, y1 - 0.12], [x1, y1 + 0.12], [x0, y0 + 0.12]];
                    elements.Add(MassElement.ExtrudedPoly($"{p}_sb_cab_{c}_{s}", ElementRole.BridgeTruss, MaterialClass.WroughtIron, 2, "z", cz - 0.12, cz + 0.12, profile));
                }
                for (int r = 0; r < 11; r++)
                {
                    double rx = (r + 0.5) * w / 11.0;
                    double ry = CableY(rx);
                    elements.Add(MassElement.Cylinder($"{p}_sb_sus_{c}_{r}", ElementRole.Column, MaterialClass.WroughtIron, 1, rx, deckY + 0.1, cz, 0.06, 0.06, Math.Max(0.2, ry - deckY - 0.1), 8));
                }
            }
        }
        else if (kit == "dam_and_lock")
        {
            double damH = Math.Max(5.5, wallTopY);
            double lockX = w * 0.68;

            elements.Add(MassElement.Frustum($"{p}_dl_dam", ElementRole.Foundation, stoneMat, 0, 0, lockX, 0, d, 0, 0, lockX, 0, d * 0.34, damH));
            elements.Add(MassElement.BoxBounds($"{p}_dl_apron", ElementRole.FloorSlab, MaterialClass.Concrete, 0, 0, lockX, 0, 0.75, d * 0.85, d + 2.2));

            for (int i = 0; i < 3; i++)
            {
                double cx = lockX * (0.2 + 0.3 * i);
                elements.Add(MassElement.BoxBounds($"{p}_dl_cp{i}", ElementRole.Tower, stoneMat, 1, cx - 0.6, cx + 0.6, 0, damH + 1.5, 0, d * 0.34));
            }
            elements.Add(MassElement.BoxBounds($"{p}_dl_fb", ElementRole.Beam, MaterialClass.WroughtIron, 2, 0, lockX, damH + 1.5, damH + 1.9, 0, d * 0.34));

            elements.Add(MassElement.BoxBounds($"{p}_dl_lw_w", ElementRole.ExteriorWall, stoneMat, 1, lockX, lockX + 1.2, 0, damH, 0, d));
            elements.Add(MassElement.BoxBounds($"{p}_dl_lw_e", ElementRole.ExteriorWall, stoneMat, 1, w - 1.2, w, 0, damH, 0, d));
            elements.Add(MassElement.BoxBounds($"{p}_dl_lf", ElementRole.FloorSlab, MaterialClass.Concrete, 1, lockX, w, 0, 0.5, 0, d));

            double lockInnerW = Math.Max(1.8, (w - 1.2) - (lockX + 1.2));
            double leafLen = lockInnerW * 0.56;
            double gateH = Math.Max(2.2, damH - 0.65);
            double[] gateZs = [d * 0.30, d * 0.82];
            for (int g = 0; g < 2; g++)
            {
                double gz = gateZs[g];
                elements.Add(MassElement.Box($"{p}_dl_g{g}_a", ElementRole.ExteriorWall, MaterialClass.Timber, 1, lockX + 1.2 + lockInnerW * 0.25, 0.5 + gateH * 0.5, gz, leafLen, gateH, 0.34, 24.0));
                elements.Add(MassElement.Box($"{p}_dl_g{g}_b", ElementRole.ExteriorWall, MaterialClass.Timber, 1, w - 1.2 - lockInnerW * 0.25, 0.5 + gateH * 0.5, gz, leafLen, gateH, 0.34, -24.0));
            }
        }
    }
}
