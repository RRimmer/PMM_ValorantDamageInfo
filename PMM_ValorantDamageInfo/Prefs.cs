using System.Text.Json;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core.Translations;
using Microsoft.Extensions.Logging;

namespace PMM_ValorantDamageInfo;

// Save only explicit overrides. Unchanged settings follow the server on reload.
public partial class Plugin
{
    private const string PrefsFile = "players.json";
    private readonly HashSet<ulong> _hiddenPref = new();
    private string PrefsPath => Path.Combine(ModuleDirectory, PrefsFile);
    private Dictionary<ulong, PlayerPrefs> _players = new();
    private bool _prefsReadFailed;
    private static readonly JsonSerializerOptions PrefJson = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record PlayerPrefs
    {
        public bool? Enabled { get; init; }
        public bool? AlwaysShowOnDeath { get; init; }
        public string? Position { get; init; }
        public string? AvatarStyle { get; init; }
        public int? MaxRows { get; init; }
        public bool? ShowOnDeath { get; init; }
        public bool? ShowOnRoundEndAlive { get; init; }
        public bool? ShowDuringFreezeTime { get; init; }
        public string[]? Banner { get; init; }
    }

    private sealed class PrefsData
    {
        public List<string>? Off { get; set; } // legacy players.json
        public Dictionary<ulong, PlayerPrefs> Players { get; set; } = new();
    }

    private static readonly PlayerPrefs Defaults = new();
    private PlayerPrefs Prefs(CCSPlayerController p) => _players.GetValueOrDefault(p.SteamID) ?? Defaults;
    internal bool IsOff(CCSPlayerController p) => Prefs(p).Enabled == false;

    private void LoadPrefs()
    {
        _players.Clear();
        _prefsReadFailed = false;
        try
        {
            if (!File.Exists(PrefsPath)) return;
            var data = JsonSerializer.Deserialize<PrefsData>(File.ReadAllText(PrefsPath))
                ?? throw new InvalidDataException("Empty settings");
            foreach (var (id, value) in data.Players)
            {
                if (id == 0 || value == null) continue;
                var seen = new HashSet<string>();
                _players[id] = value with
                {
                    Position = Positions.Contains(value.Position) ? value.Position : null,
                    AvatarStyle = value.AvatarStyle is { } style && ValidStyle(style) ? style : null,
                    MaxRows = value.MaxRows is >= 1 and <= Rows ? value.MaxRows : null,
                    Banner = value.Banner?.Take(Tiles).Select(k => TileKeys.Contains(k) && seen.Add(k) ? k : "").ToArray()
                };
            }
            foreach (var s in data.Off ?? [])
                if (ulong.TryParse(s, out var id) && id != 0)
                    _players[id] = (_players.GetValueOrDefault(id) ?? Defaults) with { Enabled = false };
        }
        catch (Exception e)
        {
            _prefsReadFailed = true;
            Logger.LogWarning("{File} not read, keeping changes in memory only: {Error}", PrefsFile, e.Message);
        }
    }

    private bool SavePrefs()
    {
        if (_prefsReadFailed) return false;
        try
        {
            string temp = PrefsPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new PrefsData { Players = _players }, PrefJson));
            File.Move(temp, PrefsPath, true);
            return true;
        }
        catch (Exception e)
        {
            Logger.LogWarning("{File} not saved: {Error}", PrefsFile, e.Message);
            return false;
        }
    }

    private void UpdatePrefs(CCSPlayerController p, PlayerPrefs next)
    {
        if (_unloaded || !p.IsValid || p.SteamID == 0 || !SlotOk(p.Slot)) return;
        if (next == Defaults) _players.Remove(p.SteamID);
        else _players[p.SteamID] = next;
        if (next == Defaults || (next.AlwaysShowOnDeath ?? Config.AlwaysShowOnDeath))
            SetHiddenPref(p, false);
        if (!SavePrefs()) Reply(p, T(p, "menu.unsaved"));
        if (IsOff(p)) EndView(p.Slot);
        else RenderView(p.Slot);
    }

    private bool IsHiddenPref(CCSPlayerController p) => p.SteamID != 0 && _hiddenPref.Contains(p.SteamID);

    private void SetHiddenPref(CCSPlayerController p, bool hidden)
    {
        if (p.SteamID == 0) return;
        if (hidden) _hiddenPref.Add(p.SteamID);
        else _hiddenPref.Remove(p.SteamID);
    }

    // Name of the toggle key for the hints ("R"), "" when there is none.
    private string KeyName() => ToggleButton switch
    {
        PlayerButtons.Reload => "R",
        PlayerButtons.Use => "E",
        PlayerButtons.Inspect => "F",
        _ => "",
    };

    internal string T(CCSPlayerController? p, string key, params object[] args)
    {
        string text;
        try
        {
            text = p != null && p.IsValid ? Localizer.ForPlayer(p, key) : Localizer[key].Value;
        }
        catch
        {
            text = key;
        }
        if (args.Length == 0) return text;
        try
        {
            return string.Format(text, args);
        }
        catch
        {
            return text;
        }
    }
}
