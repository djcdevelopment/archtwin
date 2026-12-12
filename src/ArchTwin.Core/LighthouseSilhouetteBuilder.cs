namespace ArchTwin.Core;

public static class LighthouseSilhouetteBuilder
{
    public static void AppendLighthouseStation(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
        _ = baseFloorY;
        _ = wallTopY;
    }
}
