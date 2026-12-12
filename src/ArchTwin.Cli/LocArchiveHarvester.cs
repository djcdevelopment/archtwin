using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchTwin.Cli;

public sealed record HarvestedLocRecord(
    string Id,
    string SurveyId,
    string Title,
    string SourceUrl,
    string Location,
    string StateRegion,
    string YearBuilt,
    string ArchetypeHint,
    string CategoryHint,
    IReadOnlyList<string> Subjects,
    IReadOnlyList<string> Dates,
    string Description,
    IReadOnlyList<string> Notes);

public sealed record HarvestedLocPack(
    string Schema,
    string HarvestedAtUtc,
    int TotalCount,
    IReadOnlyList<HarvestedLocRecord> Records);

public static class LocArchiveHarvester
{
    private const string CollectionBaseUrl =
        "https://www.loc.gov/collections/historic-american-buildings-landscapes-and-engineering-records/";

    private static readonly (string Query, string Category, string Archetype, int TargetCount)[] Queries =
    [
        ("lighthouse measured drawings", "Lighthouses & Towers", "lighthouse", 5),
        ("octagon house", "Octagon & Round Houses", "octagon_house", 4),
        ("octagonal barn", "Round & Polygonal Barns", "round_barn", 2),
        ("circular barn", "Round & Polygonal Barns", "round_barn", 2),
        ("courthouse dome", "Civic & Monumental Domes", "courthouse", 5),
        ("second empire mansard", "Mansard Mansions", "mansard_mansion", 4),
        ("queen anne turret house", "Victorian Turret Estates", "victorian_turret", 4),
        ("church steeple measured drawings", "Churches & Steeples", "church", 5),
        ("covered bridge", "Bridges & Engineering", "covered_bridge", 5),
        ("gristmill stone mill", "Forts & Stone Mills", "fort_mill", 2),
        ("fort bastion", "Forts & Stone Mills", "fort_mill", 2),
        ("railroad depot", "Depots & Grand Estates", "grand_estate", 2),
        ("plantation mansion portico", "Depots & Grand Estates", "grand_estate", 2),
    ];

    private static readonly HashSet<string> ExcludedCuratedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "co0395", "va0044", "tx1037", "ak0535", "pa0119", "tn0304",
        "mt0702", "tx1238", "md2171", "tn0305",
    };

    private static readonly Regex ItemSlugRegex = new(@"/item/([a-z]{2}\d{3,6})/?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SurveyNumberRegex = new(@"Survey number:\s*([^\r\n|]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex YearRegex = new(@"\b(1[6-9]\d{2}|20[0-2]\d)\b", RegexOptions.Compiled);
    private static readonly Regex StateCodeRegex = new(@",\s*([A-Z]{2})\s*$", RegexOptions.Compiled);

    private static readonly Dictionary<string, string> StateCodeToName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AL"] = "Alabama", ["AK"] = "Alaska", ["AZ"] = "Arizona", ["AR"] = "Arkansas", ["CA"] = "California",
        ["CO"] = "Colorado", ["CT"] = "Connecticut", ["DE"] = "Delaware", ["DC"] = "District of Columbia",
        ["FL"] = "Florida", ["GA"] = "Georgia", ["HI"] = "Hawaii", ["ID"] = "Idaho", ["IL"] = "Illinois",
        ["IN"] = "Indiana", ["IA"] = "Iowa", ["KS"] = "Kansas", ["KY"] = "Kentucky", ["LA"] = "Louisiana",
        ["ME"] = "Maine", ["MD"] = "Maryland", ["MA"] = "Massachusetts", ["MI"] = "Michigan", ["MN"] = "Minnesota",
        ["MS"] = "Mississippi", ["MO"] = "Missouri", ["MT"] = "Montana", ["NE"] = "Nebraska", ["NV"] = "Nevada",
        ["NH"] = "New Hampshire", ["NJ"] = "New Jersey", ["NM"] = "New Mexico", ["NY"] = "New York",
        ["NC"] = "North Carolina", ["ND"] = "North Dakota", ["OH"] = "Ohio", ["OK"] = "Oklahoma", ["OR"] = "Oregon",
        ["PA"] = "Pennsylvania", ["PR"] = "Puerto Rico", ["RI"] = "Rhode Island", ["SC"] = "South Carolina",
        ["SD"] = "South Dakota", ["TN"] = "Tennessee", ["TX"] = "Texas", ["UT"] = "Utah", ["VT"] = "Vermont",
        ["VA"] = "Virginia", ["VI"] = "Virgin Islands", ["WA"] = "Washington", ["WV"] = "West Virginia",
        ["WI"] = "Wisconsin", ["WY"] = "Wyoming",
    };

    public static async Task<HarvestedLocPack> HarvestAsync(string outputPath, int maxTotal = 46, CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ArchTwin/1.0 (+https://github.com/djcdevelopment/archtwin)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        var seen = new HashSet<string>(ExcludedCuratedIds, StringComparer.OrdinalIgnoreCase);
        var records = new List<HarvestedLocRecord>(maxTotal);

        foreach (var (query, category, archetype, targetCount) in Queries)
        {
            if (records.Count >= maxTotal) break;
            string url = $"{CollectionBaseUrl}?fo=json&q={Uri.EscapeDataString(query)}&c=10";
            Console.WriteLine($"  [LoC] Query '{query}' (target {targetCount})...");

            string? json = await FetchWithRetryAsync(http, url, ct);
            if (json is null)
            {
                Console.WriteLine($"  [LoC] WARN: skipped query '{query}' after retry.");
                continue;
            }

            var candidates = ParseResults(json, category, archetype);
            // Prefer records with measured drawings first, then richest notes/descriptions
            var ordered = candidates
                .OrderByDescending(c => c.Description.Contains("Measured Drawing", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenByDescending(c => c.Notes.Count)
                .ToList();

            int added = 0;
            foreach (var rec in ordered)
            {
                if (added >= targetCount || records.Count >= maxTotal) break;
                if (!seen.Add(rec.Id)) continue;
                records.Add(rec);
                added++;
            }
            Console.WriteLine($"        -> harvested {added} unique items (running total: {records.Count})");
            await Task.Delay(150, ct);
        }

        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var pack = new HarvestedLocPack("ArchTwinLocHarvest.v1", utc, records.Count, records);

        string? dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        };
        File.WriteAllText(outputPath, JsonSerializer.Serialize(pack, opts), Encoding.UTF8);
        Console.WriteLine($"[LoC] Saved {records.Count} real HABS/HAER/HALS records to {outputPath}");
        return pack;
    }

    private static async Task<string?> FetchWithRetryAsync(HttpClient http, string url, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var resp = await http.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode)
                    return await resp.Content.ReadAsStringAsync(ct);
                Console.WriteLine($"        HTTP {(int)resp.StatusCode} on attempt {attempt}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"        Request error on attempt {attempt}: {ex.Message}");
            }
            if (attempt < 2) await Task.Delay(1200, ct);
        }
        return null;
    }

    private static List<HarvestedLocRecord> ParseResults(string json, string category, string archetype)
    {
        var list = new List<HarvestedLocRecord>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in results.EnumerateArray())
        {
            string rawUrl = GetString(el, "url") ?? GetString(el, "id") ?? "";
            var slugMatch = ItemSlugRegex.Match(rawUrl);
            if (!slugMatch.Success) continue;
            string slug = slugMatch.Groups[1].Value.ToLowerInvariant();
            string sourceUrl = $"https://www.loc.gov/item/{slug}/";

            string title = (GetString(el, "title") ?? "").Trim();
            if (string.IsNullOrWhiteSpace(title)) continue;

            var subjects = ReadStringArray(el, "subject");
            var descList = ReadStringArray(el, "description");
            string description = string.Join(" | ", descList);
            var locations = ReadStringArray(el, "location");

            var notes = new List<string>();
            string callNumber = "";
            string placeTitle = "";
            string createdPubDate = "";

            if (el.TryGetProperty("item", out var itemEl) && itemEl.ValueKind == JsonValueKind.Object)
            {
                notes.AddRange(ReadStringArray(itemEl, "notes"));
                callNumber = (GetString(itemEl, "call_number") ?? "").Trim();
                createdPubDate = (GetString(itemEl, "created_published_date") ?? "").Trim();
                if (itemEl.TryGetProperty("place", out var placeEl) && placeEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var p in placeEl.EnumerateArray())
                    {
                        string pt = GetString(p, "title") ?? "";
                        if (!string.IsNullOrWhiteSpace(pt)) { placeTitle = pt; break; }
                    }
                }
            }

            string surveyId = ExtractSurveyId(notes, callNumber, slug);
            var dates = new List<string>();
            string yearBuilt = ExtractYearBuilt(notes, dates);
            if (!string.IsNullOrWhiteSpace(createdPubDate)) dates.Add(createdPubDate);

            string location = !string.IsNullOrWhiteSpace(placeTitle)
                ? placeTitle.Replace(" -- ", ", ")
                : string.Join(", ", locations);
            string stateRegion = ExtractStateName(title, placeTitle, locations);

            list.Add(new HarvestedLocRecord(
                Id: slug,
                SurveyId: surveyId,
                Title: title,
                SourceUrl: sourceUrl,
                Location: location,
                StateRegion: stateRegion,
                YearBuilt: yearBuilt,
                ArchetypeHint: archetype,
                CategoryHint: category,
                Subjects: subjects,
                Dates: dates,
                Description: description,
                Notes: notes));
        }
        return list;
    }

    private static string ExtractSurveyId(List<string> notes, string callNumber, string slug)
    {
        foreach (string n in notes)
        {
            var m = SurveyNumberRegex.Match(n);
            if (m.Success) return m.Groups[1].Value.Trim();
        }
        if (!string.IsNullOrWhiteSpace(callNumber))
        {
            string trimmed = callNumber.Trim().TrimEnd('-');
            if (trimmed.Length <= 28) return trimmed;
        }
        return $"HABS/HAER {slug.ToUpperInvariant()}";
    }

    private static string ExtractYearBuilt(List<string> notes, List<string> datesOut)
    {
        string best = "";
        foreach (string n in notes)
        {
            if (n.Contains("dates:", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("Initial Construction", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("Built", StringComparison.OrdinalIgnoreCase))
            {
                datesOut.Add(n.Trim());
                if (string.IsNullOrEmpty(best))
                {
                    var m = YearRegex.Match(n);
                    if (m.Success) best = m.Groups[1].Value;
                }
            }
        }
        if (string.IsNullOrEmpty(best))
        {
            foreach (string n in notes)
            {
                var m = YearRegex.Match(n);
                if (m.Success) { best = m.Groups[1].Value; break; }
            }
        }
        return best;
    }

    private static string ExtractStateName(string title, string placeTitle, List<string> locations)
    {
        var m = StateCodeRegex.Match(title);
        if (m.Success && StateCodeToName.TryGetValue(m.Groups[1].Value, out var name))
            return name;

        if (!string.IsNullOrWhiteSpace(placeTitle))
        {
            string first = placeTitle.Split("--", StringSplitOptions.TrimEntries)[0];
            if (!string.IsNullOrWhiteSpace(first)) return first;
        }

        foreach (string loc in locations)
        {
            foreach (var kv in StateCodeToName)
            {
                if (string.Equals(loc, kv.Value, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
        }
        return "United States";
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<string> ReadStringArray(JsonElement el, string prop)
    {
        var list = new List<string>();
        if (!el.TryGetProperty(prop, out var arr)) return list;
        if (arr.ValueKind == JsonValueKind.String)
        {
            string? s = arr.GetString();
            if (!string.IsNullOrWhiteSpace(s)) list.Add(s.Trim());
        }
        else if (arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    string? s = item.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) list.Add(s.Trim());
                }
            }
        }
        return list;
    }
}
