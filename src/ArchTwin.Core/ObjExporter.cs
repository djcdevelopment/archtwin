namespace ArchTwin.Core;

public sealed record ObjExportResult(string ObjText, string MtlText);

public static class ObjExporter
{
    public static ObjExportResult Export(ArchitecturalMassingIR ir, string mtlFileName = "model.mtl")
    {
        ArgumentNullException.ThrowIfNull(ir);
        return new ObjExportResult("", "");
    }
}
