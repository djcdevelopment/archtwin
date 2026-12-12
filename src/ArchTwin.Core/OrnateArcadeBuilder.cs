namespace ArchTwin.Core;

public static class OrnateArcadeBuilder
{
    public static void AppendOrnateArcade(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Extravagant is not { HasOrnateArcade: true } s) return;

        double w = input.WidthM;
        double d = input.DepthM;
        string p = input.BuildingId;

        int maxBays = Math.Min(9, Math.Max(3, (int)Math.Floor(w / 2.6)));
        int bays = Math.Clamp(s.ArcadeBays, 3, maxBays);
        double arcadeDepth = Math.Clamp(d * 0.22, 2.2, 3.2);
        double deckTop = Math.Max(0.24, baseFloorY);
        double zFront = d + arcadeDepth;

        string colMat = input.LowerWallMaterial is MaterialClass.Stone or MaterialClass.Limestone or MaterialClass.Brick or MaterialClass.WarmPlaster
            ? MaterialClass.Limestone
            : MaterialClass.PaintedClapboard;

        double spanH = Math.Max(2.4, wallTopY - deckTop);
        bool twoTier = s.IsDoubleTierArcade && spanH >= 4.8;
        double tier1Top = twoTier
            ? deckTop + spanH * 0.50
            : Math.Min(wallTopY - 0.15, deckTop + Math.Min(3.8, spanH - 0.15));

        elements.Add(MassElement.BoxBounds(
            $"{p}_arc_d1", ElementRole.PorchDeck, MaterialClass.Stone, 1,
            -0.10, w + 0.10, 0.0, deckTop, d, zFront + 0.15));

        double colH1 = Math.Max(1.6, tier1Top - deckTop - 0.78);
        for (int i = 0; i <= bays; i++)
        {
            double x = 0.24 + i * (w - 0.48) / bays;
            elements.Add(MassElement.BoxBounds(
                $"{p}_arc_p1_{i}", ElementRole.Column, colMat, 1,
                x - 0.22, x + 0.22, deckTop, deckTop + 0.22, zFront - 0.47, zFront - 0.03));
            elements.Add(MassElement.Cylinder(
                $"{p}_arc_c1_{i}", ElementRole.Column, colMat, 1,
                x, deckTop + 0.20, zFront - 0.25, 0.17, 0.145, Math.Max(1.2, colH1 - 0.20), 12));
        }

        double archBaseY = deckTop + colH1;
        double spandrelTopY = tier1Top;
        for (int i = 0; i < bays; i++)
        {
            double x0 = 0.24 + i * (w - 0.48) / bays;
            double x1 = 0.24 + (i + 1) * (w - 0.48) / bays;
            double cx = (x0 + x1) * 0.5;
            double baySpan = x1 - x0;
            double maxRise = Math.Max(0.22, spandrelTopY - archBaseY - 0.14);
            double archRise = Math.Min(Math.Min(0.62, baySpan * 0.34), maxRise);
            double halfClear = Math.Max(0.25, baySpan * 0.40);

            var profile = new double[9][];
            profile[0] = [x1, spandrelTopY];
            profile[1] = [x0, spandrelTopY];
            profile[2] = [x0, archBaseY];
            for (int k = 0; k < 5; k++)
            {
                double ang = Math.PI - k * (Math.PI / 4.0);
                double ax = cx + halfClear * Math.Cos(ang);
                double ay = archBaseY + archRise * Math.Sin(k * (Math.PI / 4.0));
                profile[3 + k] = [ax, ay];
            }
            profile[8] = [x1, archBaseY];

            elements.Add(MassElement.ExtrudedPoly(
                $"{p}_arc_a1_{i}", ElementRole.Arch, colMat, 1, "z", zFront - 0.42, zFront - 0.08, profile));
        }

        elements.Add(MassElement.BoxBounds(
            $"{p}_arc_b1", ElementRole.Beam, colMat, 1,
            -0.15, w + 0.15, tier1Top, tier1Top + 0.22, zFront - 0.48, zFront + 0.06));

        if (!twoTier)
        {
            elements.Add(MassElement.BoxBounds(
                $"{p}_arc_r1", ElementRole.PorticoRoof, input.RoofMaterial, 99,
                -0.25, w + 0.25, tier1Top + 0.22, tier1Top + 0.48, d, zFront + 0.25));
            return;
        }

        double deck2Y = tier1Top + 0.20;
        double deck2Top = deck2Y + 0.20;
        double top2Y = Math.Max(deck2Top + 1.8, wallTopY - 0.10);
        double colH2 = Math.Max(1.4, top2Y - deck2Top - 0.24);

        elements.Add(MassElement.BoxBounds(
            $"{p}_arc_d2", ElementRole.PorchDeck, MaterialClass.Timber, 2,
            -0.10, w + 0.10, deck2Y, deck2Top, d, zFront + 0.15));

        for (int i = 0; i <= bays; i++)
        {
            double x = 0.24 + i * (w - 0.48) / bays;
            elements.Add(MassElement.Cylinder(
                $"{p}_arc_c2_{i}", ElementRole.Column, colMat, 2,
                x, deck2Top, zFront - 0.25, 0.145, 0.125, colH2, 12));
        }

        for (int i = 0; i < bays; i++)
        {
            double x0 = 0.24 + i * (w - 0.48) / bays + 0.16;
            double x1 = 0.24 + (i + 1) * (w - 0.48) / bays - 0.16;
            if (x1 - x0 < 0.20) continue;
            elements.Add(MassElement.BoxBounds(
                $"{p}_arc_bal_{i}", ElementRole.Balustrade, colMat, 2,
                x0, x1, deck2Top + 0.12, deck2Top + 0.88, zFront - 0.27, zFront - 0.19));
            elements.Add(MassElement.BoxBounds(
                $"{p}_arc_rail_{i}", ElementRole.Balustrade, colMat, 2,
                x0 - 0.04, x1 + 0.04, deck2Top + 0.88, deck2Top + 0.98, zFront - 0.30, zFront - 0.16));
        }

        elements.Add(MassElement.BoxBounds(
            $"{p}_arc_b2", ElementRole.Beam, colMat, 2,
            -0.15, w + 0.15, top2Y - 0.24, top2Y, zFront - 0.48, zFront + 0.06));
        elements.Add(MassElement.BoxBounds(
            $"{p}_arc_r2", ElementRole.PorticoRoof, input.RoofMaterial, 99,
            -0.25, w + 0.25, top2Y, top2Y + 0.30, d, zFront + 0.25));
    }
}
