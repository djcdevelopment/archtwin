using ArchTwin.Cli;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("ArchTwin.Cli — Game-Agnostic HABS/HAER/HALS -> Parametric 3D Digital Twin Compiler");
    Console.WriteLine("Usage:");
    Console.WriteLine("  archtwin harvest-loc    [--out bench-pack/loc-extravagant-50.json] [--max 44]");
    Console.WriteLine("  archtwin classify-fleet [--in bench-pack/loc-extravagant-50.json] [--out bench-pack/loc-extravagant-classified.json] [--concurrency 16]");
    Console.WriteLine("  archtwin build-catalog  [--bench bench-pack/habs-10.json] [--classified bench-pack/loc-extravagant-classified.json] [--out web/catalog]");
    return 0;
}

if (string.Equals(args[0], "harvest-loc", StringComparison.OrdinalIgnoreCase))
{
    string outPath = "bench-pack/loc-extravagant-50.json";
    int maxTotal = 44;
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];
        else if (args[i] == "--max" && i + 1 < args.Length && int.TryParse(args[++i], out int m)) maxTotal = m;
    }
    var pack = await LocArchiveHarvester.HarvestAsync(outPath, maxTotal);
    return pack.TotalCount >= 40 ? 0 : 2;
}

if (string.Equals(args[0], "classify-fleet", StringComparison.OrdinalIgnoreCase))
{
    string inPath = "bench-pack/loc-extravagant-50.json";
    string outPath = "bench-pack/loc-extravagant-classified.json";
    int concurrency = 16;
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--in" && i + 1 < args.Length) inPath = args[++i];
        else if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];
        else if (args[i] == "--concurrency" && i + 1 < args.Length && int.TryParse(args[++i], out int c)) concurrency = c;
    }
    var pack = await FleetArchClassifier.ClassifyAllAsync(inPath, outPath, concurrency);
    return pack.TotalCount >= 40 ? 0 : 2;
}

if (string.Equals(args[0], "build-catalog", StringComparison.OrdinalIgnoreCase))
{
    string bench = "bench-pack/habs-10.json";
    string classified = "bench-pack/loc-extravagant-classified.json";
    string outDir = "web/catalog";
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--bench" && i + 1 < args.Length) bench = args[++i];
        else if (args[i] == "--classified" && i + 1 < args.Length) classified = args[++i];
        else if (args[i] == "--out" && i + 1 < args.Length) outDir = args[++i];
    }
    return HabsCatalogBuilder.BuildCatalog(bench, outDir, classified);
}

Console.Error.WriteLine($"Unknown command: {args[0]}");
return 1;
