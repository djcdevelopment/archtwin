using ArchTwin.Core;

namespace ArchTwin.Adapters.Valheim;

public static class ValheimBlueprintAdapter
{
    public static string ExportBlueprint(ArchitecturalMassingIR ir)
    {
        ArgumentNullException.ThrowIfNull(ir);
        return "#Name:stub\n#Pieces\n";
    }
}
