using System.Text.Json;
using Microsoft.Data.Sqlite;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Data;

/// <summary>
/// Local-only SQLite persistence stored in %LocalAppData%\PoE2Companion\companion.db.
/// Zero cloud sync, zero telemetry, zero device identifiers.
/// </summary>
public sealed class LocalDatabase
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public LocalDatabase(string? databasePath = null)
    {
        DatabasePath = string.IsNullOrWhiteSpace(databasePath)
            ? GetDefaultDatabasePath()
            : databasePath;

        var dir = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        InitializeSchema();
    }

    public static string GetDefaultDatabasePath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoE2Companion",
            "companion.db");

    private void InitializeSchema()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value_json TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS regex_presets (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                category TEXT NOT NULL,
                pattern TEXT NOT NULL,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS chat_macros (
                id TEXT PRIMARY KEY,
                label TEXT NOT NULL,
                command_text TEXT NOT NULL,
                hotkey_gesture TEXT NOT NULL,
                enabled INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS price_check_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                item_title TEXT NOT NULL,
                base_type TEXT NOT NULL,
                rarity TEXT NOT NULL,
                suggested_price TEXT NOT NULL,
                trade_url TEXT NOT NULL,
                checked_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS speedrun_pbs (
                zone_name TEXT PRIMARY KEY,
                best_ticks INTEGER NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();

        SeedDefaultsIfEmpty(conn);
    }

    private static void SeedDefaultsIfEmpty(SqliteConnection conn)
    {
        using (var check = conn.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM chat_macros;";
            if (Convert.ToInt64(check.ExecuteScalar()) == 0)
            {
                var defaults = new[]
                {
                    new ChatMacro("hideout", "Hideout", "/hideout", "F5", true),
                    new ChatMacro("reload_filter", "Reload Loot Filter", "/reloaditemfilter", "F6", true),
                    new ChatMacro("thanks", "Trade Thanks", "@last thanks, gl!", "F7", true),
                    new ChatMacro("leave", "Leave Party", "/leave", "F8", true)
                };

                foreach (var m in defaults)
                    UpsertChatMacroInternal(conn, m);
            }
        }

        using (var check = conn.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM regex_presets;";
            if (Convert.ToInt64(check.ExecuteScalar()) == 0)
            {
                var now = DateTimeOffset.UtcNow;
                var presets = new[]
                {
                    new RegexPreset("waystone_safe", "Waystones (Safe + Quant)", "Waystones", "!\"reflect|no regen|ele weak\" \"quant.*\\+([89]\\d|\\d{3,})%\"", now),
                    new RegexPreset("vendor_ms_boots", "Vendor: Move Speed / Resist", "Vendor", "\"movement speed|resistances|maximum life\"", now),
                    new RegexPreset("currency_high", "High Currency", "Stash", "\"divine|exalted|chaos|annul|mirror\"", now)
                };

                foreach (var p in presets)
                    UpsertRegexPresetInternal(conn, p);
            }
        }
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    public AppSettings LoadSettings()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value_json FROM settings WHERE key = 'app_settings';";
        var raw = cmd.ExecuteScalar() as string;
        if (string.IsNullOrWhiteSpace(raw))
            return AppSettings.Default;

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(raw) ?? AppSettings.Default;
        }
        catch
        {
            return AppSettings.Default;
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO settings (key, value_json) VALUES ('app_settings', $json)
            ON CONFLICT(key) DO UPDATE SET value_json = excluded.value_json;
            """;
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(settings));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<RegexPreset> GetRegexPresets()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, category, pattern, updated_at_utc FROM regex_presets ORDER BY category, name;";
        using var reader = cmd.ExecuteReader();
        var list = new List<RegexPreset>();
        while (reader.Read())
        {
            list.Add(new RegexPreset(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                DateTimeOffset.Parse(reader.GetString(4))));
        }
        return list;
    }

    public void UpsertRegexPreset(RegexPreset preset)
    {
        using var conn = Open();
        UpsertRegexPresetInternal(conn, preset);
    }

    private static void UpsertRegexPresetInternal(SqliteConnection conn, RegexPreset preset)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO regex_presets (id, name, category, pattern, updated_at_utc)
            VALUES ($id, $name, $cat, $pat, $ts)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                category = excluded.category,
                pattern = excluded.pattern,
                updated_at_utc = excluded.updated_at_utc;
            """;
        cmd.Parameters.AddWithValue("$id", preset.Id);
        cmd.Parameters.AddWithValue("$name", preset.Name);
        cmd.Parameters.AddWithValue("$cat", preset.Category);
        cmd.Parameters.AddWithValue("$pat", preset.Pattern);
        cmd.Parameters.AddWithValue("$ts", preset.UpdatedAtUtc.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void DeleteRegexPreset(string id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM regex_presets WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<ChatMacro> GetChatMacros()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, label, command_text, hotkey_gesture, enabled FROM chat_macros ORDER BY id;";
        using var reader = cmd.ExecuteReader();
        var list = new List<ChatMacro>();
        while (reader.Read())
        {
            list.Add(new ChatMacro(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4) != 0));
        }
        return list;
    }

    public void UpsertChatMacro(ChatMacro macro)
    {
        using var conn = Open();
        UpsertChatMacroInternal(conn, macro);
    }

    private static void UpsertChatMacroInternal(SqliteConnection conn, ChatMacro macro)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO chat_macros (id, label, command_text, hotkey_gesture, enabled)
            VALUES ($id, $label, $cmd, $hk, $en)
            ON CONFLICT(id) DO UPDATE SET
                label = excluded.label,
                command_text = excluded.command_text,
                hotkey_gesture = excluded.hotkey_gesture,
                enabled = excluded.enabled;
            """;
        cmd.Parameters.AddWithValue("$id", macro.Id);
        cmd.Parameters.AddWithValue("$label", macro.Label);
        cmd.Parameters.AddWithValue("$cmd", macro.CommandText);
        cmd.Parameters.AddWithValue("$hk", macro.HotkeyGesture);
        cmd.Parameters.AddWithValue("$en", macro.Enabled ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void AddPriceCheckHistory(string itemTitle, string baseType, string rarity, string suggestedPrice, string tradeUrl)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO price_check_history (item_title, base_type, rarity, suggested_price, trade_url, checked_at_utc)
            VALUES ($title, $base, $rar, $price, $url, $ts);
            """;
        cmd.Parameters.AddWithValue("$title", itemTitle);
        cmd.Parameters.AddWithValue("$base", baseType);
        cmd.Parameters.AddWithValue("$rar", rarity);
        cmd.Parameters.AddWithValue("$price", suggestedPrice);
        cmd.Parameters.AddWithValue("$url", tradeUrl);
        cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<PriceCheckHistoryItem> GetRecentPriceChecks(int limit = 30)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, item_title, base_type, rarity, suggested_price, trade_url, checked_at_utc
            FROM price_check_history
            ORDER BY id DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);
        using var reader = cmd.ExecuteReader();
        var list = new List<PriceCheckHistoryItem>();
        while (reader.Read())
        {
            list.Add(new PriceCheckHistoryItem(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                DateTimeOffset.Parse(reader.GetString(6))));
        }
        return list;
    }

    public IReadOnlyDictionary<string, TimeSpan> LoadSpeedrunPersonalBests()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT zone_name, best_ticks FROM speedrun_pbs;";
        using var reader = cmd.ExecuteReader();
        var dict = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            dict[reader.GetString(0)] = TimeSpan.FromTicks(reader.GetInt64(1));
        return dict;
    }

    public void SaveSpeedrunPersonalBests(IReadOnlyDictionary<string, TimeSpan> pbs)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        foreach (var kv in pbs)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO speedrun_pbs (zone_name, best_ticks) VALUES ($z, $t)
                ON CONFLICT(zone_name) DO UPDATE SET best_ticks = excluded.best_ticks;
                """;
            cmd.Parameters.AddWithValue("$z", kv.Key);
            cmd.Parameters.AddWithValue("$t", kv.Value.Ticks);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
