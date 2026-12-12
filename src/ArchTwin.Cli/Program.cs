using ArchTwin.Cli;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("ArchTwin.Cli — Game-Agnostic HABS/HAER/HALS -> Parametric 3D Digital Twin Compiler & Discovery Engine");
    Console.WriteLine("Usage:");
    Console.WriteLine("  archtwin crawl-loc      [--db data/loc-master.db] [--max-pages 0] [--concurrency 1] [--delay-ms 4200]");
    Console.WriteLine("  archtwin cluster-loc    [--db data/loc-master.db] [--k 80] [--report docs/LOC-45K-CORPUS-MAP.md]");
    Console.WriteLine("  archtwin discover-fleet [--db data/loc-master.db] [--limit 500] [--report docs/PRIMITIVE-ROI-SCORECARD.md]");
    Console.WriteLine("  archtwin harvest-loc    [--out bench-pack/loc-extravagant-50.json] [--max 44]");
    Console.WriteLine("  archtwin classify-fleet [--in bench-pack/loc-extravagant-50.json] [--out bench-pack/loc-extravagant-classified.json] [--concurrency 16]");
    Console.WriteLine("  archtwin build-catalog  [--bench bench-pack/habs-10.json] [--classified bench-pack/loc-extravagant-classified.json] [--discovery-db data/loc-master.db] [--discovery-max 60] [--world-kit-max 45] [--out web/catalog]");
    return 0;
}

if (string.Equals(args[0], "crawl-loc", StringComparison.OrdinalIgnoreCase))
{
    string db = DiscoveryStore.DefaultDbPath;
    int maxPages = 0, conc = 1, delayMs = 4200;
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--db" && i + 1 < args.Length) db = args[++i];
        else if (args[i] == "--max-pages" && i + 1 < args.Length && int.TryParse(args[++i], out int mp)) maxPages = mp;
        else if (args[i] == "--concurrency" && i + 1 < args.Length && int.TryParse(args[++i], out int c)) conc = c;
        else if (args[i] == "--delay-ms" && i + 1 < args.Length && int.TryParse(args[++i], out int d)) delayMs = d;
    }
    return await LocMasterCrawler.CrawlAsync(db, maxPages, conc, delayMs);
}

if (string.Equals(args[0], "cluster-loc", StringComparison.OrdinalIgnoreCase))
{
    string db = DiscoveryStore.DefaultDbPath;
    int k = 80;
    string report = "docs/LOC-45K-CORPUS-MAP.md";
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--db" && i + 1 < args.Length) db = args[++i];
        else if (args[i] == "--k" && i + 1 < args.Length && int.TryParse(args[++i], out int kv)) k = kv;
        else if (args[i] == "--report" && i + 1 < args.Length) report = args[++i];
    }
    return UniquenessClusterer.Run(db, k, report);
}

if (string.Equals(args[0], "discover-fleet", StringComparison.OrdinalIgnoreCase))
{
    string db = DiscoveryStore.DefaultDbPath;
    int limit = 500;
    string report = "docs/PRIMITIVE-ROI-SCORECARD.md";
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--db" && i + 1 < args.Length) db = args[++i];
        else if (args[i] == "--limit" && i + 1 < args.Length && int.TryParse(args[++i], out int lv)) limit = lv;
        else if (args[i] == "--report" && i + 1 < args.Length) report = args[++i];
    }
    return await FastFleetDiscovery.RunAsync(db, limit, report);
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
    string discoveryDb = "";
    int discoveryMax = 60;
    int worldKitMax = 65;
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] == "--bench" && i + 1 < args.Length) bench = args[++i];
        else if (args[i] == "--classified" && i + 1 < args.Length) classified = args[++i];
        else if (args[i] == "--out" && i + 1 < args.Length) outDir = args[++i];
        else if (args[i] == "--discovery-db" && i + 1 < args.Length) discoveryDb = args[++i];
        else if (args[i] == "--discovery-max" && i + 1 < args.Length && int.TryParse(args[++i], out int dm)) discoveryMax = Math.Max(0, dm);
        else if (args[i] == "--world-kit-max" && i + 1 < args.Length && int.TryParse(args[++i], out int wm)) worldKitMax = Math.Max(0, wm);
    }
    return HabsCatalogBuilder.BuildCatalog(bench, outDir, classified, discoveryDb, discoveryMax, worldKitMax);
}

Console.Error.WriteLine($"Unknown command: {args[0]}");
return 1;
