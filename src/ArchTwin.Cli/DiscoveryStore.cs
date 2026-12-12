using Microsoft.Data.Sqlite;

namespace ArchTwin.Cli;

/// <summary>
/// Fixed 12-tag missing-geometry primitive vocabulary for self-driving MechNet.Factory ROI discovery.
/// </summary>
public static class DiscoveryPrimitives
{
    public static readonly string[] All =
    [
        "polygon_wall_loop",
        "arch_extrusion",
        "truss_web",
        "curved_mansard",
        "onion_or_ribbed_dome",
        "spiral_interior",
        "battered_grade",
        "cantilever_deck",
        "cruciform_plan",
        "ornate_arcade",
        "fort_bastion",
        "industrial_machinery",
    ];

    public static readonly HashSet<string> ValidSet = new(All, StringComparer.OrdinalIgnoreCase);

    public static readonly Dictionary<string, string> Descriptions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["polygon_wall_loop"] = "Non-rectangular footprint perimeter (L/T/U/H-plan, polygonal wing, irregular outline)",
        ["arch_extrusion"] = "Masonry arches, pointed Gothic windows, vaulted naves, arched masonry bridge spans",
        ["truss_web"] = "Open steel/timber diagonal bridge or roof trusses (Pratt, Howe, Warren, Burr arch, Town lattice)",
        ["curved_mansard"] = "Concave/convex bell-cast mansard, flared gambrel, or curved pagoda eaves",
        ["onion_or_ribbed_dome"] = "Onion domes, ribbed Baroque domes, multi-tiered steeples or lanterns",
        ["spiral_interior"] = "Spiral lighthouse stairs, rotunda galleries, multi-tier theater/civic interiors",
        ["battered_grade"] = "Battered sloping walls, hillside foundations, stepped terraced terrain",
        ["cantilever_deck"] = "Cantilevered terraces, overhanging balconies, projecting piers/docks",
        ["cruciform_plan"] = "Cross-shaped nave + transept + apse compound church/cathedral massing",
        ["ornate_arcade"] = "Multi-bay colonnades, arcaded loggias, double-tier verandas, decorative balustrades",
        ["fort_bastion"] = "Masonry ramparts, star/polygonal bastions, casemates, gun embrasures",
        ["industrial_machinery"] = "Waterwheels, cranes, kilns, blast furnaces, canal locks, dams, heavy industrial rigs",
    };
}

public sealed record LocIndexRecord(
    string ItemId,
    string SurveyId,
    string Collection,
    string Title,
    string StateRegion,
    string YearBuilt,
    string SourceUrl,
    string Description,
    string SubjectsJson,
    bool HasMeasuredDrawings,
    int SheetCount,
    int PhotoCount,
    int DataPageCount,
    string Tier,
    string RuleArchetype,
    string RuleRoof,
    string RuleMaterial,
    bool IsNonStructure,
    int PageNum);

public static class DiscoveryStore
{
    public const string DefaultDbPath = "data/loc-master.db";

    public static SqliteConnection Open(string dbPath = DefaultDbPath)
    {
        string full = Path.GetFullPath(dbPath);
        string? dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var conn = new SqliteConnection($"Data Source={full};Mode=ReadWriteCreate;Cache=Shared");
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = 15000;
            PRAGMA temp_store = MEMORY;
            """;
        pragma.ExecuteNonQuery();
        EnsureSchema(conn);
        return conn;
    }

    private static void EnsureSchema(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS crawl_pages (
                page_num INTEGER PRIMARY KEY,
                status TEXT NOT NULL,
                item_count INTEGER NOT NULL DEFAULT 0,
                elapsed_ms INTEGER NOT NULL DEFAULT 0,
                fetched_utc TEXT NOT NULL,
                error TEXT
            );

            CREATE TABLE IF NOT EXISTS loc_items (
                item_id TEXT PRIMARY KEY,
                survey_id TEXT NOT NULL DEFAULT '',
                collection TEXT NOT NULL DEFAULT 'HABS',
                title TEXT NOT NULL,
                state_region TEXT NOT NULL DEFAULT 'USA',
                year_built TEXT NOT NULL DEFAULT '',
                source_url TEXT NOT NULL DEFAULT '',
                description TEXT NOT NULL DEFAULT '',
                subjects_json TEXT NOT NULL DEFAULT '[]',
                has_measured_drawings INTEGER NOT NULL DEFAULT 0,
                sheet_count INTEGER NOT NULL DEFAULT 0,
                photo_count INTEGER NOT NULL DEFAULT 0,
                data_page_count INTEGER NOT NULL DEFAULT 0,
                tier TEXT NOT NULL DEFAULT 'D',
                rule_archetype TEXT NOT NULL DEFAULT 'standard',
                rule_roof TEXT NOT NULL DEFAULT 'unknown',
                rule_material TEXT NOT NULL DEFAULT 'unknown',
                is_non_structure INTEGER NOT NULL DEFAULT 0,
                cluster_id INTEGER NOT NULL DEFAULT -1,
                uniqueness_score REAL NOT NULL DEFAULT 0.0,
                priority_rank INTEGER NOT NULL DEFAULT 0,
                page_num INTEGER NOT NULL DEFAULT 0
            );

            CREATE INDEX IF NOT EXISTS idx_loc_items_measured ON loc_items(has_measured_drawings, is_non_structure);
            CREATE INDEX IF NOT EXISTS idx_loc_items_tier ON loc_items(tier, priority_rank);
            CREATE INDEX IF NOT EXISTS idx_loc_items_cluster ON loc_items(cluster_id);

            CREATE TABLE IF NOT EXISTS uniqueness_clusters (
                cluster_id INTEGER PRIMARY KEY,
                label TEXT NOT NULL,
                item_count INTEGER NOT NULL,
                measured_count INTEGER NOT NULL,
                top_subjects TEXT NOT NULL,
                exemplar_id TEXT NOT NULL,
                exemplar_title TEXT NOT NULL,
                mean_uniqueness REAL NOT NULL
            );

            CREATE TABLE IF NOT EXISTS fleet_specs (
                item_id TEXT PRIMARY KEY,
                seat TEXT NOT NULL,
                elapsed_ms INTEGER NOT NULL,
                output_tokens INTEGER NOT NULL DEFAULT 0,
                archetype TEXT NOT NULL,
                category TEXT NOT NULL,
                roof_form TEXT NOT NULL,
                lower_mat TEXT NOT NULL,
                upper_mat TEXT NOT NULL,
                roof_mat TEXT NOT NULL,
                width_m REAL NOT NULL,
                depth_m REAL NOT NULL,
                eave_m REAL NOT NULL,
                ridge_m REAL NOT NULL,
                complexity TEXT NOT NULL,
                missing_primitives_json TEXT NOT NULL,
                spec_json TEXT NOT NULL,
                classified_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS primitive_gap_counts (
                primitive_tag TEXT PRIMARY KEY,
                hit_count INTEGER NOT NULL,
                pct_of_classified REAL NOT NULL,
                example_ids_json TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public static HashSet<int> GetCompletedPages(SqliteConnection conn)
    {
        var set = new HashSet<int>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT page_num FROM crawl_pages WHERE status = 'ok'";
        using var r = cmd.ExecuteReader();
        while (r.Read()) set.Add(r.GetInt32(0));
        return set;
    }

    public static void SavePageBatch(SqliteConnection conn, int pageNum, IReadOnlyList<LocIndexRecord> records, long elapsedMs)
    {
        using var tx = conn.BeginTransaction();
        using var upsert = conn.CreateCommand();
        upsert.Transaction = tx;
        upsert.CommandText = """
            INSERT INTO loc_items (
                item_id, survey_id, collection, title, state_region, year_built, source_url,
                description, subjects_json, has_measured_drawings, sheet_count, photo_count,
                data_page_count, tier, rule_archetype, rule_roof, rule_material, is_non_structure, page_num
            ) VALUES (
                $id, $sid, $col, $title, $state, $year, $url,
                $desc, $subj, $md, $sc, $pc,
                $dc, $tier, $arch, $roof, $mat, $non, $pg
            )
            ON CONFLICT(item_id) DO UPDATE SET
                survey_id = excluded.survey_id,
                collection = excluded.collection,
                title = excluded.title,
                state_region = excluded.state_region,
                year_built = excluded.year_built,
                source_url = excluded.source_url,
                description = excluded.description,
                subjects_json = excluded.subjects_json,
                has_measured_drawings = excluded.has_measured_drawings,
                sheet_count = excluded.sheet_count,
                photo_count = excluded.photo_count,
                data_page_count = excluded.data_page_count,
                tier = excluded.tier,
                rule_archetype = excluded.rule_archetype,
                rule_roof = excluded.rule_roof,
                rule_material = excluded.rule_material,
                is_non_structure = excluded.is_non_structure,
                page_num = excluded.page_num;
            """;

        var pId = upsert.Parameters.Add("$id", SqliteType.Text);
        var pSid = upsert.Parameters.Add("$sid", SqliteType.Text);
        var pCol = upsert.Parameters.Add("$col", SqliteType.Text);
        var pTitle = upsert.Parameters.Add("$title", SqliteType.Text);
        var pState = upsert.Parameters.Add("$state", SqliteType.Text);
        var pYear = upsert.Parameters.Add("$year", SqliteType.Text);
        var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
        var pDesc = upsert.Parameters.Add("$desc", SqliteType.Text);
        var pSubj = upsert.Parameters.Add("$subj", SqliteType.Text);
        var pMd = upsert.Parameters.Add("$md", SqliteType.Integer);
        var pSc = upsert.Parameters.Add("$sc", SqliteType.Integer);
        var pPc = upsert.Parameters.Add("$pc", SqliteType.Integer);
        var pDc = upsert.Parameters.Add("$dc", SqliteType.Integer);
        var pTier = upsert.Parameters.Add("$tier", SqliteType.Text);
        var pArch = upsert.Parameters.Add("$arch", SqliteType.Text);
        var pRoof = upsert.Parameters.Add("$roof", SqliteType.Text);
        var pMat = upsert.Parameters.Add("$mat", SqliteType.Text);
        var pNon = upsert.Parameters.Add("$non", SqliteType.Integer);
        var pPg = upsert.Parameters.Add("$pg", SqliteType.Integer);

        foreach (var r in records)
        {
            pId.Value = r.ItemId;
            pSid.Value = r.SurveyId;
            pCol.Value = r.Collection;
            pTitle.Value = r.Title;
            pState.Value = r.StateRegion;
            pYear.Value = r.YearBuilt;
            pUrl.Value = r.SourceUrl;
            pDesc.Value = r.Description;
            pSubj.Value = r.SubjectsJson;
            pMd.Value = r.HasMeasuredDrawings ? 1 : 0;
            pSc.Value = r.SheetCount;
            pPc.Value = r.PhotoCount;
            pDc.Value = r.DataPageCount;
            pTier.Value = r.Tier;
            pArch.Value = r.RuleArchetype;
            pRoof.Value = r.RuleRoof;
            pMat.Value = r.RuleMaterial;
            pNon.Value = r.IsNonStructure ? 1 : 0;
            pPg.Value = r.PageNum;
            upsert.ExecuteNonQuery();
        }

        using var pgCmd = conn.CreateCommand();
        pgCmd.Transaction = tx;
        pgCmd.CommandText = """
            INSERT INTO crawl_pages (page_num, status, item_count, elapsed_ms, fetched_utc, error)
            VALUES ($pg, 'ok', $cnt, $ms, $utc, NULL)
            ON CONFLICT(page_num) DO UPDATE SET
                status = 'ok', item_count = excluded.item_count,
                elapsed_ms = excluded.elapsed_ms, fetched_utc = excluded.fetched_utc, error = NULL;
            """;
        pgCmd.Parameters.AddWithValue("$pg", pageNum);
        pgCmd.Parameters.AddWithValue("$cnt", records.Count);
        pgCmd.Parameters.AddWithValue("$ms", elapsedMs);
        pgCmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        pgCmd.ExecuteNonQuery();

        tx.Commit();
    }

    public static void RecordPageError(SqliteConnection conn, int pageNum, string error)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO crawl_pages (page_num, status, item_count, elapsed_ms, fetched_utc, error)
            VALUES ($pg, 'error', 0, 0, $utc, $err)
            ON CONFLICT(page_num) DO UPDATE SET status = 'error', fetched_utc = excluded.fetched_utc, error = excluded.error;
            """;
        cmd.Parameters.AddWithValue("$pg", pageNum);
        cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$err", error);
        cmd.ExecuteNonQuery();
    }
}
