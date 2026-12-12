namespace ArchTwin.Core;

public static class RoofMassingBuilder
{
    public static void AppendRoofAndDormers(List<MassElement> elements, MassingFootprintInput input, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        double ridgeY = Math.Max(wallTopY + 1.0, input.RidgeHeightM);
        elements.Add(MassElement.BoxBounds("roof-stub", ElementRole.RoofSlope, input.RoofMaterial, 99,
            0.0, input.WidthM, wallTopY, ridgeY, 0.0, input.DepthM, "stub:roof"));
    }
}
