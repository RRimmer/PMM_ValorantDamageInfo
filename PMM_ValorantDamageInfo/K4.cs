using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using K4SharedApi;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace PMM_ValorantDamageInfo;

// Statistics of one player as K4-System stores them (table k4stats).
public sealed class K4Stats
{
    public int Kills, Deaths, Assists, Headshots, Mvp, RoundWin, RoundLose, Shoots, HitsGiven;
    public DateTime At = DateTime.UtcNow;
}

// K4-System integration, all optional:
//   - rank and points: K4's shared API (capability "k4-system:sharedapi-player", shared/K4-SharedApi);
//   - K/D, HS %, MVP, win rate ...: K4's database (SQLite file or MySQL from k4-system.jsonc), SELECT only,
//     on the thread pool, cached by SteamID.
// Without K4 every call quietly returns nothing.
public partial class Plugin
{
    private bool _k4ApiMissing;
    private string? _k4Problem;

    // ---------------------------------------------------------------- shared API (rank, points)

    private void K4ReadRank(CCSPlayerController player, DeathInfo d)
    {
        if (!Config.K4.Enabled || _k4ApiMissing) return;
        try
        {
            if (K4ApiBridge.TryRead(player, out int rank, out int points))
            {
                d.RankId = rank;
                d.Points = points;
            }
        }
        catch (Exception e) when (e is FileNotFoundException or FileLoadException or TypeLoadException or TypeInitializationException)
        {
            // K4-SharedApi.dll is not installed: never try again.
            _k4ApiMissing = true;
            Dbg("K4 shared API not available: {Error}", e.Message);
        }
        catch (Exception e)
        {
            Dbg("K4 rank of {Name} not read: {Error}", player.PlayerName, e.Message);
        }
    }

    // Separate class: its static field names K4SharedApi types, so it only loads when K4 is installed.
    private static class K4ApiBridge
    {
        private static readonly PlayerCapability<IPlayerAPI> Cap = new("k4-system:sharedapi-player");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryRead(CCSPlayerController player, out int rank, out int points)
        {
            rank = -1;
            points = -1;
            IPlayerAPI? api;
            try { api = Cap.Get(player); }
            catch (KeyNotFoundException) { return false; }   // K4 is not loaded
            if (api == null || !api.IsLoaded || !api.IsPlayer) return false;
            rank = api.RankID;
            points = api.Points;
            return true;
        }
    }

    // CS2 rank emblem class (as K4 numbers it): sg-N / wg-N, null = none.
    private string? RankClass(int rankId)
    {
        if (rankId < 0) return null;
        int n = Math.Clamp(rankId, 0, 18);
        return K4IconSet() switch
        {
            "wingman" => "wg-" + n,
            "competitive" => "sg-" + n,
            _ => null,
        };
    }

    private string? _k4IconSetAuto;

    private string K4IconSet()
    {
        string set = (Config.K4.RankIcons ?? "auto").Trim().ToLowerInvariant();
        if (set != "auto") return set;
        return _k4IconSetAuto ?? "competitive";
    }

    // ---------------------------------------------------------------- database (statistics)

    private readonly Dictionary<ulong, K4Stats> _k4Stats = new();
    private readonly HashSet<ulong> _k4Loading = new();
    private Func<DbConnection>? _k4Connect;
    private string _k4Table = "k4stats";
    private DateTime _k4RetryAt = DateTime.MinValue;
    private int _k4Generation;
    private string? _k4QueryFailure;
    private static bool _sqliteReady;

    private static string K4PluginDir => Path.Combine(Application.RootDirectory, "plugins", "K4-System");
    private static string K4ConfigPath => Path.Combine(PluginConfigsDir, "K4-System", "k4-system.jsonc");

    private static readonly JsonDocumentOptions JsoncOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Reads K4's storage settings (and its rank icon set). Called on load and on reload.
    private void K4Configure()
    {
        _k4Generation++;
        _k4Loading.Clear();
        _k4RetryAt = DateTime.MinValue;
        _k4QueryFailure = null;
        _k4ApiMissing = false;
        _k4Connect = null;
        _k4Problem = null;
        _k4IconSetAuto = null;
        _k4Stats.Clear();
        if (!Config.K4.Enabled)
        {
            _k4Problem = "K4.Enabled = false";
            return;
        }

        string path = K4ConfigPath;
        if (!File.Exists(path))
        {
            _k4Problem = $"{path} not found (K4-System not installed?)";
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), JsoncOptions);
            var root = doc.RootElement;
            if (root.TryGetProperty("panorama", out var pan) && Str(pan, "rank-icons") is { } icons)
                _k4IconSetAuto = icons.Trim().ToLowerInvariant() switch
                {
                    "wingman" => "wingman",
                    "text" => "none",
                    _ => "competitive",
                };

            if (root.TryGetProperty("modules", out var mods) && mods.TryGetProperty("stats", out var st) && st.ValueKind == JsonValueKind.False)
            {
                _k4Problem = "K4 modules.stats is off";
                return;
            }

            if (!root.TryGetProperty("storage", out var storage))
            {
                _k4Problem = "k4-system.jsonc has no storage section";
                return;
            }

            string prefix = Str(storage, "table-prefix") ?? "";
            if (prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            {
                _k4Problem = "K4 table-prefix has invalid characters";
                return;
            }
            _k4Table = prefix + "k4stats";

            string type = (Str(storage, "type") ?? "sqlite").Trim().ToLowerInvariant();
            if (type == "mysql")
            {
                if (!storage.TryGetProperty("mysql", out var my))
                {
                    _k4Problem = "k4-system.jsonc has no storage.mysql section";
                    return;
                }
                string cs = new MySqlConnectionStringBuilder
                {
                    Server = Str(my, "host") ?? "localhost",
                    Port = my.TryGetProperty("port", out var port) && port.TryGetUInt32(out var pv) ? pv : 3306,
                    Database = Str(my, "database") ?? "",
                    UserID = Str(my, "username") ?? "",
                    Password = Str(my, "password") ?? "",
                    SslMode = Enum.TryParse<MySqlSslMode>(Str(my, "ssl-mode"), true, out var ssl) ? ssl : MySqlSslMode.None,
                    Pooling = true,
                    MinimumPoolSize = 0,
                    MaximumPoolSize = 2,
                    ConnectionTimeout = 5,
                    DefaultCommandTimeout = 5,
                    ApplicationName = "PMM_ValorantDamageInfo",
                }.ConnectionString;
                _k4Connect = () => new MySqlConnection(cs);
            }
            else
            {
                string file = Str(storage, "sqlite-file") ?? "k4system.db";
                string full = Path.IsPathRooted(file) ? file : Path.GetFullPath(Path.Combine(K4PluginDir, file));
                if (!File.Exists(full))
                {
                    _k4Problem = $"K4 SQLite file {full} not found";
                    return;
                }
                if (!_sqliteReady)
                {
                    // Without Microsoft's SQLite bundle nothing selects the native library (as in K4).
                    SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
                    _sqliteReady = true;
                }
                string cs = new SqliteConnectionStringBuilder
                {
                    DataSource = full,
                    Mode = SqliteOpenMode.ReadOnly,
                    Cache = SqliteCacheMode.Private,
                    Pooling = true,
                    DefaultTimeout = 5,
                }.ToString();
                _k4Connect = () => new SqliteConnection(cs);
            }
            Logger.LogInformation("K4 statistics: {Type}, table {Table}", type, _k4Table);
        }
        catch (Exception e)
        {
            _k4Problem = "k4-system.jsonc not read: " + e.Message;
            _k4Connect = null;
        }
        if (_k4Problem != null) Dbg("K4 statistics off: {Problem}", _k4Problem);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal K4Stats? K4Cached(ulong steamId) =>
        steamId != 0 && _k4Stats.TryGetValue(steamId, out var s) ? s : null;

    // Loads (on the thread pool) the statistics of these players when missing or older than CacheSeconds.
    private void K4Request(IEnumerable<ulong> steamIds)
    {
        var connect = _k4Connect;
        if (connect == null || !Config.K4.Enabled || DateTime.UtcNow < _k4RetryAt) return;
        var maxAge = TimeSpan.FromSeconds(Math.Max(5, Config.K4.CacheSeconds));
        var want = steamIds
            .Where(id => id != 0 && !_k4Loading.Contains(id))
            .Where(id => !_k4Stats.TryGetValue(id, out var s) || DateTime.UtcNow - s.At > maxAge)
            .Distinct()
            .Take(64)
            .ToList();
        if (want.Count == 0) return;
        foreach (var id in want) _k4Loading.Add(id);
        string table = _k4Table;
        int generation = _k4Generation;

        Task.Run(async () =>
        {
            Dictionary<ulong, K4Stats>? got = null;
            Exception? error = null;
            try
            {
                got = await K4Query(connect, table, want);
            }
            catch (Exception e)
            {
                error = e;
            }
            Server.NextFrame(() =>
            {
                if (generation != _k4Generation) return;
                foreach (var id in want) _k4Loading.Remove(id);
                if (error != null)
                {
                    _k4RetryAt = DateTime.UtcNow.AddMinutes(2);
                    _k4QueryFailure = error.GetType().Name;
                    Logger.LogWarning("K4 statistics not read ({Table}): {Error}. Next try in 2 minutes.", table, error.Message);
                    return;
                }
                var now = DateTime.UtcNow;
                foreach (var id in want)
                {
                    // A player without a row gets zeros, so he is not asked for again until the cache runs out.
                    var s = got != null && got.TryGetValue(id, out var row) ? row : new K4Stats();
                    s.At = now;
                    _k4Stats[id] = s;
                }
                _k4QueryFailure = null;
                _k4RetryAt = DateTime.MinValue;
                RefreshK4Views(want);
            });
        });
    }

    private static async Task<Dictionary<ulong, K4Stats>> K4Query(Func<DbConnection> connect, string table, List<ulong> ids)
    {
        var result = new Dictionary<ulong, K4Stats>();
        await using var conn = connect();
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        var names = new List<string>();
        for (int i = 0; i < ids.Count; i++)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = "@p" + i;
            p.Value = ids[i].ToString(System.Globalization.CultureInfo.InvariantCulture);
            cmd.Parameters.Add(p);
            names.Add("@p" + i);
        }
        cmd.CommandText =
            "SELECT `steam_id`, `kills`, `deaths`, `assists`, `headshots`, `mvp`, `round_win`, `round_lose`, `shoots`, `hits_given` " +
            $"FROM `{table}` WHERE `steam_id` IN ({string.Join(", ", names)})";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            if (!ulong.TryParse(Convert.ToString(r.GetValue(0), System.Globalization.CultureInfo.InvariantCulture), out ulong id)) continue;
            result[id] = new K4Stats
            {
                Kills = I(r, 1),
                Deaths = I(r, 2),
                Assists = I(r, 3),
                Headshots = I(r, 4),
                Mvp = I(r, 5),
                RoundWin = I(r, 6),
                RoundLose = I(r, 7),
                Shoots = I(r, 8),
                HitsGiven = I(r, 9),
            };
        }
        return result;
    }

    private static int I(DbDataReader r, int i) => r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture);

    // Statistics of everybody on the server (round start, plugin load).
    private void K4RequestAll()
    {
        K4Request(Utilities.GetPlayers().Where(p => p != null && p.IsValid && !p.IsBot && !p.IsHLTV).Select(p => p.SteamID));
    }
}
