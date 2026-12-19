using System.Globalization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Extensions;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace PMM_ValorantDamageInfo;

// The custom_hud_layout entity (pmm_vdi.xml) and everything sent to it. Everything is per player:
// each player sees their own report. Writes go through a per-slot cache, so a repaint sends only
// what changed. A new entity (round restart, map change) starts with empty caches.
public partial class Plugin
{
    // Must equal ROWS / TILES in tools/gen_layout.py.
    internal const int Rows = 8;
    internal const int Tiles = 4;

    internal const string RootId = "vdi-root";
    internal const string RankId = "vdi-rank";
    private static string RowId(int i) => "vdi-r" + i.ToString(Inv);
    private static string RowWeaponId(int i) => "vdi-r" + i.ToString(Inv) + "-w";
    private static string TileId(int i) => "vdi-t" + i.ToString(Inv);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal static readonly string[] TileKeys = { "kd", "hs", "mvp", "win", "kills", "deaths", "assists", "acc", "points" };
    private static readonly string[] Positions = { "left", "right", "center" };
    private static readonly int[] Scales = { 90, 100, 115, 130 };

    private CCSCustomHudLayout? _hud;

    private readonly Dictionary<(string Panel, string Cls), bool>?[] _pClass = new Dictionary<(string, string), bool>?[MaxSlots];
    private readonly Dictionary<(string Panel, string Var), string>?[] _pVar = new Dictionary<(string, string), string>?[MaxSlots];
    // Current member of a class group on a panel ("weapon" on vdi-r0-w -> "w-ak47"), per slot.
    private readonly Dictionary<(string Panel, string Group), string>?[] _pSwap = new Dictionary<(string, string), string>?[MaxSlots];

    private bool HudAlive => _hud != null && _hud.IsValid;

    private void HudReset()
    {
        _hud = null;
        ForgetAllSent();
    }

    private void HudRemove()
    {
        try
        {
            var hud = _hud;
            if (hud != null && hud.IsValid) hud.Remove();
        }
        catch { }
        HudReset();
    }

    private void ForgetAllSent()
    {
        Array.Clear(_pClass);
        Array.Clear(_pVar);
        Array.Clear(_pSwap);
    }

    private bool EnsureHud()
    {
        if (HudAlive) return true;
        _hud = null;
        CCSCustomHudLayout? created;
        try
        {
            created = Utilities.CreateEntityByName<CCSCustomHudLayout>("custom_hud_layout");
        }
        catch (Exception e)
        {
            Logger.LogError("custom_hud_layout was not created: {Error}", e.Message);
            return false;
        }
        if (created == null || created.Handle == IntPtr.Zero)
        {
            Logger.LogError("custom_hud_layout was not created");
            return false;
        }
        created.StrLayout = Config.LayoutPath;
        created.DispatchSpawn();
        if (!created.IsValid) return false;
        _hud = created;
        ForgetAllSent();
        Dbg("hud spawned: {Layout}", Config.LayoutPath);
        return true;
    }

    // A new player in a slot inherits the per-player state of the one before (same entity):
    // switch off every class the old one had.
    private void HudScrubSlot(CCSPlayerController p)
    {
        int slot = p.Slot;
        if (!SlotOk(slot)) return;
        var l = _hud;
        var known = _pClass[slot];
        if (l != null && l.IsValid && known != null)
        {
            foreach (var ((panel, cls), on) in known)
                if (on) l.SetHasClassForPlayer(p, panel, cls, false);
        }
        _pClass[slot] = null;
        _pVar[slot] = null;
        _pSwap[slot] = null;
    }

    // ---------------------------------------------------------------- painting

    private void PaintHidden(CCSPlayerController p)
    {
        if (!HudAlive) return;
        PClass(p, RootId, "vdi-dead", false);
        PClass(p, RootId, "vdi-on", false);
        PClass(p, RootId, "mini-on", false);
    }

    private void Paint(CCSPlayerController p, Report r, bool hidden, string style)
    {
        if (!EnsureHud()) return;

        string key = KeyName();
        bool mini = hidden && Config.ShowMiniHint && key != "";

        // Labels (translated per player).
        PVar(p, RootId, "vdi_l_dealt", T(p, "hud.dealt"));
        PVar(p, RootId, "vdi_l_title", T(p, "hud.title"));
        PVar(p, RootId, "vdi_l_recv", T(p, "hud.received"));
        PVar(p, RootId, "vdi_l_hint", key == "" ? "" : T(p, "hud.hint", key));
        PVar(p, RootId, "vdi_l_mini", T(p, "hud.mini", key));
        PVar(p, RootId, "vdi_l_empty", T(p, "hud.empty"));

        // Look.
        var prefs = Prefs(p);
        string pos = prefs.Position ?? Config.Position;
        foreach (var x in Positions) PClass(p, RootId, "pos-" + x, x == pos);
        int scale = Scales.Contains(Config.Scale) ? Config.Scale : 100;
        foreach (var x in Scales) PClass(p, RootId, "sc-" + x.ToString(Inv), x == scale);
        PClass(p, RootId, "av-team", style == "team");
        PClass(p, RootId, "av-letter", style == "letter");
        PClass(p, RootId, "av-stats", style == "stats");
        PClass(p, RootId, "av-duel", style == "duel");

        // Killer.
        PaintKiller(p, r, style);

        // Rows.
        int visible = Math.Min(r.Rows.Count, prefs.MaxRows ?? Config.MaxRows);
        for (int i = 0; i < Rows; i++)
        {
            if (i < visible) PaintRow(p, i, r.Rows[i], style);
            else PClass(p, RowId(i), "on", false);
        }
        PClass(p, RootId, "no-rows", r.Rows.Count == 0);

        // State last, so the card appears complete.
        PClass(p, RootId, "vdi-on", !hidden);
        PClass(p, RootId, "mini-on", mini);
        PClass(p, RootId, "vdi-dead", true);
    }

    private void PaintKiller(CCSPlayerController p, Report r, string style)
    {
        PClass(p, RootId, "has-killer", r.HasKiller);
        if (!r.HasKiller)
        {
            PClass(p, RootId, "banner-stats", false);
            PClass(p, RootId, "has-rank", false);
            PClass(p, RootId, "has-xp", false);
            PClass(p, RootId, "khp", false);
            return;
        }

        PaintPortrait(p, "vdi-k-art", r.KillerPortrait.Image(style, r.KillerTeam));
        if (style is "stats" or "duel")
        {
            bool duel = style == "duel";
            PVar(p, RootId, "vdi_k_metric", T(p, duel ? "hud.duel" : "hud.match"));
            string score = r.KillerMate ? "—" : $"{r.KillerDuel.Mine} : {r.KillerDuel.Theirs}";
            PVar(p, RootId, "vdi_k_score", duel ? score : r.MatchKD);
            PVar(p, RootId, "vdi_k_note", duel && !r.KillerMate ? T(p, "hud.versus") : "");
        }
        PVar(p, RootId, "vdi_k_cap", Config.ShowKillerCaption ? Caption(p, r.Caption) : T(p, "hud.killer"));
        PVar(p, RootId, "vdi_k_init", Initial(r.KillerName));
        PVar(p, RootId, "vdi_k_hp", r.KillerHp.ToString(Inv));
        PVar(p, RootId, "vdi_k_name", r.KillerName);
        PVar(p, RootId, "vdi_k_tag", Config.ShowClanTag ? r.KillerClan : "");
        PClass(p, RootId, "khp", Config.ShowKillerHealth);
        PClass(p, RootId, "kt-t", r.KillerTeam == CsTeam.Terrorist);
        PClass(p, RootId, "kt-ct", r.KillerTeam == CsTeam.CounterTerrorist);
        PClass(p, RootId, "kt-none", r.KillerTeam != CsTeam.Terrorist && r.KillerTeam != CsTeam.CounterTerrorist);
        PClass(p, RootId, "k-mate", r.KillerMate);

        // Banner tiles from K4.
        IReadOnlyList<string> keys = Config.K4.Enabled ? BannerFor(Prefs(p)) : Array.Empty<string>();
        int shown = 0;
        for (int t = 0; t < Tiles; t++)
        {
            string id = TileId(t);
            string? k = t < keys.Count ? keys[t] : null;
            string? value = k == null ? null : TileValue(k, r);
            // The stock layout collapses hidden tiles. Keep the left cell blank
            // when needed so the right-hand metric stays in its chosen column.
            bool spacer = t % 2 == 0 && t + 1 < keys.Count && keys[t + 1].Length > 0;
            PVar(p, RootId, $"vdi_t{t}_v", value ?? "");
            PVar(p, RootId, $"vdi_t{t}_c", value == null ? "" : T(p, "tile." + k));
            PSwap(p, id, "ic", value == null ? null : "ic-" + k);
            PClass(p, id, "on", value != null || spacer);
            if (value == null) continue;
            shown++;
        }
        PClass(p, RootId, "banner-stats", shown > 0);

        string? rank = Config.K4.Enabled ? RankClass(r.RankId) : null;
        if (rank != null) PSwap(p, RankId, "rank", rank);
        PClass(p, RootId, "has-rank", rank != null);

        // Experience (K4 points) under the emblem.
        bool xp = Config.K4.Enabled && Config.ShowKillerExperience && r.Points >= 0;
        if (xp)
        {
            PVar(p, RootId, "vdi_k_xp", r.Points.ToString("N0", Inv));
            PVar(p, RootId, "vdi_l_xp", T(p, "hud.xp"));
        }
        PClass(p, RootId, "has-xp", xp);
    }

    private void PaintPortrait(CCSPlayerController p, string id, string? image)
    {
        PClass(p, id, "vdi-medal", image?.StartsWith("medal-", StringComparison.Ordinal) == true);
        PSwap(p, id, "art", image);
    }

    private void PaintRow(CCSPlayerController p, int i, Row row, string style)
    {
        string id = RowId(i);
        string v = "vdi_r" + i.ToString(Inv) + "_";
        PVar(p, RootId, v + "dd", row.Dealt.ToString(Inv));
        PVar(p, RootId, v + "ds", row.DealtState switch
        {
            DealtState.Killed => T(p, "hud.killed") + (row.KillHeadshot ? " · HS" : ""),
            DealtState.Assist => T(p, "hud.assist"),
            _ => "",
        });
        PVar(p, RootId, v + "dh", row.DH.ToString(Inv));
        PVar(p, RootId, v + "db", row.DB.ToString(Inv));
        PVar(p, RootId, v + "dl", row.DL.ToString(Inv));
        PVar(p, RootId, v + "rd", row.Received.ToString(Inv));
        PVar(p, RootId, v + "rs", row.KilledYou ? T(p, "hud.killed_you") : "");
        PVar(p, RootId, v + "rh", row.RH.ToString(Inv));
        PVar(p, RootId, v + "rb", row.RB.ToString(Inv));
        PVar(p, RootId, v + "rl", row.RL.ToString(Inv));
        string name = row.Env >= 0 ? T(p, "hud.env." + row.Env.ToString(Inv)) : row.Name;
        PVar(p, RootId, v + "n", name);
        PVar(p, RootId, v + "in", Initial(name));
        PaintPortrait(p, id + "-art", row.Env < 0 ? row.Portrait.Image(style, row.Team) : null);
        if (style == "duel")
        {
            PVar(p, RootId, v + "duel", row.Mate || row.Env >= 0 ? "—" : $"{row.Duel.Mine}:{row.Duel.Theirs}");
            PClass(p, id, "ahead", !row.Mate && row.Duel.Mine > row.Duel.Theirs);
            PClass(p, id, "behind", !row.Mate && row.Duel.Mine < row.Duel.Theirs);
        }

        PClass(p, id, "team-t", row.Team == CsTeam.Terrorist);
        PClass(p, id, "team-ct", row.Team == CsTeam.CounterTerrorist);
        PClass(p, id, "mate", row.Mate && row.Env < 0);
        PClass(p, id, "env", row.Env >= 0);
        PClass(p, id, "killer", row.Killer);
        PClass(p, id, "quiet", row.Quiet);
        PClass(p, id, "d-kill", row.DealtState == DealtState.Killed);
        PClass(p, id, "d-assist", row.DealtState == DealtState.Assist);
        PClass(p, id, "r-kill", row.KilledYou);
        PClass(p, id, "dh", row.DH > 0);
        PClass(p, id, "db", row.DB > 0);
        PClass(p, id, "dl", row.DL > 0);
        PClass(p, id, "rh", row.RH > 0);
        PClass(p, id, "rb", row.RB > 0);
        PClass(p, id, "rl", row.RL > 0);
        PSwap(p, RowWeaponId(i), "w", row.WeaponIcon.Length > 0 ? "w-" + row.WeaponIcon : null);
        PClass(p, id, "on", true);
    }

    private static string Initial(string name)
    {
        foreach (var rune in (name ?? "").EnumerateRunes())
            if (System.Text.Rune.IsLetterOrDigit(rune))
                return rune.ToString().ToUpperInvariant();
        return "?";
    }

    private string Caption(CCSPlayerController p, string encoded)
    {
        var parts = encoded.Split('\u0001');
        var list = new List<string> { T(p, "hud.killer") };
        if (parts.Length >= 6)
        {
            if (parts[0].Length > 0) list.Add(parts[0]);
            if (parts[1] == "1") list.Add(T(p, "hud.headshot"));
            if (parts[2] == "1") list.Add(T(p, "hud.wallbang"));
            if (parts[3] == "1") list.Add(T(p, "hud.noscope"));
            if (parts[4] == "1") list.Add(T(p, "hud.smoke"));
            if (int.TryParse(parts[5], NumberStyles.Integer, Inv, out int m) && m > 0) list.Add(T(p, "hud.meters", m));
        }
        return string.Join("  ·  ", list);
    }

    private static string Pct(double part, double whole) =>
        (whole > 0 ? part * 100.0 / whole : 0).ToString("0", Inv) + "%";

    // null: no data for this tile (the tile is hidden).
    private static string? TileValue(string key, Report r)
    {
        if (key == "points") return r.Points >= 0 ? r.Points.ToString("N0", Inv) : null;
        var s = r.Stats;
        if (s == null) return null;
        return key switch
        {
            "kd" => (s.Deaths > 0 ? (double)s.Kills / s.Deaths : s.Kills).ToString("0.00", Inv),
            "hs" => Pct(s.Headshots, s.Kills),
            "mvp" => s.Mvp.ToString(Inv),
            "win" => Pct(s.RoundWin, s.RoundWin + s.RoundLose),
            "kills" => s.Kills.ToString(Inv),
            "deaths" => s.Deaths.ToString(Inv),
            "assists" => s.Assists.ToString(Inv),
            "acc" => Pct(s.HitsGiven, s.Shoots),
            _ => null,
        };
    }

    // ---------------------------------------------------------------- send helpers

    private void PClass(CCSPlayerController player, string panel, string cls, bool on)
    {
        var l = _hud;
        int slot = player.Slot;
        if (l == null || !l.IsValid || !SlotOk(slot) || player.Handle == IntPtr.Zero) return;
        var sent = _pClass[slot] ??= new Dictionary<(string, string), bool>();
        var key = (panel, cls);
        if (sent.TryGetValue(key, out bool cur) && cur == on) return;
        sent[key] = on;
        l.SetHasClassForPlayer(player, panel, cls, on);
    }

    private void PVar(CCSPlayerController player, string panel, string name, string value)
    {
        var l = _hud;
        int slot = player.Slot;
        if (l == null || !l.IsValid || !SlotOk(slot) || player.Handle == IntPtr.Zero) return;
        var sent = _pVar[slot] ??= new Dictionary<(string, string), string>();
        var key = (panel, name);
        if (sent.TryGetValue(key, out var cur) && cur == value) return;
        sent[key] = value;
        l.SetDialogVariableStringForPlayer(player, panel, name, value);
    }

    // Exactly one class of a group on (or none when cls is null). Per-player state is fresh on a new
    // entity, and HudScrubSlot clears what an earlier occupant of the slot left, so nothing stale is on.
    private void PSwap(CCSPlayerController player, string panel, string group, string? cls)
    {
        int slot = player.Slot;
        if (!HudAlive || !SlotOk(slot)) return;
        var map = _pSwap[slot] ??= new Dictionary<(string, string), string>();
        var key = (panel, group);
        map.TryGetValue(key, out var prev);
        prev ??= "";
        if (prev == (cls ?? "")) return;
        if (prev.Length > 0) PClass(player, panel, prev, false);
        if (cls != null) PClass(player, panel, cls, true);
        map[key] = cls ?? "";
    }
}
