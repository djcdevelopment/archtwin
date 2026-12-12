namespace ArchTwin.Core;

public static class OrthodoxChurchSilhouetteBuilder
{
    public static void AppendOrthodoxChurch(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        _ = baseFloorY;
        _ = wallTopY;
    }
}
