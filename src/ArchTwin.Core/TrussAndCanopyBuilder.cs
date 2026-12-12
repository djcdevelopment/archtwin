namespace ArchTwin.Core;

public static class TrussAndCanopyBuilder
{
    public static void AppendTrussAndCanopy(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);

        var s = input.Extravagant;
        if (s is null || (!s.HasOpenTrussBridge && !s.HasCantileverCanopy && !s.HasOnionDome))
            return;

        double w = input.WidthM;
        double d = input.DepthM;
        string p = input.BuildingId;

        if (s.HasOpenTrussBridge)
        {
            string trussMat = input.UpperWallMaterial is MaterialClass.WroughtIron or MaterialClass.Metal or MaterialClass.Timber
                ? input.UpperWallMaterial : MaterialClass.WroughtIron;
            double deckY = Math.Max(1.0, baseFloorY);
            double topY = Math.Max(deckY + 3.2, wallTopY);

            elements.Add(MassElement.BoxBounds($"{p}-abutment-w", ElementRole.Foundation, MaterialClass.Stone, 0, -1.4, 0.4, 0, deckY, -0.2, d + 0.2));
            elements.Add(MassElement.BoxBounds($"{p}-abutment-e", ElementRole.Foundation, MaterialClass.Stone, 0, w - 0.4, w + 1.4, 0, deckY, -0.2, d + 0.2));
            elements.Add(MassElement.BoxBounds($"{p}-deck", ElementRole.FloorSlab, MaterialClass.Timber, 1, -0.3, w + 0.3, deckY - 0.28, deckY + 0.08, 0.0, d));

            int panels = Math.Clamp((int)Math.Round(w / 4.0), 4, 8);
            double dx = w / panels;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "n" : "s";
                double z0 = i == 0 ? 0.08 : d - 0.36;
                double z1 = i == 0 ? 0.36 : d - 0.08;
                elements.Add(MassElement.BoxBounds($"{p}-truss-bottom-{side}", ElementRole.BridgeTruss, trussMat, 1, 0, w, deckY, deckY + 0.24, z0, z1));
                elements.Add(MassElement.BoxBounds($"{p}-truss-top-{side}", ElementRole.BridgeTruss, trussMat, 2, 0, w, topY - 0.24, topY, z0, z1));
                for (int j = 0; j <= panels; j++)
                {
                    double x = j * dx;
                    elements.Add(MassElement.BoxBounds($"{p}-post-{side}-{j}", ElementRole.BridgeTruss, trussMat, 1, x - 0.12, x + 0.12, deckY, topY, z0, z1));
                }
                for (int j = 0; j < panels; j++)
                {
                    double xa = j * dx + 0.14;
                    double xb = (j + 1) * dx - 0.14;
                    double yb = deckY + 0.22;
                    double yt = topY - 0.22;
                    double hw = 0.11;
                    double[][] points = j % 2 == 0
                        ? [[xa - hw, yb], [xa + hw, yb], [xb + hw, yt], [xb - hw, yt]]
                        : [[xa - hw, yt], [xb - hw, yb], [xb + hw, yb], [xa + hw, yt]];
                    elements.Add(MassElement.ExtrudedPoly($"{p}-strut-{side}-{j}", ElementRole.BridgeTruss, trussMat, 1, "z", z0 + 0.03, z1 - 0.03, points));
                }
            }
            for (int i = 0; i <= panels; i++)
            {
                double x = i * dx;
                elements.Add(MassElement.BoxBounds($"{p}-beam-{i}", ElementRole.Beam, trussMat, 2, x - 0.11, x + 0.11, topY - 0.22, topY, 0.08, d - 0.08));
            }
        }

        if (s.HasCantileverCanopy)
        {
            double proj = Math.Clamp(d * 0.26, 2.4, 3.4);
            double zOut = d + proj;
            double roofY = Math.Min(wallTopY - 0.15, Math.Max(baseFloorY + 2.8, wallTopY * 0.72));
            string brMat = input.LowerWallMaterial is MaterialClass.Stone or MaterialClass.Limestone or MaterialClass.Brick
                ? MaterialClass.WroughtIron : MaterialClass.Timber;

            elements.Add(MassElement.BoxBounds($"{p}-roof", ElementRole.PorticoRoof, input.RoofMaterial, 99, -0.35, w + 0.35, roofY, roofY + 0.24, d - 0.05, zOut));
            elements.Add(MassElement.BoxBounds($"{p}-fascia", ElementRole.Beam, brMat, 1, -0.30, w + 0.30, roofY - 0.18, roofY, zOut - 0.22, zOut));
            int nBr = Math.Clamp((int)Math.Round(w / 3.6), 4, 8);
            double stepX = (w - 0.90) / Math.Max(1, nBr - 1);
            double brBotY = Math.Max(baseFloorY + 0.6, roofY - 1.55);
            for (int i = 0; i < nBr; i++)
            {
                double bx = 0.45 + i * stepX;
                double[][] points = [[d, roofY], [zOut - 0.25, roofY], [d, brBotY]];
                elements.Add(MassElement.ExtrudedPoly($"{p}-knee-{i}", ElementRole.Beam, brMat, 1, "x", bx - 0.09, bx + 0.09, points));
            }
            elements.Add(MassElement.BoxBounds($"{p}-platform", ElementRole.PorchDeck, MaterialClass.Timber, 1, 0.0, w, 0.0, Math.Max(0.24, baseFloorY), d, zOut - 0.15));
        }

        if (s.HasOnionDome)
        {
            string domeMat = string.IsNullOrWhiteSpace(s.DomeMaterial) ? MaterialClass.CopperPatina : s.DomeMaterial;
            double cx = w * 0.5;
            double cz = d * 0.5;
            double baseY = Math.Max(wallTopY + 0.2, input.RidgeHeightM - 0.25);
            double rDrum = Math.Clamp(Math.Min(w, d) * 0.14, 1.0, 2.4);

            elements.Add(MassElement.Cylinder($"{p}-drum", ElementRole.Tower, MaterialClass.Limestone, 99, cx, baseY, cz, rDrum, rDrum, 2.0, 8));
            elements.Add(MassElement.Cylinder($"{p}-ring1", ElementRole.Dome, domeMat, 99, cx, baseY + 2.0, cz, rDrum * 0.92, rDrum * 1.48, 1.35, 16));
            elements.Add(MassElement.Cylinder($"{p}-ring2", ElementRole.Dome, domeMat, 99, cx, baseY + 3.35, cz, rDrum * 1.48, rDrum * 0.52, 1.45, 16));
            elements.Add(MassElement.Cylinder($"{p}-spire", ElementRole.Tower, domeMat, 99, cx, baseY + 4.80, cz, rDrum * 0.52, 0.05, 1.90, 12));
        }
    }
}
