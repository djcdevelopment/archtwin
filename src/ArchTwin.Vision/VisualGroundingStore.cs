using Microsoft.Data.Sqlite;

namespace ArchTwin.Vision;

/// <summary>
/// Non-destructive SQLite WAL persistence for the visual_grounding table.
/// Never mutates loc_items or fleet_specs.
/// </summary>
public static class VisualGroundingStore
{
    public static SqliteConnection Open(string dbPath)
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

    public static void EnsureSchema(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS visual_grounding (
                item_id TEXT PRIMARY KEY,
                photo_source TEXT NOT NULL,
                photo_url TEXT NOT NULL,
                photo_license TEXT NOT NULL DEFAULT '',
                photo_title TEXT NOT NULL DEFAULT '',
                local_cache_path TEXT NOT NULL,
                clip_lower_mat TEXT NOT NULL,
                clip_roof_mat TEXT NOT NULL,
                clip_scores_json TEXT NOT NULL DEFAULT '{}',
                color_stats_json TEXT NOT NULL DEFAULT '{}',
                vlm_seat TEXT NOT NULL DEFAULT '',
                audit_mode TEXT NOT NULL DEFAULT '',
                vlm_json TEXT NOT NULL DEFAULT '{}',
                resolved_lower_mat TEXT NOT NULL DEFAULT '',
                resolved_upper_mat TEXT NOT NULL DEFAULT '',
                resolved_roof_mat TEXT NOT NULL DEFAULT '',
                resolved_dome_mat TEXT NOT NULL DEFAULT '',
                confidence REAL NOT NULL DEFAULT 0.0,
                drift_score REAL NOT NULL DEFAULT 1.0,
                drift_after REAL NOT NULL DEFAULT 1.0,
                clip_sim_before REAL NOT NULL DEFAULT 0.0,
                clip_sim_after REAL NOT NULL DEFAULT 0.0,
                evidence_notes TEXT NOT NULL DEFAULT '',
                verified_utc TEXT NOT NULL,
                daymark_pattern TEXT NOT NULL DEFAULT 'none',
                albedo_tints_json TEXT NOT NULL DEFAULT '{}',
                resolved_archetype TEXT NOT NULL DEFAULT '',
                resolved_roof_form TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS idx_visual_grounding_conf ON visual_grounding(confidence DESC);
            CREATE INDEX IF NOT EXISTS idx_visual_grounding_drift ON visual_grounding(drift_score DESC);
            """;
        cmd.ExecuteNonQuery();

        // Safe idempotent migration for pre-existing visual_grounding tables
        var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var info = conn.CreateCommand())
        {
            info.CommandText = "PRAGMA table_info(visual_grounding);";
            using var r = info.ExecuteReader();
            while (r.Read()) existingCols.Add(r.GetString(1));
        }
        if (!existingCols.Contains("daymark_pattern"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE visual_grounding ADD COLUMN daymark_pattern TEXT NOT NULL DEFAULT 'none';";
            alter.ExecuteNonQuery();
        }
        if (!existingCols.Contains("albedo_tints_json"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE visual_grounding ADD COLUMN albedo_tints_json TEXT NOT NULL DEFAULT '{}';";
            alter.ExecuteNonQuery();
        }
        if (!existingCols.Contains("resolved_archetype"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE visual_grounding ADD COLUMN resolved_archetype TEXT NOT NULL DEFAULT '';";
            alter.ExecuteNonQuery();
        }
        if (!existingCols.Contains("resolved_roof_form"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE visual_grounding ADD COLUMN resolved_roof_form TEXT NOT NULL DEFAULT '';";
            alter.ExecuteNonQuery();
        }
    }

    public static void Upsert(SqliteConnection conn, VisualGroundingRow row)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO visual_grounding (
                item_id, photo_source, photo_url, photo_license, photo_title, local_cache_path,
                clip_lower_mat, clip_roof_mat, clip_scores_json, color_stats_json,
                vlm_seat, audit_mode, vlm_json,
                resolved_lower_mat, resolved_upper_mat, resolved_roof_mat, resolved_dome_mat,
                confidence, drift_score, drift_after, clip_sim_before, clip_sim_after,
                evidence_notes, verified_utc, daymark_pattern, albedo_tints_json
            ) VALUES (
                $id, $psrc, $purl, $plic, $ptitle, $cache,
                $clow, $croof, $cjson, $coljson,
                $vseat, $amode, $vjson,
                $rlow, $rup, $rroof, $rdome,
                $conf, $dbef, $daft, $sbef, $saft,
                $notes, $utc, $daymark, $tints
            )
            ON CONFLICT(item_id) DO UPDATE SET
                photo_source = excluded.photo_source,
                photo_url = excluded.photo_url,
                photo_license = excluded.photo_license,
                photo_title = excluded.photo_title,
                local_cache_path = excluded.local_cache_path,
                clip_lower_mat = excluded.clip_lower_mat,
                clip_roof_mat = excluded.clip_roof_mat,
                clip_scores_json = excluded.clip_scores_json,
                color_stats_json = excluded.color_stats_json,
                vlm_seat = excluded.vlm_seat,
                audit_mode = excluded.audit_mode,
                vlm_json = excluded.vlm_json,
                resolved_lower_mat = excluded.resolved_lower_mat,
                resolved_upper_mat = excluded.resolved_upper_mat,
                resolved_roof_mat = excluded.resolved_roof_mat,
                resolved_dome_mat = excluded.resolved_dome_mat,
                confidence = excluded.confidence,
                drift_score = excluded.drift_score,
                drift_after = excluded.drift_after,
                clip_sim_before = excluded.clip_sim_before,
                clip_sim_after = excluded.clip_sim_after,
                evidence_notes = excluded.evidence_notes,
                verified_utc = excluded.verified_utc,
                daymark_pattern = excluded.daymark_pattern,
                albedo_tints_json = excluded.albedo_tints_json;
            """;

        cmd.Parameters.AddWithValue("$id", row.ItemId);
        cmd.Parameters.AddWithValue("$psrc", row.PhotoSource);
        cmd.Parameters.AddWithValue("$purl", row.PhotoUrl);
        cmd.Parameters.AddWithValue("$plic", row.PhotoLicense);
        cmd.Parameters.AddWithValue("$ptitle", row.PhotoTitle);
        cmd.Parameters.AddWithValue("$cache", row.LocalCachePath);
        cmd.Parameters.AddWithValue("$clow", row.ClipLowerMat);
        cmd.Parameters.AddWithValue("$croof", row.ClipRoofMat);
        cmd.Parameters.AddWithValue("$cjson", row.ClipScoresJson);
        cmd.Parameters.AddWithValue("$coljson", row.ColorStatsJson);
        cmd.Parameters.AddWithValue("$vseat", row.VlmSeat);
        cmd.Parameters.AddWithValue("$amode", row.AuditMode);
        cmd.Parameters.AddWithValue("$vjson", row.VlmJson);
        cmd.Parameters.AddWithValue("$rlow", row.ResolvedLowerMat);
        cmd.Parameters.AddWithValue("$rup", row.ResolvedUpperMat);
        cmd.Parameters.AddWithValue("$rroof", row.ResolvedRoofMat);
        cmd.Parameters.AddWithValue("$rdome", row.ResolvedDomeMat);
        cmd.Parameters.AddWithValue("$conf", row.Confidence);
        cmd.Parameters.AddWithValue("$dbef", row.DriftBefore);
        cmd.Parameters.AddWithValue("$daft", row.DriftAfter);
        cmd.Parameters.AddWithValue("$sbef", row.ClipSimBefore);
        cmd.Parameters.AddWithValue("$saft", row.ClipSimAfter);
        cmd.Parameters.AddWithValue("$notes", row.EvidenceNotes);
        cmd.Parameters.AddWithValue("$utc", row.VerifiedUtc);
        cmd.Parameters.AddWithValue("$daymark", string.IsNullOrWhiteSpace(row.DaymarkPattern) ? "none" : row.DaymarkPattern);
        cmd.Parameters.AddWithValue("$tints", string.IsNullOrWhiteSpace(row.AlbedoTintsJson) ? "{}" : row.AlbedoTintsJson);
        cmd.ExecuteNonQuery();
    }

    public static void UpdateAfterDrift(SqliteConnection conn, string itemId, double driftAfter, double clipSimAfter)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE visual_grounding
            SET drift_after = $daft, clip_sim_after = $saft
            WHERE item_id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", itemId);
        cmd.Parameters.AddWithValue("$daft", driftAfter);
        cmd.Parameters.AddWithValue("$saft", clipSimAfter);
        cmd.ExecuteNonQuery();
    }

    public static Dictionary<string, VisualGroundingRow> LoadAll(SqliteConnection conn)
    {
        var map = new Dictionary<string, VisualGroundingRow>(StringComparer.OrdinalIgnoreCase);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT item_id, photo_source, photo_url, photo_license, photo_title, local_cache_path,
                   clip_lower_mat, clip_roof_mat, clip_scores_json, color_stats_json,
                   vlm_seat, audit_mode, vlm_json,
                   resolved_lower_mat, resolved_upper_mat, resolved_roof_mat, resolved_dome_mat,
                   confidence, drift_score, drift_after, clip_sim_before, clip_sim_after,
                   evidence_notes, verified_utc,
                   COALESCE(daymark_pattern, 'none'), COALESCE(albedo_tints_json, '{}')
            FROM visual_grounding;
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = new VisualGroundingRow(
                ItemId: r.GetString(0),
                PhotoSource: r.GetString(1),
                PhotoUrl: r.GetString(2),
                PhotoLicense: r.GetString(3),
                PhotoTitle: r.GetString(4),
                LocalCachePath: r.GetString(5),
                ClipLowerMat: r.GetString(6),
                ClipRoofMat: r.GetString(7),
                ClipScoresJson: r.GetString(8),
                ColorStatsJson: r.GetString(9),
                VlmSeat: r.GetString(10),
                AuditMode: r.GetString(11),
                VlmJson: r.GetString(12),
                ResolvedLowerMat: r.GetString(13),
                ResolvedUpperMat: r.GetString(14),
                ResolvedRoofMat: r.GetString(15),
                ResolvedDomeMat: r.GetString(16),
                Confidence: r.GetDouble(17),
                DriftBefore: r.GetDouble(18),
                DriftAfter: r.GetDouble(19),
                ClipSimBefore: r.GetDouble(20),
                ClipSimAfter: r.GetDouble(21),
                EvidenceNotes: r.GetString(22),
                VerifiedUtc: r.GetString(23),
                DaymarkPattern: r.GetString(24),
                AlbedoTintsJson: r.GetString(25));
            map[row.ItemId] = row;
        }
        return map;
    }

    public static (string Title, string Description, string StateRegion, string YearBuilt, string SubjectsJson)? LoadLocContext(
        SqliteConnection conn,
        string itemId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT title, description, state_region, year_built, subjects_json
            FROM loc_items
            WHERE item_id = $id
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", itemId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return (
            r.IsDBNull(0) ? "" : r.GetString(0),
            r.IsDBNull(1) ? "" : r.GetString(1),
            r.IsDBNull(2) ? "" : r.GetString(2),
            r.IsDBNull(3) ? "" : r.GetString(3),
            r.IsDBNull(4) ? "[]" : r.GetString(4));
    }
}
