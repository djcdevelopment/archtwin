namespace ArchTwin.Core;

public static class AppendageMassingBuilder
{
    public static void AppendWingsAndPortico(List<MassElement> elements, MassingFootprintInput input, double baseFloorY, double wallTopY)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(input);
    }
}
