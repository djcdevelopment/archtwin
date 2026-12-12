using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ArchTwin.Cli;

/// <summary>
/// 24-core pure-.NET 10 sparse TF-IDF + L2-normalized spherical K-Means++ architectural
/// uniqueness clusterer, diversity-balanced prioritizer, and corpus map generator.
/// </summary>
public static class UniquenessClusterer
{
    private const int FixedSeed = 42;
    private const int MaxIterations = 10;
    private const int MaxVocabSize = 4096;

    private const float WeightArchetype = 3.0f;
    private const float WeightSubjectPhrase = 2.5f;
    private const float WeightSubjectWord = 1.0f;
    private const float WeightRoof = 2.0f;
    private const float WeightTitle = 1.5f;
    private const float WeightMaterial = 1.5f;
    private const float WeightCollection = 1.5f;

    private static readonly FrozenSet<string> StopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Articles, prepositions, conjunctions, generic descriptors
        "the", "and", "for", "with", "from", "that", "this", "into", "onto", "over", "under",
        "above", "below", "about", "through", "after", "before", "between", "across", "along",
        "opposite", "adjacent", "behind", "beyond", "near", "vicinity", "circa", "part", "portion",
        "also", "known", "formerly", "originally", "now", "currently", "extant", "demolished",
        "moved", "relocated", "remains", "site", "property", "complex", "unit", "number", "nos",
        "bldg", "bldgs", "building", "buildings", "structure", "structures", "historic", "historical",
        "architectural", "element", "elements", "style", "styles",
        "national", "federal", "municipal", "public", "private", "former", "old", "new",
        "first", "second", "third", "fourth", "fifth", "main", "high", "broad", "grand", "great",
        "little", "big", "small", "large", "long", "short", "upper", "lower", "central", "middle",
        "inner", "outer", "front", "rear", "side", "left", "right", "end", "saint",

        // Directions & street/address tokens
        "north", "south", "east", "west", "northeast", "northwest", "southeast", "southwest",
        "northern", "southern", "eastern", "western",
        "street", "road", "avenue", "boulevard", "drive", "lane", "place", "circle", "parkway",
        "highway", "route", "turnpike", "pike", "trail", "path", "alley", "way", "intersection",
        "junction", "corner", "block", "lot", "mile", "miles", "feet", "foot", "yard", "yards",
        "acre", "acres", "tract", "parcel", "section", "range", "township", "county", "parish",
        "borough", "census", "area", "city", "town", "village", "hamlet", "district", "subdivision",
        "creek", "river", "lake", "bay", "cape", "mount", "mountain", "hill", "hills", "valley",
        "ridge", "falls", "springs", "beach", "island", "islands", "peninsula", "fork", "branch",
        "hollow", "run", "bend", "crossing", "pass", "gap", "cove", "sound", "inlet", "strait",
        "marsh", "swamp", "plains", "prairie", "woods", "forest", "grove", "field", "meadow",
        "bluff", "cliff", "rock", "flat", "flats", "bottom", "center", "centre", "heights", "view",

        // US states, territories & national names
        "united", "states", "america", "american", "usa", "state",
        "alabama", "alaska", "arizona", "arkansas", "california", "colorado", "connecticut",
        "delaware", "florida", "georgia", "hawaii", "idaho", "illinois", "indiana", "iowa",
        "kansas", "kentucky", "louisiana", "maine", "maryland", "massachusetts", "michigan",
        "minnesota", "mississippi", "missouri", "montana", "nebraska", "nevada", "hampshire",
        "jersey", "mexico", "york", "carolina", "dakota", "ohio", "oklahoma", "oregon",
        "pennsylvania", "rhode", "tennessee", "texas", "utah", "vermont", "virginia",
        "washington", "wisconsin", "wyoming", "columbia", "puerto", "rico", "virgin", "guam",
        "samoa", "mariana",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> StatePostalCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "al", "ak", "az", "ar", "ca", "co", "ct", "de", "dc", "fl", "ga", "hi", "id", "il", "in",
        "ia", "ks", "ky", "la", "me", "md", "ma", "mi", "mn", "ms", "mo", "mt", "ne", "nv", "nh",
        "nj", "nm", "ny", "nc", "nd", "oh", "ok", "or", "pa", "pr", "ri", "sc", "sd", "tn", "tx",
        "ut", "vt", "vi", "va", "wa", "wv", "wi", "wy", "gu", "as", "mp",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> MetaSubjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "united states", "historic sites", "historic buildings", "historic preservation",
        "architecture", "world heritage sites", "cities & towns", "villages",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> LowPriorityLabelTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "domestic life", "religions", "african americans", "alaska natives", "native americans",
        "civil rights", "war (world war ii)", "gold rushes", "world war ii", "people", "history",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] AddressSegmentMarkers =
    [
        " road", " street", " avenue", " boulevard", " highway", " route ", " drive", " lane",
        " place", " parkway", " turnpike", " pike", " mile ", " intersection", " block ", " lot ",
        " vicinity", " county", " borough", " parish", " census area", " township",
        "north of ", "south of ", "east of ", "west of ", "northeast of ", "northwest of ",
        "southeast of ", "southwest of ", "between ", "spanning ",
    ];

    private static readonly FrozenDictionary<string, string> ArchetypeDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["lighthouse"] = "Lighthouses",
            ["octagon_house"] = "Octagon Houses",
            ["round_barn"] = "Round Barns",
            ["covered_bridge"] = "Covered Bridges",
            ["bridge"] = "Bridges",
            ["courthouse"] = "Courthouses",
            ["church"] = "Churches",
            ["fort"] = "Forts & Fortifications",
            ["mansard_mansion"] = "Second Empire Mansard",
            ["victorian_turret"] = "Victorian Turret",
            ["grand_estate"] = "Grand Estates",
            ["railroad_depot"] = "Railroad Depots",
            ["industrial_mill"] = "Industrial Mills",
            ["civil_works"] = "Civil Works",
            ["civic_hall"] = "Civic Halls",
            ["barn"] = "Barns",
            ["cabin"] = "Log Cabins",
            ["haer_engineering"] = "HAER Engineering",
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, string> RoofDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["mansard"] = "Mansard Roof",
            ["gambrel"] = "Gambrel Roof",
            ["dome"] = "Domes",
            ["hip"] = "Hip Roof",
            ["gable"] = "Gable Roof",
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, string> MaterialDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["metal"] = "Iron & Steel",
            ["brick"] = "Brick",
            ["limestone"] = "Limestone",
            ["stone"] = "Stone",
            ["concrete"] = "Concrete",
            ["log"] = "Log",
            ["timber"] = "Timber",
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private sealed record ItemRow(
        string ItemId,
        string SurveyId,
        string Collection,
        string Title,
        string StateRegion,
        string SubjectsJson,
        bool HasMeasuredDrawings,
        int SheetCount,
        string RuleArchetype,
        string RuleRoof,
        string RuleMaterial,
        bool IsNonStructure);

    private readonly record struct SparseVec(int[] TermIds, float[] Weights);

    private sealed record ClusterSummary(
        int ClusterId,
        string Label,
        int ItemCount,
        int MeasuredCount,
        string TopSubjects,
        string ExemplarId,
        string ExemplarTitle,
        double MeanUniqueness);

    public static int Run(
        string dbPath = DiscoveryStore.DefaultDbPath,
        int k = 80,
        string reportPath = "docs/LOC-45K-CORPUS-MAP.md")
    {
        var totalSw = Stopwatch.StartNew();
        using var conn = DiscoveryStore.Open(dbPath);

        var loadSw = Stopwatch.StartNew();
        var items = LoadItems(conn);
        loadSw.Stop();

        int n = items.Count;
        if (n == 0)
        {
            Console.Error.WriteLine($"[cluster-loc] No items found in loc_items ({dbPath}). Run crawl-loc first.");
            return 1;
        }

        int requestedK = Math.Min(n, Math.Min(Math.Max(1, k), Math.Max(4, n / 20)));

        // Step 2: Parallel tokenization & L2-normalized sparse TF-IDF vectors
        var tfidfSw = Stopwatch.StartNew();
        var (vectors, vocab, parsedSubjects, subjectWords) = BuildTfIdfVectors(items);
        tfidfSw.Stop();

        // Step 3: Deterministic spherical K-Means++ (seed=42, 10 iterations, Parallel.For)
        var kmSw = Stopwatch.StartNew();
        var (rawAssignments, rawSims, rawCentroids, rawK) = RunSphericalKMeansPlusPlus(
            vectors, vocab.Length, requestedK, FixedSeed, MaxIterations);
        kmSw.Stop();

        // Step 4: Score uniqueness, refine tiers, label clusters, and diversity-balance priority_rank
        var rankSw = Stopwatch.StartNew();
        var (clusterIds, uniquenessScores, priorityRanks, tiers, clusters) = ScoreAndRank(
            items, parsedSubjects, vocab, subjectWords, rawAssignments, rawSims, rawCentroids, rawK);
        rankSw.Stop();

        // Step 5: Persist to SQLite in ONE fast WAL transaction
        var dbSw = Stopwatch.StartNew();
        PersistResults(conn, items, clusterIds, uniquenessScores, priorityRanks, tiers, clusters);
        dbSw.Stop();

        totalSw.Stop();

        // Step 6: Generate executive Markdown report
        WriteReport(
            reportPath, dbPath, items, clusterIds, uniquenessScores, priorityRanks, tiers, clusters,
            vocab.Length, loadSw.ElapsedMilliseconds, tfidfSw.ElapsedMilliseconds,
            kmSw.ElapsedMilliseconds, rankSw.ElapsedMilliseconds, dbSw.ElapsedMilliseconds,
            totalSw.ElapsedMilliseconds);

        int measuredCount = 0;
        int tierACount = 0;
        for (int i = 0; i < n; i++)
        {
            if (items[i].HasMeasuredDrawings) measuredCount++;
            if (tiers[i] == "A") tierACount++;
        }

        double msPerItem = totalSw.Elapsed.TotalMilliseconds / n;
        Console.WriteLine(
            $"[cluster-loc] DONE in {totalSw.ElapsedMilliseconds:N0}ms ({msPerItem:F3} ms/item) | " +
            $"N={n:N0} | measured={measuredCount:N0} | TierA={tierACount:N0} | " +
            $"K={clusters.Count} | V={vocab.Length:N0} | " +
            $"load={loadSw.ElapsedMilliseconds}ms tfidf={tfidfSw.ElapsedMilliseconds}ms " +
            $"kmeans={kmSw.ElapsedMilliseconds}ms rank={rankSw.ElapsedMilliseconds}ms db={dbSw.ElapsedMilliseconds}ms | " +
            $"report={reportPath}");

        return 0;
    }

    private static List<ItemRow> LoadItems(SqliteConnection conn)
    {
        var items = new List<ItemRow>(46000);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                item_id, survey_id, collection, title, state_region, subjects_json,
                has_measured_drawings, sheet_count, rule_archetype, rule_roof,
                rule_material, is_non_structure
            FROM loc_items
            ORDER BY item_id ASC;
            """;

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            items.Add(new ItemRow(
                ItemId: r.GetString(0),
                SurveyId: r.GetString(1),
                Collection: r.GetString(2),
                Title: r.GetString(3),
                StateRegion: r.GetString(4),
                SubjectsJson: r.GetString(5),
                HasMeasuredDrawings: r.GetInt32(6) != 0,
                SheetCount: r.GetInt32(7),
                RuleArchetype: r.GetString(8),
                RuleRoof: r.GetString(9),
                RuleMaterial: r.GetString(10),
                IsNonStructure: r.GetInt32(11) != 0));
        }

        return items;
    }

    private static (SparseVec[] Vectors, string[] Vocab, string[][] ParsedSubjects, HashSet<string> SubjectWords) BuildTfIdfVectors(List<ItemRow> items)
    {
        int n = items.Count;
        var rawTokens = new Dictionary<string, float>[n];
        var parsedSubjects = new string[n][];

        // Parallel pass 1: tokenize each record + accumulate thread-local DF & weighted TF signal
        var globalDf = new Dictionary<string, int>(16384, StringComparer.Ordinal);
        var globalSignal = new Dictionary<string, double>(16384, StringComparer.Ordinal);
        var globalSubjectWords = new HashSet<string>(4096, StringComparer.Ordinal);
        object mergeLock = new();

        Parallel.For(
            0,
            n,
            () => (
                Df: new Dictionary<string, int>(4096, StringComparer.Ordinal),
                Signal: new Dictionary<string, double>(4096, StringComparer.Ordinal),
                SubjWords: new HashSet<string>(1024, StringComparer.Ordinal),
                FieldSeen: new HashSet<string>(32, StringComparer.Ordinal)),
            (i, _, local) =>
            {
                var docTokens = new Dictionary<string, float>(20, StringComparer.Ordinal);
                parsedSubjects[i] = ExtractTokens(items[i], docTokens, local.FieldSeen, local.SubjWords);
                rawTokens[i] = docTokens;

                foreach (var (term, weight) in docTokens)
                {
                    local.Df.TryGetValue(term, out int c);
                    local.Df[term] = c + 1;

                    local.Signal.TryGetValue(term, out double s);
                    local.Signal[term] = s + weight;
                }

                return local;
            },
            local =>
            {
                lock (mergeLock)
                {
                    foreach (var (term, c) in local.Df)
                    {
                        globalDf.TryGetValue(term, out int cur);
                        globalDf[term] = cur + c;
                    }
                    foreach (var (term, s) in local.Signal)
                    {
                        globalSignal.TryGetValue(term, out double cur);
                        globalSignal[term] = cur + s;
                    }
                    globalSubjectWords.UnionWith(local.SubjWords);
                }
            });

        // Filter vocabulary: df >= 3 (relaxed only for tiny corpora < 30 rows) and df <= 0.45 * N
        int minDf = n >= 30 ? 3 : Math.Max(1, n / 10);
        int maxDf = Math.Max(minDf, (int)Math.Floor(0.45 * n));

        var candidates = new List<(string Term, double Score, float Idf)>(Math.Min(globalDf.Count, 16384));
        foreach (var (term, df) in globalDf)
        {
            if (df < minDf || df > maxDf) continue;
            double idf = Math.Log((1.0 + n) / (1.0 + df)) + 1.0;
            double signal = globalSignal[term] * idf;

            // Always favor structured rule tags and subject phrases over stray title words
            if (term.StartsWith("arch:", StringComparison.Ordinal) ||
                term.StartsWith("roof:", StringComparison.Ordinal) ||
                term.StartsWith("mat:", StringComparison.Ordinal))
            {
                signal *= 1.5;
            }
            else if (term.StartsWith("s:", StringComparison.Ordinal))
            {
                signal *= 1.25;
            }

            candidates.Add((term, signal, (float)idf));
        }

        // Fallback if tiny degenerate corpus had every term filtered by maxDf
        if (candidates.Count == 0 && globalDf.Count > 0)
        {
            foreach (var (term, df) in globalDf)
            {
                double idf = Math.Log((1.0 + n) / (1.0 + df)) + 1.0;
                candidates.Add((term, globalSignal[term] * idf, (float)idf));
            }
        }

        candidates.Sort(static (a, b) =>
        {
            int cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Term, b.Term);
        });

        int vocabSize = Math.Min(MaxVocabSize, candidates.Count);
        var vocab = new string[vocabSize];
        var idfArr = new float[vocabSize];
        var termToId = new Dictionary<string, int>(vocabSize, StringComparer.Ordinal);
        for (int idx = 0; idx < vocabSize; idx++)
        {
            vocab[idx] = candidates[idx].Term;
            idfArr[idx] = candidates[idx].Idf;
            termToId[candidates[idx].Term] = idx;
        }

        // Parallel pass 2: build sorted, L2-normalized sparse TF-IDF vector per item
        var vectors = new SparseVec[n];
        Parallel.For(0, n, i =>
        {
            var doc = rawTokens[i];
            if (doc.Count == 0 || vocabSize == 0)
            {
                vectors[i] = new SparseVec([], []);
                return;
            }

            // First count matching terms so we allocate exact arrays
            int count = 0;
            foreach (var key in doc.Keys)
            {
                if (termToId.ContainsKey(key)) count++;
            }

            if (count == 0)
            {
                vectors[i] = new SparseVec([], []);
                return;
            }

            var termIds = new int[count];
            var weights = new float[count];
            int pos = 0;
            float normSq = 0f;

            foreach (var (term, tfWeight) in doc)
            {
                if (!termToId.TryGetValue(term, out int tid)) continue;
                float w = tfWeight * idfArr[tid];
                termIds[pos] = tid;
                weights[pos] = w;
                normSq += w * w;
                pos++;
            }

            Array.Sort(termIds, weights);

            if (normSq > 1e-12f)
            {
                float invNorm = 1f / MathF.Sqrt(normSq);
                for (int j = 0; j < count; j++)
                {
                    weights[j] *= invNorm;
                }
            }

            vectors[i] = new SparseVec(termIds, weights);
        });

        return (vectors, vocab, parsedSubjects, globalSubjectWords);
    }

    private static string[] ExtractTokens(
        ItemRow item,
        Dictionary<string, float> target,
        HashSet<string> fieldSeen,
        HashSet<string> subjectWords)
    {
        // 1. Subjects (2.5x — highest architectural signal)
        string[] subjects = ParseSubjects(item.SubjectsJson);
        if (subjects.Length > 0)
        {
            fieldSeen.Clear();
            foreach (string rawSubj in subjects)
            {
                string norm = NormalizeSubjectPhrase(rawSubj);
                if (norm.Length < 3 || MetaSubjects.Contains(norm)) continue;

                string phraseKey = "s:" + norm;
                if (fieldSeen.Add(phraseKey))
                {
                    AddWeight(target, phraseKey, WeightSubjectPhrase);
                }

                // Also emit normalized constituent words for cross-subject / title linkage
                AddWordsFromSpan(norm.AsSpan(), WeightSubjectWord, target, fieldSeen, subjectWords);
            }
        }

        // 2. Title (1.5x, stripping trailing City/County/State & street-address clauses)
        if (!string.IsNullOrWhiteSpace(item.Title))
        {
            fieldSeen.Clear();
            AddTitleTokens(item.Title, target, fieldSeen);
        }

        // 3. Rule Archetype (3.0x)
        if (!string.IsNullOrWhiteSpace(item.RuleArchetype) &&
            !item.RuleArchetype.Equals("standard", StringComparison.OrdinalIgnoreCase) &&
            !item.RuleArchetype.Equals("unknown", StringComparison.OrdinalIgnoreCase))
        {
            AddWeight(target, "arch:" + item.RuleArchetype.ToLowerInvariant(), WeightArchetype);
        }

        // 4. Rule Roof (2.0x)
        if (!string.IsNullOrWhiteSpace(item.RuleRoof) &&
            !item.RuleRoof.Equals("unknown", StringComparison.OrdinalIgnoreCase))
        {
            AddWeight(target, "roof:" + item.RuleRoof.ToLowerInvariant(), WeightRoof);
        }

        // 5. Rule Material (1.5x)
        if (!string.IsNullOrWhiteSpace(item.RuleMaterial) &&
            !item.RuleMaterial.Equals("unknown", StringComparison.OrdinalIgnoreCase))
        {
            AddWeight(target, "mat:" + item.RuleMaterial.ToLowerInvariant(), WeightMaterial);
        }

        // 6. Collection (1.5x)
        if (!string.IsNullOrWhiteSpace(item.Collection))
        {
            AddWeight(target, "col:" + item.Collection.ToLowerInvariant(), WeightCollection);
        }

        return subjects;
    }

    private static string[] ParseSubjects(string subjectsJson)
    {
        if (string.IsNullOrWhiteSpace(subjectsJson) || subjectsJson == "[]")
            return [];

        try
        {
            var arr = JsonSerializer.Deserialize<string[]>(subjectsJson);
            return arr is { Length: > 0 } ? arr : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string NormalizeSubjectPhrase(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        bool prevSpace = true;
        foreach (char ch in raw)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
                prevSpace = false;
            }
        }

        int len = sb.Length;
        while (len > 0 && sb[len - 1] == ' ') len--;
        return len == sb.Length ? sb.ToString() : sb.ToString(0, len);
    }

    private static void AddTitleTokens(
        string title,
        Dictionary<string, float> target,
        HashSet<string> fieldSeen)
    {
        // Canonical LOC titles follow: "Landmark Name[, Sub-structure][, Street Address], City, County, ST"
        string[] parts = title.Split(',');
        int keepCount = parts.Length;

        if (parts.Length >= 4)
        {
            string last = parts[^1].Trim();
            keepCount = IsStateToken(last) ? parts.Length - 3 : parts.Length - 2;
            if (keepCount < 1) keepCount = 1;
        }
        else if (parts.Length == 3)
        {
            string last = parts[^1].Trim();
            keepCount = IsStateToken(last) ? 1 : 2;
        }
        else if (parts.Length == 2 && IsStateToken(parts[1].Trim()))
        {
            keepCount = 1;
        }

        for (int p = 0; p < keepCount; p++)
        {
            string seg = parts[p].Trim();
            if (seg.Length == 0) continue;
            if (p > 0 && LooksLikeAddressOrGeoSegment(seg)) continue;
            AddWordsFromSpan(seg.AsSpan(), WeightTitle, target, fieldSeen);
        }
    }

    private static bool IsStateToken(string segment)
    {
        if (segment.Length == 2 && StatePostalCodes.Contains(segment)) return true;
        if (segment.Length <= 24 && StopWords.Contains(segment)) return true;
        return false;
    }

    private static bool LooksLikeAddressOrGeoSegment(string segment)
    {
        if (char.IsAsciiDigit(segment[0])) return true;
        string lower = " " + segment.ToLowerInvariant() + " ";
        foreach (string marker in AddressSegmentMarkers)
        {
            if (lower.Contains(marker, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static void AddWordsFromSpan(
        ReadOnlySpan<char> text,
        float weight,
        Dictionary<string, float> target,
        HashSet<string> fieldSeen,
        HashSet<string>? recordInto = null)
    {
        int i = 0;
        int len = text.Length;
        Span<char> buf = stackalloc char[64];

        while (i < len)
        {
            while (i < len && !char.IsAsciiLetter(text[i])) i++;
            int start = i;
            int outLen = 0;
            while (i < len && char.IsAsciiLetter(text[i]))
            {
                if (outLen < buf.Length)
                    buf[outLen++] = char.ToLowerInvariant(text[i]);
                i++;
            }

            if (outLen < 3 || outLen >= buf.Length) continue;
            // Skip tokens attached to digits (e.g. "2nd", "10a")
            if ((start > 0 && char.IsAsciiDigit(text[start - 1])) ||
                (i < len && char.IsAsciiDigit(text[i])))
            {
                continue;
            }

            string word = new string(buf[..outLen]);
            if (StopWords.Contains(word)) continue;

            string stem = Singularize(word);
            if (stem.Length < 3 || StopWords.Contains(stem)) continue;

            string key = "w:" + stem;
            recordInto?.Add(key);
            if (fieldSeen.Add(key))
            {
                AddWeight(target, key, weight);
            }
        }
    }

    private static string Singularize(string word)
    {
        int len = word.Length;
        if (len <= 3) return word;
        if (word.EndsWith("works", StringComparison.Ordinal) ||
            word.EndsWith("barracks", StringComparison.Ordinal) ||
            word.EndsWith("series", StringComparison.Ordinal) ||
            word.EndsWith("ss", StringComparison.Ordinal) ||
            word.EndsWith("us", StringComparison.Ordinal) ||
            word.EndsWith("is", StringComparison.Ordinal))
        {
            return word;
        }
        if (len > 4 && word.EndsWith("ies", StringComparison.Ordinal))
            return string.Concat(word.AsSpan(0, len - 3), "y");
        if (len > 5 && (word.EndsWith("ches", StringComparison.Ordinal) ||
                        word.EndsWith("shes", StringComparison.Ordinal) ||
                        word.EndsWith("xes", StringComparison.Ordinal) ||
                        word.EndsWith("zes", StringComparison.Ordinal)))
            return word[..(len - 2)];
        if (word[^1] == 's')
            return word[..(len - 1)];
        return word;
    }

    private static void AddWeight(Dictionary<string, float> dict, string key, float weight)
    {
        dict.TryGetValue(key, out float cur);
        dict[key] = cur + weight;
    }

    private static (int[] Assignments, float[] AssignedSims, float[][] Centroids, int ActualK)
        RunSphericalKMeansPlusPlus(SparseVec[] vectors, int vocabSize, int targetK, int seed, int iterations)
    {
        int n = vectors.Length;
        var nonEmptyIndices = new List<int>(n);
        for (int i = 0; i < n; i++)
        {
            if (vectors[i].TermIds.Length > 0) nonEmptyIndices.Add(i);
        }

        if (vocabSize == 0 || nonEmptyIndices.Count == 0)
        {
            return (new int[n], new float[n], [new float[Math.Max(1, vocabSize)]], 1);
        }

        int numClusters = Math.Min(targetK, nonEmptyIndices.Count);
        var centroids = new float[numClusters][];
        for (int c = 0; c < numClusters; c++)
        {
            centroids[c] = new float[vocabSize];
        }

        var rng = new Random(seed);

        // K-Means++ initialization on unit hypersphere: D^2 proportional to (1 - cosSim)
        int firstIdx = nonEmptyIndices[rng.Next(nonEmptyIndices.Count)];
        CopySparseToDense(vectors[firstIdx], centroids[0]);

        var minDist = new float[n];
        Array.Fill(minDist, float.MaxValue);
        for (int i = 0; i < n; i++)
        {
            if (vectors[i].TermIds.Length == 0) minDist[i] = 0f;
        }

        int actualK = 1;
        for (int c = 1; c < numClusters; c++)
        {
            float[] prevCentroid = centroids[c - 1];
            Parallel.For(0, n, i =>
            {
                if (minDist[i] <= 0f) return;
                float sim = DotSparseDense(vectors[i], prevCentroid);
                float dist = MathF.Max(0f, 1f - sim);
                if (dist < minDist[i]) minDist[i] = dist;
            });

            double totalWeight = 0.0;
            for (int i = 0; i < n; i++) totalWeight += minDist[i];
            if (totalWeight <= 1e-12) break;

            double threshold = rng.NextDouble() * totalWeight;
            double cumulative = 0.0;
            int chosen = nonEmptyIndices[0];
            for (int i = 0; i < n; i++)
            {
                cumulative += minDist[i];
                if (cumulative >= threshold && vectors[i].TermIds.Length > 0)
                {
                    chosen = i;
                    break;
                }
            }

            CopySparseToDense(vectors[chosen], centroids[c]);
            actualK++;
        }

        if (actualK < numClusters)
        {
            Array.Resize(ref centroids, actualK);
            numClusters = actualK;
        }

        var assignments = new int[n];
        var assignedSims = new float[n];
        var centroidsT = new float[vocabSize * numClusters];
        var members = new List<int>[numClusters];
        for (int c = 0; c < numClusters; c++)
        {
            members[c] = new List<int>(Math.Max(16, n / numClusters));
        }

        // Fixed iterations of Spherical K-Means with SIMD transposed assignment + deterministic per-cluster update
        for (int iter = 0; iter < iterations; iter++)
        {
            TransposeCentroids(centroids, numClusters, vocabSize, centroidsT);
            AssignAllParallel(vectors, centroidsT, numClusters, assignments, assignedSims);

            for (int c = 0; c < numClusters; c++) members[c].Clear();
            for (int i = 0; i < n; i++) members[assignments[i]].Add(i);

            // Re-seed any empty cluster deterministically with farthest non-empty item
            for (int c = 0; c < numClusters; c++)
            {
                if (members[c].Count > 0) continue;
                int farthestIdx = -1;
                float worstSim = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (vectors[i].TermIds.Length == 0) continue;
                    int curC = assignments[i];
                    if (members[curC].Count <= 1) continue;
                    if (assignedSims[i] < worstSim)
                    {
                        worstSim = assignedSims[i];
                        farthestIdx = i;
                    }
                }
                if (farthestIdx >= 0)
                {
                    members[assignments[farthestIdx]].Remove(farthestIdx);
                    assignments[farthestIdx] = c;
                    assignedSims[farthestIdx] = 1f;
                    members[c].Add(farthestIdx);
                }
            }

            // Recompute L2-normalized centroids in parallel (exact ascending member order => deterministic)
            Parallel.For(0, numClusters, c =>
            {
                float[] cent = centroids[c];
                Array.Clear(cent, 0, vocabSize);
                var list = members[c];
                for (int m = 0; m < list.Count; m++)
                {
                    var vec = vectors[list[m]];
                    int[] ids = vec.TermIds;
                    float[] wts = vec.Weights;
                    for (int j = 0; j < ids.Length; j++)
                    {
                        cent[ids[j]] += wts[j];
                    }
                }

                float normSq = 0f;
                for (int v = 0; v < vocabSize; v++)
                {
                    float x = cent[v];
                    normSq += x * x;
                }

                if (normSq > 1e-12f)
                {
                    float invNorm = 1f / MathF.Sqrt(normSq);
                    for (int v = 0; v < vocabSize; v++) cent[v] *= invNorm;
                }
            });
        }

        // Final similarity & assignment pass against converged centroids
        TransposeCentroids(centroids, numClusters, vocabSize, centroidsT);
        AssignAllParallel(vectors, centroidsT, numClusters, assignments, assignedSims);

        return (assignments, assignedSims, centroids, numClusters);
    }

    private static void TransposeCentroids(float[][] centroids, int numClusters, int vocabSize, float[] centroidsT)
    {
        Parallel.For(0, numClusters, c =>
        {
            float[] cent = centroids[c];
            for (int v = 0; v < vocabSize; v++)
            {
                centroidsT[v * numClusters + c] = cent[v];
            }
        });
    }

    private static void AssignAllParallel(
        SparseVec[] vectors,
        float[] centroidsT,
        int numClusters,
        int[] assignments,
        float[] assignedSims)
    {
        int n = vectors.Length;
        int simdWidth = Vector<float>.Count;
        int simdLimit = numClusters - (numClusters % simdWidth);

        Parallel.For(
            0,
            n,
            () => new float[numClusters],
            (i, _, scores) =>
            {
                var vec = vectors[i];
                int[] ids = vec.TermIds;
                if (ids.Length == 0)
                {
                    assignments[i] = 0;
                    assignedSims[i] = 0f;
                    return scores;
                }

                float[] wts = vec.Weights;
                Array.Clear(scores, 0, numClusters);

                for (int j = 0; j < ids.Length; j++)
                {
                    float w = wts[j];
                    int rowOffset = ids[j] * numClusters;
                    var wVec = new Vector<float>(w);
                    int c = 0;
                    for (; c < simdLimit; c += simdWidth)
                    {
                        var acc = new Vector<float>(scores, c);
                        var row = new Vector<float>(centroidsT, rowOffset + c);
                        (acc + wVec * row).CopyTo(scores, c);
                    }
                    for (; c < numClusters; c++)
                    {
                        scores[c] += w * centroidsT[rowOffset + c];
                    }
                }

                int bestC = 0;
                float bestSim = scores[0];
                for (int c = 1; c < numClusters; c++)
                {
                    if (scores[c] > bestSim)
                    {
                        bestSim = scores[c];
                        bestC = c;
                    }
                }

                assignments[i] = bestC;
                assignedSims[i] = bestSim;
                return scores;
            },
            _ => { });
    }

    private static void CopySparseToDense(SparseVec vec, float[] dense)
    {
        Array.Clear(dense, 0, dense.Length);
        int[] ids = vec.TermIds;
        float[] wts = vec.Weights;
        for (int j = 0; j < ids.Length; j++)
        {
            dense[ids[j]] = wts[j];
        }
    }

    private static float DotSparseDense(SparseVec vec, float[] dense)
    {
        int[] ids = vec.TermIds;
        float[] wts = vec.Weights;
        float sum = 0f;
        for (int j = 0; j < ids.Length; j++)
        {
            sum += wts[j] * dense[ids[j]];
        }
        return sum;
    }

    private static (
        int[] ClusterIds,
        double[] UniquenessScores,
        int[] PriorityRanks,
        string[] Tiers,
        List<ClusterSummary> Clusters)
        ScoreAndRank(
            List<ItemRow> items,
            string[][] parsedSubjects,
            string[] vocab,
            HashSet<string> subjectWords,
            int[] rawAssignments,
            float[] rawSims,
            float[][] rawCentroids,
            int rawK)
    {
        int n = items.Count;

        // Gather non-empty raw clusters and sort deterministically by item_count DESC, measured_count DESC
        var rawMembers = new List<int>[rawK];
        var rawMeasuredCounts = new int[rawK];
        for (int c = 0; c < rawK; c++) rawMembers[c] = [];

        for (int i = 0; i < n; i++)
        {
            int rc = rawAssignments[i];
            rawMembers[rc].Add(i);
            if (items[i].HasMeasuredDrawings) rawMeasuredCounts[rc]++;
        }

        var rawLabels = new string[rawK];
        for (int c = 0; c < rawK; c++)
        {
            rawLabels[c] = BuildClusterLabel(rawCentroids[c], vocab, subjectWords);
        }

        var activeRawClusters = new List<int>(rawK);
        for (int c = 0; c < rawK; c++)
        {
            if (rawMembers[c].Count > 0) activeRawClusters.Add(c);
        }

        activeRawClusters.Sort((a, b) =>
        {
            int cmp = rawMembers[b].Count.CompareTo(rawMembers[a].Count);
            if (cmp != 0) return cmp;
            cmp = rawMeasuredCounts[b].CompareTo(rawMeasuredCounts[a]);
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(rawLabels[a], rawLabels[b]);
        });

        int finalK = activeRawClusters.Count;
        var rawToFinal = new int[rawK];
        for (int fc = 0; fc < finalK; fc++)
        {
            rawToFinal[activeRawClusters[fc]] = fc;
        }

        var clusterIds = new int[n];
        var clusterSizes = new int[finalK];
        for (int i = 0; i < n; i++)
        {
            int fc = rawToFinal[rawAssignments[i]];
            clusterIds[i] = fc;
            clusterSizes[fc]++;
        }

        // Compute per-item uniquenessScore, sheetRichness, and refined tier
        var uniquenessScores = new double[n];
        var sheetRichnesses = new double[n];
        var tiers = new string[n];

        for (int i = 0; i < n; i++)
        {
            var item = items[i];
            int cSize = clusterSizes[clusterIds[i]];

            double centroidDist = Math.Clamp(1.0 - rawSims[i], 0.0, 1.0);
            double clusterRarity = Math.Clamp(1.0 / Math.Log2(2.0 + cSize / 15.0), 0.0, 1.0);
            double sheetRichness = item.HasMeasuredDrawings
                ? Math.Min(1.0, Math.Log2(1.0 + Math.Max(1, item.SheetCount)) / 4.0)
                : 0.0;

            double uScore = Math.Round(0.45 * centroidDist + 0.35 * clusterRarity + 0.20 * sheetRichness, 4);
            uniquenessScores[i] = uScore;
            sheetRichnesses[i] = sheetRichness;

            bool isStruct = !item.IsNonStructure;
            bool nonStandardArch = !string.Equals(item.RuleArchetype, "standard", StringComparison.OrdinalIgnoreCase);

            if (item.HasMeasuredDrawings && isStruct)
            {
                tiers[i] = (uScore >= 0.42 || item.SheetCount >= 4 || nonStandardArch) ? "A" : "B";
            }
            else if (!item.HasMeasuredDrawings && isStruct && uScore >= 0.48)
            {
                tiers[i] = "C";
            }
            else
            {
                tiers[i] = "D";
            }
        }

        // Build final cluster summaries (mean uniqueness, top subjects, exemplar landmark)
        var clusters = new List<ClusterSummary>(finalK);
        for (int fc = 0; fc < finalK; fc++)
        {
            int rc = activeRawClusters[fc];
            var members = rawMembers[rc];
            int itemCount = members.Count;
            int measuredCount = 0;
            double sumUniq = 0.0;

            var subjCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            int bestMeasuredIdx = -1;
            double bestMeasuredScore = double.NegativeInfinity;
            int bestAnyIdx = members[0];
            double bestAnyScore = double.NegativeInfinity;

            foreach (int idx in members)
            {
                var item = items[idx];
                if (item.HasMeasuredDrawings) measuredCount++;
                sumUniq += uniquenessScores[idx];

                foreach (string s in parsedSubjects[idx])
                {
                    string norm = NormalizeSubjectPhrase(s);
                    if (norm.Length < 3 || MetaSubjects.Contains(norm)) continue;
                    subjCounts.TryGetValue(norm, out int sc);
                    subjCounts[norm] = sc + 1;
                }

                // Representative iconic exemplar: close to cluster heart + rich measured sheets
                double repScore = 0.60 * Math.Clamp(rawSims[idx], 0f, 1f) + 0.40 * sheetRichnesses[idx];
                if (item.HasMeasuredDrawings && !item.IsNonStructure)
                {
                    if (repScore > bestMeasuredScore ||
                        (Math.Abs(repScore - bestMeasuredScore) < 1e-9 && item.SheetCount > items[bestMeasuredIdx].SheetCount))
                    {
                        bestMeasuredScore = repScore;
                        bestMeasuredIdx = idx;
                    }
                }

                double anyScore = (!item.IsNonStructure ? 0.25 : 0.0) + repScore;
                if (anyScore > bestAnyScore)
                {
                    bestAnyScore = anyScore;
                    bestAnyIdx = idx;
                }
            }

            int exIdx = bestMeasuredIdx >= 0 ? bestMeasuredIdx : bestAnyIdx;
            string topSubjects = subjCounts.Count > 0
                ? string.Join(", ", subjCounts
                    .OrderByDescending(kv => kv.Value)
                    .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Take(5)
                    .Select(kv => kv.Key))
                : rawLabels[rc];

            clusters.Add(new ClusterSummary(
                ClusterId: fc,
                Label: rawLabels[rc],
                ItemCount: itemCount,
                MeasuredCount: measuredCount,
                TopSubjects: topSubjects,
                ExemplarId: items[exIdx].ItemId,
                ExemplarTitle: items[exIdx].Title,
                MeanUniqueness: Math.Round(sumUniq / itemCount, 4)));
        }

        // Diversity-balanced round-robin stratified priority_rank (1..N)
        var priorityRanks = AssignStratifiedPriorityRanks(
            items, clusterIds, uniquenessScores, sheetRichnesses, tiers, finalK);

        return (clusterIds, uniquenessScores, priorityRanks, tiers, clusters);
    }

    private static int[] AssignStratifiedPriorityRanks(
        List<ItemRow> items,
        int[] clusterIds,
        double[] uniquenessScores,
        double[] sheetRichnesses,
        string[] tiers,
        int numClusters)
    {
        int n = items.Count;
        var priorityRanks = new int[n];

        var measuredBuckets = new List<int>[numClusters];
        var tierCBuckets = new List<int>[numClusters];
        var remainingStruct = new List<int>();
        var nonStructures = new List<int>();

        for (int c = 0; c < numClusters; c++)
        {
            measuredBuckets[c] = [];
            tierCBuckets[c] = [];
        }

        for (int i = 0; i < n; i++)
        {
            var item = items[i];
            if (item.HasMeasuredDrawings && !item.IsNonStructure)
            {
                measuredBuckets[clusterIds[i]].Add(i);
            }
            else if (!item.IsNonStructure && tiers[i] == "C")
            {
                tierCBuckets[clusterIds[i]].Add(i);
            }
            else if (!item.IsNonStructure)
            {
                remainingStruct.Add(i);
            }
            else
            {
                nonStructures.Add(i);
            }
        }

        Comparison<int> measuredCmp = (a, b) =>
        {
            double sa = uniquenessScores[a] + 0.15 * sheetRichnesses[a];
            double sb = uniquenessScores[b] + 0.15 * sheetRichnesses[b];
            int cmp = sb.CompareTo(sa);
            if (cmp != 0) return cmp;
            cmp = items[b].SheetCount.CompareTo(items[a].SheetCount);
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(items[a].ItemId, items[b].ItemId);
        };

        Comparison<int> generalCmp = (a, b) =>
        {
            int cmp = uniquenessScores[b].CompareTo(uniquenessScores[a]);
            if (cmp != 0) return cmp;
            cmp = items[b].SheetCount.CompareTo(items[a].SheetCount);
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(items[a].ItemId, items[b].ItemId);
        };

        int nextRank = 1;

        // 1. Round-robin stratified selection across all clusters for measured structures
        nextRank = RankRoundRobinBuckets(measuredBuckets, measuredCmp, priorityRanks, nextRank);

        // 2. Round-robin stratified selection across all clusters for Tier C unique photo landmarks
        nextRank = RankRoundRobinBuckets(tierCBuckets, generalCmp, priorityRanks, nextRank);

        // 3. Remaining common photo-only structures
        remainingStruct.Sort(generalCmp);
        foreach (int idx in remainingStruct) priorityRanks[idx] = nextRank++;

        // 4. Non-structure records last
        nonStructures.Sort(generalCmp);
        foreach (int idx in nonStructures) priorityRanks[idx] = nextRank++;

        return priorityRanks;
    }

    private static int RankRoundRobinBuckets(
        List<int>[] buckets,
        Comparison<int> comparer,
        int[] priorityRanks,
        int startRank)
    {
        int maxDepth = 0;
        for (int c = 0; c < buckets.Length; c++)
        {
            if (buckets[c].Count > 1) buckets[c].Sort(comparer);
            if (buckets[c].Count > maxDepth) maxDepth = buckets[c].Count;
        }

        int nextRank = startRank;
        var roundPicks = new List<int>(buckets.Length);

        for (int round = 0; round < maxDepth; round++)
        {
            roundPicks.Clear();
            for (int c = 0; c < buckets.Length; c++)
            {
                if (round < buckets[c].Count)
                {
                    roundPicks.Add(buckets[c][round]);
                }
            }

            if (roundPicks.Count > 1) roundPicks.Sort(comparer);
            foreach (int idx in roundPicks)
            {
                priorityRanks[idx] = nextRank++;
            }
        }

        return nextRank;
    }

    private static string BuildClusterLabel(float[] centroid, string[] vocab, HashSet<string> subjectWords)
    {
        if (vocab.Length == 0) return "General Structures";

        // Gather top candidate terms ranked by display-adjusted centroid weight
        var scored = new List<(int TermId, float Score)>(32);
        for (int v = 0; v < vocab.Length; v++)
        {
            float w = centroid[v];
            if (w <= 1e-4f) continue;

            string term = vocab[v];
            float mult = GetLabelSpecificityMultiplier(term, subjectWords);
            scored.Add((v, w * mult));
        }

        if (scored.Count == 0) return "General Structures";

        scored.Sort((a, b) =>
        {
            int cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : string.CompareOrdinal(vocab[a.TermId], vocab[b.TermId]);
        });

        var parts = new List<string>(3);
        var usedStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (tid, _) in scored)
        {
            if (parts.Count >= 3) break;
            string display = FormatTermForLabel(vocab[tid]);
            if (string.IsNullOrWhiteSpace(display)) continue;

            var candidateStems = ExtractDisplayStems(display);
            if (candidateStems.Count == 0) continue;

            // Skip redundant variants whose stems are already covered (e.g., "Churches" after "Orthodox Churches")
            bool hasNewStem = false;
            bool overlapsExisting = false;
            foreach (string st in candidateStems)
            {
                if (usedStems.Contains(st)) overlapsExisting = true;
                else hasNewStem = true;
            }

            if (!hasNewStem) continue;
            // Avoid repeating the same head noun across two multi-word labels (e.g., "Truss Bridges" after "Vehicular Bridges")
            if (overlapsExisting && candidateStems.Count >= 2 && parts.Count > 0) continue;

            parts.Add(display);
            foreach (string st in candidateStems) usedStems.Add(st);
            if (display.Equals("Iron & Steel", StringComparison.Ordinal))
            {
                usedStems.Add("metal");
                usedStems.Add("iron");
                usedStems.Add("steel");
            }
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : "General Structures";
    }

    private static float GetLabelSpecificityMultiplier(string term, HashSet<string> subjectWords)
    {
        if (term.StartsWith("s:", StringComparison.Ordinal))
        {
            string body = term[2..];
            if (LowPriorityLabelTerms.Contains(body)) return 0.45f;
            return body.Contains(' ') ? 1.30f : 1.15f;
        }
        if (term.StartsWith("arch:", StringComparison.Ordinal)) return 1.00f;
        if (term.StartsWith("roof:", StringComparison.Ordinal)) return 1.00f;
        if (term.StartsWith("mat:", StringComparison.Ordinal)) return 0.95f;
        if (term.StartsWith("w:", StringComparison.Ordinal))
            return subjectWords.Contains(term) ? 0.85f : 0.48f;
        if (term.StartsWith("col:", StringComparison.Ordinal)) return 0.35f;
        return 0.70f;
    }

    private static string FormatTermForLabel(string term)
    {
        if (term.StartsWith("arch:", StringComparison.Ordinal))
        {
            string key = term[5..];
            return ArchetypeDisplayNames.TryGetValue(key, out string? name) ? name : ToTitleCase(key.Replace('_', ' '));
        }
        if (term.StartsWith("roof:", StringComparison.Ordinal))
        {
            string key = term[5..];
            return RoofDisplayNames.TryGetValue(key, out string? name) ? name : ToTitleCase(key);
        }
        if (term.StartsWith("mat:", StringComparison.Ordinal))
        {
            string key = term[4..];
            return MaterialDisplayNames.TryGetValue(key, out string? name) ? name : ToTitleCase(key);
        }
        if (term.StartsWith("col:", StringComparison.Ordinal))
        {
            return term[4..].ToUpperInvariant();
        }
        if (term.StartsWith("s:", StringComparison.Ordinal))
        {
            string phrase = term[2..]
                .Replace(" architectural elements", "", StringComparison.Ordinal)
                .Replace(" (military buildings)", " (Military)", StringComparison.Ordinal)
                .Trim();
            return ToTitleCase(phrase);
        }
        if (term.StartsWith("w:", StringComparison.Ordinal))
        {
            return ToTitleCase(term[2..]);
        }
        return ToTitleCase(term);
    }

    private static List<string> ExtractDisplayStems(string display)
    {
        var stems = new List<string>(4);
        int i = 0;
        while (i < display.Length)
        {
            while (i < display.Length && !char.IsAsciiLetter(display[i])) i++;
            int start = i;
            while (i < display.Length && char.IsAsciiLetter(display[i])) i++;
            if (i - start < 3) continue;
            string w = display[start..i].ToLowerInvariant();
            if (w is "and" or "the" or "for" or "roof" or "building" or "buildings" or "facility" or "facilities")
                continue;
            stems.Add(Singularize(w));
        }
        return stems;
    }

    private static string ToTitleCase(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        bool capNext = true;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsAsciiLetter(c))
            {
                sb.Append(capNext ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
                capNext = false;
            }
            else
            {
                sb.Append(c);
                capNext = c is ' ' or '-' or '/' or '(' or '&';
            }
        }
        return sb.ToString();
    }

    private static void PersistResults(
        SqliteConnection conn,
        List<ItemRow> items,
        int[] clusterIds,
        double[] uniquenessScores,
        int[] priorityRanks,
        string[] tiers,
        List<ClusterSummary> clusters)
    {
        using var tx = conn.BeginTransaction();

        using (var del = conn.CreateCommand())
        {
            del.Transaction = tx;
            del.CommandText = "DELETE FROM uniqueness_clusters;";
            del.ExecuteNonQuery();
        }

        using (var insCluster = conn.CreateCommand())
        {
            insCluster.Transaction = tx;
            insCluster.CommandText = """
                INSERT INTO uniqueness_clusters (
                    cluster_id, label, item_count, measured_count,
                    top_subjects, exemplar_id, exemplar_title, mean_uniqueness
                ) VALUES (
                    $cid, $lbl, $ic, $mc,
                    $subj, $eid, $etitle, $mu
                );
                """;
            var pCid = insCluster.Parameters.Add("$cid", SqliteType.Integer);
            var pLbl = insCluster.Parameters.Add("$lbl", SqliteType.Text);
            var pIc = insCluster.Parameters.Add("$ic", SqliteType.Integer);
            var pMc = insCluster.Parameters.Add("$mc", SqliteType.Integer);
            var pSubj = insCluster.Parameters.Add("$subj", SqliteType.Text);
            var pEid = insCluster.Parameters.Add("$eid", SqliteType.Text);
            var pEtitle = insCluster.Parameters.Add("$etitle", SqliteType.Text);
            var pMu = insCluster.Parameters.Add("$mu", SqliteType.Real);
            insCluster.Prepare();

            foreach (var c in clusters)
            {
                pCid.Value = c.ClusterId;
                pLbl.Value = c.Label;
                pIc.Value = c.ItemCount;
                pMc.Value = c.MeasuredCount;
                pSubj.Value = c.TopSubjects;
                pEid.Value = c.ExemplarId;
                pEtitle.Value = c.ExemplarTitle;
                pMu.Value = c.MeanUniqueness;
                insCluster.ExecuteNonQuery();
            }
        }

        using (var updItem = conn.CreateCommand())
        {
            updItem.Transaction = tx;
            updItem.CommandText = """
                UPDATE loc_items
                SET cluster_id = $c, uniqueness_score = $u, priority_rank = $r, tier = $t
                WHERE item_id = $id;
                """;
            var pC = updItem.Parameters.Add("$c", SqliteType.Integer);
            var pU = updItem.Parameters.Add("$u", SqliteType.Real);
            var pR = updItem.Parameters.Add("$r", SqliteType.Integer);
            var pT = updItem.Parameters.Add("$t", SqliteType.Text);
            var pId = updItem.Parameters.Add("$id", SqliteType.Text);
            updItem.Prepare();

            for (int i = 0; i < items.Count; i++)
            {
                pC.Value = clusterIds[i];
                pU.Value = uniquenessScores[i];
                pR.Value = priorityRanks[i];
                pT.Value = tiers[i];
                pId.Value = items[i].ItemId;
                updItem.ExecuteNonQuery();
            }
        }

        tx.Commit();
    }

    private static void WriteReport(
        string reportPath,
        string dbPath,
        List<ItemRow> items,
        int[] clusterIds,
        double[] uniquenessScores,
        int[] priorityRanks,
        string[] tiers,
        List<ClusterSummary> clusters,
        int vocabSize,
        long loadMs,
        long tfidfMs,
        long kmeansMs,
        long rankMs,
        long dbMs,
        long totalMs)
    {
        int n = items.Count;
        int measuredTotal = 0;
        int measuredStruct = 0;
        long totalSheets = 0;
        var states = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var colStats = new Dictionary<string, (int Total, int Measured, long Sheets)>(StringComparer.OrdinalIgnoreCase);
        var tierCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = 0, ["B"] = 0, ["C"] = 0, ["D"] = 0,
        };

        for (int i = 0; i < n; i++)
        {
            var item = items[i];
            if (item.HasMeasuredDrawings)
            {
                measuredTotal++;
                if (!item.IsNonStructure) measuredStruct++;
            }
            totalSheets += Math.Max(0, item.SheetCount);

            if (!string.IsNullOrWhiteSpace(item.StateRegion) &&
                !item.StateRegion.Equals("USA", StringComparison.OrdinalIgnoreCase))
            {
                states.Add(item.StateRegion);
            }

            string col = string.IsNullOrWhiteSpace(item.Collection) ? "HABS" : item.Collection.ToUpperInvariant();
            colStats.TryGetValue(col, out var cs);
            colStats[col] = (cs.Total + 1, cs.Measured + (item.HasMeasuredDrawings ? 1 : 0), cs.Sheets + Math.Max(0, item.SheetCount));

            tierCounts.TryGetValue(tiers[i], out int tc);
            tierCounts[tiers[i]] = tc + 1;
        }

        // Order indices by priority_rank ASC for Top 30 & breadth diagnostics
        var ordered = new int[n];
        for (int i = 0; i < n; i++) ordered[i] = i;
        Array.Sort(ordered, (a, b) => priorityRanks[a].CompareTo(priorityRanks[b]));

        var top30Clusters = new HashSet<int>();
        var top500Clusters = new HashSet<int>();
        var top30Measured = new List<int>(30);
        int top500Measured = 0;

        foreach (int idx in ordered)
        {
            if (items[idx].HasMeasuredDrawings && !items[idx].IsNonStructure)
            {
                if (top30Measured.Count < 30)
                {
                    top30Measured.Add(idx);
                    top30Clusters.Add(clusterIds[idx]);
                }
                if (top500Measured < 500)
                {
                    top500Measured++;
                    top500Clusters.Add(clusterIds[idx]);
                }
            }
        }

        var clustersWithMeasuredStruct = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            if (items[i].HasMeasuredDrawings && !items[i].IsNonStructure)
                clustersWithMeasuredStruct.Add(clusterIds[i]);
        }

        int clustersWithMeasured = 0;
        foreach (var c in clusters)
        {
            if (c.MeasuredCount > 0) clustersWithMeasured++;
        }

        var inv = CultureInfo.InvariantCulture;
        double measuredPct = 100.0 * measuredTotal / n;
        double msPerItem = (double)totalMs / n;

        var sb = new StringBuilder(16384);
        sb.AppendLine("# Library of Congress HABS/HAER/HALS Corpus Map & Architectural Uniqueness Index");
        sb.AppendLine();
        sb.AppendLine(string.Create(inv,
            $"> Generated UTC `{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}` · Source DB `{dbPath}` · " +
            $"Pure `.NET 10` Sparse TF-IDF (`V={vocabSize:N0}`) + Spherical K-Means++ (`K={clusters.Count}`, seed `{FixedSeed}`, `{MaxIterations}` iters, `{Environment.ProcessorCount}` CPU threads)"));
        sb.AppendLine();

        sb.AppendLine("## 1. Corpus Totals & Compute Telemetry");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine(string.Create(inv, $"| **Total Items Indexed** | **{n:N0}** |"));
        sb.AppendLine(string.Create(inv, $"| **Measured Drawings** | **{measuredTotal:N0}** ({measuredPct:F1}%) · **{measuredStruct:N0}** structures · **{totalSheets:N0}** total sheets |"));
        sb.AppendLine(string.Create(inv, $"| **States / Territories Covered** | **{states.Count}** |"));
        sb.AppendLine(string.Create(inv, $"| **Architectural Clusters (`K`)** | **{clusters.Count}** ({clustersWithMeasured} with measured drawings) |"));
        sb.AppendLine(string.Create(inv, $"| **Stratified Diversity Breadth** | Top 30 covers **{top30Clusters.Count}** clusters · Top {top500Measured} covers **{top500Clusters.Count}/{clustersWithMeasuredStruct.Count}** measured-structure clusters |"));
        sb.AppendLine(string.Create(inv, $"| **Elapsed CPU / Wall Time** | **{totalMs:N0} ms** (**{msPerItem:F4} ms/item**) — load `{loadMs}ms`, tfidf `{tfidfMs}ms`, kmeans `{kmeansMs}ms`, rank `{rankMs}ms`, sqlite `{dbMs}ms` |"));
        sb.AppendLine();

        sb.AppendLine("### Collection Split (HABS / HAER / HALS)");
        sb.AppendLine();
        sb.AppendLine("| Collection | Items | Share | Measured | Measured Sheets |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (string col in new[] { "HABS", "HAER", "HALS" }.Concat(colStats.Keys.Where(k => k is not ("HABS" or "HAER" or "HALS")).OrderBy(k => k)))
        {
            if (!colStats.TryGetValue(col, out var cs) && col is not ("HABS" or "HAER" or "HALS")) continue;
            double share = 100.0 * cs.Total / n;
            sb.AppendLine(string.Create(inv, $"| **{col}** | {cs.Total:N0} | {share:F1}% | {cs.Measured:N0} | {cs.Sheets:N0} |"));
        }
        sb.AppendLine();

        sb.AppendLine("### Refined Tier Distribution");
        sb.AppendLine();
        sb.AppendLine("| Tier | Criteria | Items | Share |");
        sb.AppendLine("| --- | --- | ---: | ---: |");
        AppendTierRow(sb, inv, "A", "Measured structure (`uniqueness >= 0.42` or `sheets >= 4` or non-standard archetype)", tierCounts["A"], n);
        AppendTierRow(sb, inv, "B", "Standard measured structure", tierCounts["B"], n);
        AppendTierRow(sb, inv, "C", "Unique photo-only landmark (`uniqueness >= 0.48`)", tierCounts["C"], n);
        AppendTierRow(sb, inv, "D", "Common photo-only or non-structure record", tierCounts["D"], n);
        sb.AppendLine();

        sb.AppendLine("## 2. Top 25 Architectural Archetype Clusters");
        sb.AppendLine();
        sb.AppendLine("| Cluster | Label | Total | Measured | Mean Uniqueness | Exemplar Landmark |");
        sb.AppendLine("| ---: | --- | ---: | ---: | ---: | --- |");
        foreach (var c in clusters.Take(25))
        {
            string exTitle = Truncate(SanitizeMd(c.ExemplarTitle), 68);
            sb.AppendLine(string.Create(inv,
                $"| #{c.ClusterId} | {SanitizeMd(c.Label)} | {c.ItemCount:N0} | {c.MeasuredCount:N0} | {c.MeanUniqueness:F4} | `{c.ExemplarId}` {exTitle} |"));
        }
        sb.AppendLine();

        sb.AppendLine("## 3. Top 30 Highest-Priority Unique Measured Landmarks");
        sb.AppendLine();
        sb.AppendLine("| Rank | ID | Survey | Title | State | Sheets | Uniqueness | Cluster |");
        sb.AppendLine("| ---: | --- | --- | --- | --- | ---: | ---: | --- |");
        foreach (int idx in top30Measured)
        {
            var item = items[idx];
            int cid = clusterIds[idx];
            string cLabel = Truncate(SanitizeMd(clusters[cid].Label), 36);
            string title = Truncate(SanitizeMd(item.Title), 60);
            sb.AppendLine(string.Create(inv,
                $"| {priorityRanks[idx]} | `{item.ItemId}` | {SanitizeMd(item.SurveyId)} | {title} | {SanitizeMd(item.StateRegion)} | {item.SheetCount} | {uniquenessScores[idx]:F4} | #{cid} {cLabel} |"));
        }

        string fullPath = Path.GetFullPath(reportPath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(fullPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void AppendTierRow(StringBuilder sb, CultureInfo inv, string tier, string desc, int count, int total)
    {
        double pct = 100.0 * count / total;
        sb.AppendLine(string.Create(inv, $"| **Tier {tier}** | {desc} | {count:N0} | {pct:F1}% |"));
    }

    private static string SanitizeMd(string s) =>
        string.IsNullOrEmpty(s) ? "" : s.Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string Truncate(string s, int maxLen) =>
        s.Length <= maxLen ? s : string.Concat(s.AsSpan(0, maxLen - 1), "…");
}
