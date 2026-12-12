using ArchTwin.Cli;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("ArchTwin.Cli — Game-Agnostic HABS -> Parametric 3D Digital Twin Compiler");
    Console.WriteLine("Usage:");
    Console.WriteLine("  archtwin build-catalog [--bench bench-pack/habs-10.json] [--out web/catalog]");
    return 0;
}

if (string.Equals(args[0], "build-catalog", StringComparison.OrdinalIgnoreCase))
{
    string bench = "bench-pack/habs-10.json";
    string outDir = "web/catalog";
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--bench" && i + 1 < args.Length) bench = args[++i];
        else if (args[i] == "--out" && i + 1 < args.Length) outDir = args[++i];
    }
    return HabsCatalogBuilder.BuildCatalog(bench, outDir);
}

Console.Error.WriteLine($"Unknown command: {args[0]}");
return 1;
