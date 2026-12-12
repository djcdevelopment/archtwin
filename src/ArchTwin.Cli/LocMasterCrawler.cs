using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ArchTwin.Cli;

/// <summary>
/// Polite, per-page SQLite-resumable Library of Congress HABS/HAER/HALS master index crawler
/// with deterministic Tier A/B/C/D and architectural rule tagging on ingest (zero GPU).
/// </summary>
public static class LocMasterCrawler
{
    private const string BaseUrl =
        "https://www.loc.gov/collections/historic-american-buildings-landscapes-and-engineering-records/?fo=json&c=100&at=results,pagination";

    private static readonly Regex ItemIdRe = new(@"/item/([a-z]{2}\d{4})/?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SheetRe = new(@"Measured\s+Drawing\(s\):\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PhotoRe = new(@"Photo\(s\):\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DataPageRe = new(@"Data\s+Page\(s\):\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SurveyRe = new(@"\b(HABS|HAER|HALS)\s+([A-Z]{2}-[A-Z0-9-]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex YearRe = new(@"\b(1[6-9]\d{2}|20[0-2]\d)\b", RegexOptions.Compiled);

    private static readonly Regex NonStructRe = new(
        @"\b(cemetery|cemeteries|graveyard|parkway|gardens?\s+only|landscape\s+plan|monument\s+plaque|statue|fountain|streetscape|vista|trees|orchard|grave\s+marker|highway\s+corridor|canal\s+prism)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Dictionary<string, string> StateAbbrev = new(StringComparer.OrdinalIgnoreCase)
    {
        ["al"] = "Alabama", ["ak"] = "Alaska", ["az"] = "Arizona", ["ar"] = "Arkansas", ["ca"] = "California",
        ["co"] = "Colorado", ["ct"] = "Connecticut", ["de"] = "Delaware", ["dc"] = "District of Columbia",
        ["fl"] = "Florida", ["ga"] = "Georgia", ["hi"] = "Hawaii", ["id"] = "Idaho", ["il"] = "Illinois",
        ["in"] = "Indiana", ["ia"] = "Iowa", ["ks"] = "Kansas", ["ky"] = "Kentucky", ["la"] = "Louisiana",
        ["me"] = "Maine", ["md"] = "Maryland", ["ma"] = "Massachusetts", ["mi"] = "Michigan", ["mn"] = "Minnesota",
        ["ms"] = "Mississippi", ["mo"] = "Missouri", ["mt"] = "Montana", ["ne"] = "Nebraska", ["nv"] = "Nevada",
        ["nh"] = "New Hampshire", ["nj"] = "New Jersey", ["nm"] = "New Mexico", ["ny"] = "New York",
        ["nc"] = "North Carolina", ["nd"] = "North Dakota", ["oh"] = "Ohio", ["ok"] = "Oklahoma", ["or"] = "Oregon",
        ["pa"] = "Pennsylvania", ["pr"] = "Puerto Rico", ["ri"] = "Rhode Island", ["sc"] = "South Carolina",
        ["sd"] = "South Dakota", ["tn"] = "Tennessee", ["tx"] = "Texas", ["ut"] = "Utah", ["vt"] = "Vermont",
        ["vi"] = "U.S. Virgin Islands", ["va"] = "Virginia", ["wa"] = "Washington", ["wv"] = "West Virginia",
        ["wi"] = "Wisconsin", ["wy"] = "Wyoming",
    };

    public static async Task<int> CrawlAsync(
        string dbPath = DiscoveryStore.DefaultDbPath,
        int maxPages = 0,
        int concurrency = 1,
        int delayMs = 4200)
    {
        var totalSw = Stopwatch.StartNew();
        using var conn = DiscoveryStore.Open(dbPath);
        var donePages = DiscoveryStore.GetCompletedPages(conn);

        using var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = Math.Max(2, concurrency),
        };
        using var http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30),
            DefaultRequestVersion = HttpVersion.Version11,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ArchTwin-Discovery/1.0 (+https://github.com/djcdevelopment/archtwin)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        // Probe page 1 first (unless already crawled, still probe pagination.total quickly)
        Console.WriteLine($"[crawl-loc] Probing LoC master pagination (done={donePages.Count} pages in {dbPath})...");
        var (firstDocs, totalPages, totalItems, probeRateLimited) = await FetchPageWithRetryAsync(http, 1, maxAttempts: 2);
        if (probeRateLimited)
        {
            Console.Error.WriteLine("[crawl-loc] LoC returned HTTP 429 / Cloudflare challenge on page 1 — IP cooldown still active; aborting cleanly.");
            return 2;
        }
        if (firstDocs is null)
        {
            Console.Error.WriteLine("[crawl-loc] Failed to fetch page 1 from loc.gov after retries.");
            return 1;
        }
        if (!donePages.Contains(1))
        {
            DiscoveryStore.SavePageBatch(conn, 1, firstDocs, 0);
            donePages.Add(1);
        }
        if (delayMs > 0) await Task.Delay(delayMs);

        int targetPages = maxPages > 0 ? Math.Min(maxPages, totalPages) : totalPages;
        var todo = Enumerable.Range(1, targetPages).Where(p => !donePages.Contains(p)).ToArray();
        Console.WriteLine($"[crawl-loc] Master collection: {totalItems:N0} items across {totalPages} pages | Target={targetPages} | Remaining={todo.Length} | Concurrency={concurrency}");

        if (todo.Length == 0)
        {
            PrintCrawlSummary(conn, totalSw.Elapsed);
            return 0;
        }

        using var cts = new CancellationTokenSource();
        bool rateLimited = false;
        object dbLock = new();
        int completedNow = 0;
        int failedNow = 0;
        using var sem = new SemaphoreSlim(Math.Clamp(concurrency, 1, 2));
        var tasks = new List<Task>(todo.Length);

        foreach (int page in todo)
        {
            if (cts.IsCancellationRequested) break;
            await sem.WaitAsync();
            if (cts.IsCancellationRequested) { sem.Release(); break; }
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    var (recs, _, _, hitRateLimit) = await FetchPageWithRetryAsync(http, page, maxAttempts: 3);
                    sw.Stop();
                    if (hitRateLimit)
                    {
                        lock (dbLock) { rateLimited = true; }
                        cts.Cancel();
                        Console.Error.WriteLine($"[crawl-loc] Hit LoC HTTP 429 / Cloudflare challenge on page {page} — stopping cleanly to avoid extending the 1-hour IP cooldown. Progress is saved in SQLite.");
                        return;
                    }
                    if (recs is not null)
                    {
                        lock (dbLock)
                        {
                            DiscoveryStore.SavePageBatch(conn, page, recs, sw.ElapsedMilliseconds);
                            completedNow++;
                            if (completedNow % 10 == 0 || completedNow == todo.Length)
                            {
                                double pct = 100.0 * (donePages.Count + completedNow) / targetPages;
                                double rate = completedNow / Math.Max(0.1, totalSw.Elapsed.TotalSeconds);
                                double etaMin = (todo.Length - completedNow) / Math.Max(0.01, rate) / 60.0;
                                Console.WriteLine($"  [crawl-loc] {donePages.Count + completedNow}/{targetPages} pages ({pct:F1}%) | {rate:F2} pg/s | ETA {etaMin:F1}m | last={recs.Count} items ({sw.ElapsedMilliseconds}ms)");
                            }
                        }
                    }
                    else
                    {
                        lock (dbLock)
                        {
                            DiscoveryStore.RecordPageError(conn, page, "retries_exhausted");
                            failedNow++;
                        }
                    }
                    if (delayMs > 0 && !cts.IsCancellationRequested) await Task.Delay(delayMs);
                }
                finally
                {
                    sem.Release();
                }
            }));
        }

        await Task.WhenAll(tasks);

        if (rateLimited)
        {
            PrintCrawlSummary(conn, totalSw.Elapsed);
            return 2;
        }

        // Second pass retry for any transient failed pages (only if not rate-limited)
        if (failedNow > 0)
        {
            Console.WriteLine($"[crawl-loc] Retrying {failedNow} transient failed pages serially with safe 4.5s spacing...");
            var retryPages = new List<int>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT page_num FROM crawl_pages WHERE status != 'ok' ORDER BY page_num";
                using var r = cmd.ExecuteReader();
                while (r.Read()) retryPages.Add(r.GetInt32(0));
            }
            foreach (int pg in retryPages)
            {
                await Task.Delay(Math.Max(4200, delayMs));
                var sw = Stopwatch.StartNew();
                var (recs, _, _, hitRateLimit) = await FetchPageWithRetryAsync(http, pg, maxAttempts: 3);
                sw.Stop();
                if (hitRateLimit)
                {
                    Console.Error.WriteLine($"[crawl-loc] Hit LoC rate limit during retry on page {pg} — stopping cleanly.");
                    PrintCrawlSummary(conn, totalSw.Elapsed);
                    return 2;
                }
                if (recs is not null)
                {
                    DiscoveryStore.SavePageBatch(conn, pg, recs, sw.ElapsedMilliseconds);
                    failedNow--;
                    Console.WriteLine($"  [crawl-loc] Recovered page {pg} ({recs.Count} items)");
                }
            }
        }

        PrintCrawlSummary(conn, totalSw.Elapsed);
        return failedNow > 10 ? 1 : 0;
    }

    private static async Task<(List<LocIndexRecord>? Records, int TotalPages, int TotalItems, bool RateLimited)> FetchPageWithRetryAsync(
        HttpClient http, int pageNum, int maxAttempts = 3)
    {
        string url = $"{BaseUrl}&sp={pageNum}";
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var resp = await http.GetAsync(url);
                int code = (int)resp.StatusCode;
                if (code == 429 || resp.Headers.Contains("cf-mitigated"))
                    return (null, 0, 0, true);
                if (code == 200)
                {
                    string body = await resp.Content.ReadAsStringAsync();
                    if (body.TrimStart().StartsWith('<'))
                        return (null, 0, 0, true);
                    var parsed = ParsePageJson(body, pageNum);
                    return (parsed.Records, parsed.TotalPages, parsed.TotalItems, false);
                }
                if (code is 500 or 502 or 503 or 504 or 520 or 522 or 524 or 525)
                {
                    int waitMs = (int)(Math.Pow(2, attempt) * 1500) + Random.Shared.Next(250, 750);
                    await Task.Delay(waitMs);
                    continue;
                }
                Console.Error.WriteLine($"  [crawl-loc] page {pageNum} HTTP {code} (attempt {attempt})");
                await Task.Delay(2500 * attempt);
            }
            catch (Exception ex)
            {
                if (attempt == maxAttempts)
                    Console.Error.WriteLine($"  [crawl-loc] page {pageNum} error after {maxAttempts} attempts: {ex.Message}");
                else
                    await Task.Delay((int)(Math.Pow(2, attempt) * 1200) + Random.Shared.Next(200, 600));
            }
        }
        return (null, 0, 0, false);
    }

    private static (List<LocIndexRecord> Records, int TotalPages, int TotalItems) ParsePageJson(string json, int pageNum)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        int totalPages = 459;
        int totalItems = 45882;
        if (root.TryGetProperty("pagination", out var pg) && pg.ValueKind == JsonValueKind.Object)
        {
            if (pg.TryGetProperty("total", out var tp) && tp.ValueKind == JsonValueKind.Number) totalPages = tp.GetInt32();
            if (pg.TryGetProperty("of", out var ofEl) && ofEl.ValueKind == JsonValueKind.Number) totalItems = ofEl.GetInt32();
        }

        var list = new List<LocIndexRecord>(100);
        if (!root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return (list, totalPages, totalItems);

        foreach (var el in results.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) continue;
            string rawUrl = GetStr(el, "url") ?? GetStr(el, "id") ?? "";
            var idMatch = ItemIdRe.Match(rawUrl);
            string itemId = idMatch.Success
                ? idMatch.Groups[1].Value.ToLowerInvariant()
                : SanitizeFallbackId(rawUrl);
            if (string.IsNullOrEmpty(itemId)) continue;

            string title = (GetStr(el, "title") ?? itemId).Trim();
            string desc = JoinStrings(el, "description");
            var subjects = ReadStringArray(el, "subject");
            string subjectsJson = JsonSerializer.Serialize(subjects);
            string locations = JoinStrings(el, "location");
            string otherTitle = JoinStrings(el, "other_title");
            string allText = $"{title} {desc} {string.Join(' ', subjects)} {otherTitle}";

            int sheets = MatchInt(SheetRe, desc);
            int photos = MatchInt(PhotoRe, desc);
            int dataPages = MatchInt(DataPageRe, desc);
            bool hasMd = sheets > 0 || desc.Contains("Measured Drawing", StringComparison.OrdinalIgnoreCase);

            string surveyId = "";
            string collection = "HABS";
            var sm = SurveyRe.Match(allText);
            if (sm.Success)
            {
                collection = sm.Groups[1].Value.ToUpperInvariant();
                surveyId = $"{collection} {sm.Groups[2].Value.ToUpperInvariant()}";
            }
            else
            {
                if (allText.Contains("HAER", StringComparison.OrdinalIgnoreCase) || allText.Contains("Engineering Record", StringComparison.OrdinalIgnoreCase))
                    collection = "HAER";
                else if (allText.Contains("HALS", StringComparison.OrdinalIgnoreCase) || allText.Contains("Landscapes Survey", StringComparison.OrdinalIgnoreCase))
                    collection = "HALS";
                surveyId = $"{collection} {itemId.ToUpperInvariant()}";
            }

            string state = ResolveState(itemId, locations, title);
            string year = ExtractYear(GetStr(el, "date"), allText);
            bool isNonStruct = (collection == "HALS" && !hasMd) || NonStructRe.IsMatch(title);

            string ruleArch = ClassifyRuleArchetype(allText, collection);
            string ruleRoof = ClassifyRuleRoof(allText);
            string ruleMat = ClassifyRuleMaterial(allText);

            // Initial deterministic tier (refined after TF-IDF uniqueness clustering!)
            string tier = isNonStruct ? "D"
                : hasMd && (sheets >= 3 || ruleArch != "standard") ? "A"
                : hasMd ? "B"
                : ruleArch != "standard" ? "C" : "D";

            string sourceUrl = rawUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? rawUrl.Replace("http://", "https://", StringComparison.OrdinalIgnoreCase)
                : $"https://www.loc.gov/item/{itemId}/";

            list.Add(new LocIndexRecord(
                itemId, surveyId, collection, title, state, year, sourceUrl,
                desc, subjectsJson, hasMd, sheets, photos, dataPages,
                tier, ruleArch, ruleRoof, ruleMat, isNonStruct, pageNum));
        }

        return (list, totalPages, totalItems);
    }

    private static string ClassifyRuleArchetype(string text, string collection)
    {
        string t = text.ToLowerInvariant();
        if (t.Contains("lighthouse")) return "lighthouse";
        if (t.Contains("octagon")) return "octagon_house";
        if (t.Contains("round barn") || t.Contains("polygonal barn")) return "round_barn";
        if (t.Contains("covered bridge")) return "covered_bridge";
        if (t.Contains("bridge") || t.Contains("viaduct") || t.Contains("aqueduct")) return "bridge";
        if (t.Contains("courthouse") || t.Contains("capitol") || t.Contains("rotunda") || t.Contains("statehouse")) return "courthouse";
        if (t.Contains("church") || t.Contains("cathedral") || t.Contains("chapel") || t.Contains("synagogue") || t.Contains("meetinghouse")) return "church";
        if (t.Contains("fort ") || t.Contains("fortification") || t.Contains("bastion") || t.Contains("armory") || t.Contains("arsenal")) return "fort";
        if (t.Contains("mansard") || t.Contains("second empire")) return "mansard_mansion";
        if (t.Contains("queen anne") || t.Contains("turret") || t.Contains("victorian")) return "victorian_turret";
        if (t.Contains("mansion") || t.Contains("plantation") || t.Contains("manor")) return "grand_estate";
        if (t.Contains("depot") || t.Contains("railroad station") || t.Contains("train station") || t.Contains("roundhouse")) return "railroad_depot";
        if (t.Contains("gristmill") || t.Contains("watermill") || t.Contains("windmill") || t.Contains("textile mill") || t.Contains("foundry") || t.Contains("furnace") || t.Contains("kiln")) return "industrial_mill";
        if (t.Contains("dam") || t.Contains("lock") || t.Contains("canal") || t.Contains("powerhouse") || t.Contains("waterworks")) return "civil_works";
        if (t.Contains("theater") || t.Contains("opera house") || t.Contains("auditorium") || t.Contains("library") || t.Contains("museum") || t.Contains("university")) return "civic_hall";
        if (t.Contains("barn") || t.Contains("granary") || t.Contains("silo") || t.Contains("stable")) return "barn";
        if (t.Contains("log cabin") || t.Contains("cabin")) return "cabin";
        if (collection == "HAER") return "haer_engineering";
        return "standard";
    }

    private static string ClassifyRuleRoof(string text)
    {
        string t = text.ToLowerInvariant();
        if (t.Contains("mansard")) return "mansard";
        if (t.Contains("gambrel")) return "gambrel";
        if (t.Contains("dome") || t.Contains("cupola") || t.Contains("rotunda")) return "dome";
        if (t.Contains("hip roof") || t.Contains("hipped")) return "hip";
        if (t.Contains("gable")) return "gable";
        return "unknown";
    }

    private static string ClassifyRuleMaterial(string text)
    {
        string t = text.ToLowerInvariant();
        if (t.Contains("iron") || t.Contains("steel")) return "metal";
        if (t.Contains("brick")) return "brick";
        if (t.Contains("limestone") || t.Contains("marble")) return "limestone";
        if (t.Contains("stone") || t.Contains("granite") || t.Contains("sandstone")) return "stone";
        if (t.Contains("concrete")) return "concrete";
        if (t.Contains("log")) return "log";
        if (t.Contains("wood") || t.Contains("timber") || t.Contains("clapboard") || t.Contains("frame")) return "timber";
        return "unknown";
    }

    private static string ResolveState(string itemId, string locations, string title)
    {
        if (itemId.Length >= 2 && StateAbbrev.TryGetValue(itemId[..2], out var st)) return st;
        foreach (var kv in StateAbbrev)
            if (locations.Contains(kv.Value, StringComparison.OrdinalIgnoreCase) || title.EndsWith(", " + kv.Key, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        return "USA";
    }

    private static string ExtractYear(string? dateField, string text)
    {
        if (!string.IsNullOrWhiteSpace(dateField))
        {
            var m = YearRe.Match(dateField);
            if (m.Success) return m.Value;
        }
        var tm = YearRe.Match(text);
        return tm.Success ? tm.Value : "";
    }

    private static int MatchInt(Regex re, string text)
    {
        var m = re.Match(text);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
    }

    private static string? GetStr(JsonElement el, string key) =>
        el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<string> ReadStringArray(JsonElement el, string key)
    {
        var list = new List<string>();
        if (!el.TryGetProperty(key, out var arr)) return list;
        if (arr.ValueKind == JsonValueKind.String) { list.Add(arr.GetString() ?? ""); return list; }
        if (arr.ValueKind != JsonValueKind.Array) return list;
        foreach (var item in arr.EnumerateArray())
            if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                list.Add(item.GetString()!.Trim());
        return list;
    }

    private static string JoinStrings(JsonElement el, string key) => string.Join(" | ", ReadStringArray(el, key));

    private static string SanitizeFallbackId(string url)
    {
        string tail = url.TrimEnd('/').Split('/').LastOrDefault() ?? "";
        return Regex.Replace(tail.ToLowerInvariant(), @"[^a-z0-9_-]", "");
    }

    private static void PrintCrawlSummary(SqliteConnection conn, TimeSpan elapsed)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*),
                SUM(has_measured_drawings),
                SUM(sheet_count),
                SUM(CASE WHEN tier='A' THEN 1 ELSE 0 END),
                SUM(CASE WHEN tier='B' THEN 1 ELSE 0 END),
                SUM(CASE WHEN tier='C' THEN 1 ELSE 0 END),
                SUM(CASE WHEN tier='D' THEN 1 ELSE 0 END)
            FROM loc_items;
            """;
        using var r = cmd.ExecuteReader();
        if (r.Read())
        {
            Console.WriteLine($"[crawl-loc] DONE in {elapsed.TotalSeconds:F1}s | total={r.GetInt64(0):N0} | measured={r.GetInt64(1):N0} (sheets={r.GetInt64(2):N0}) | TierA={r.GetInt64(3):N0} TierB={r.GetInt64(4):N0} TierC={r.GetInt64(5):N0} TierD={r.GetInt64(6):N0}");
        }
    }
}
