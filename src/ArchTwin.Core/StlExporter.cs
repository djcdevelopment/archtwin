namespace ArchTwin.Core;

public static class StlExporter
{
    public static byte[] ExportBinaryStl(ArchitecturalMassingIR ir, double scaleDivisor = 100.0, bool zUpMillimeters = true)
    {
        ArgumentNullException.ThrowIfNull(ir);
        return Array.Empty<byte>();
    }
}
