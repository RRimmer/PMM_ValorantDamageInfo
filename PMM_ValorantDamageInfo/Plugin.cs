using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace PMM_ValorantDamageInfo;

// Per-player combat report on death and between rounds (custom_hud_layout pmm_vdi.xml):
//   killer block   - picture, K4 statistics and rank emblem, name bar with clan tag;
//   rows           - every player you exchanged damage with this round: damage dealt / received,
//                    hits by body part both ways, killed / assist / killed you, their weapon.
// R (configurable) hides and shows it while it is on screen. Everything is per player.
public partial class Plugin : BasePlugin
{
    public override string ModuleName => "PMM_ValorantDamageInfo";
    public override string ModuleVersion => "0.1.1";
    public override string ModuleAuthor => "Rimmer";
    public override string ModuleDescription => "Combat reports on death, at round end and during freeze time";

    // Read from configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc by ConfigFile.
    public VdiConfig Config { get; set; } = new();

    // CounterStrikeSharp also loads plugins from subfolders, so ModuleDirectory has no fixed depth.
    private static string PluginConfigsDir => Path.Combine(Application.RootDirectory, "configs", "plugins");
    private string ConfigDir => Path.Combine(PluginConfigsDir, ModuleName);

    private static bool ValidStyle(string style) => Styles.Contains(style);

    private void ApplyConfig(VdiConfig c)
    {
        c.ToggleKey = string.IsNullOrWhiteSpace(c.ToggleKey) ? "R" : c.ToggleKey.Trim();
        c.Position = (c.Position ?? "right").Trim().ToLowerInvariant();
        if (c.Position is not ("left" or "right" or "center"))
        {
            Logger.LogWarning("Position \"{Pos}\" is unknown (left, right, center), using right", c.Position);
            c.Position = "right";
        }
        if (c.Scale is not (90 or 100 or 115 or 130))
        {
            Logger.LogWarning("Scale {Scale} is unknown (90, 100, 115, 130), using 100", c.Scale);
            c.Scale = 100;
        }
        c.AvatarStyle = (c.AvatarStyle ?? "").Trim().ToLowerInvariant();
        if (!ValidStyle(c.AvatarStyle))
        {
            Logger.LogWarning("Unknown AvatarStyle {Style}, using agent", c.AvatarStyle);
            c.AvatarStyle = "agent";
        }
        c.MaxRows = Math.Clamp(c.MaxRows, 1, Rows);
        if (c.HideAfterSeconds < 0f) c.HideAfterSeconds = 0f;
        c.K4 ??= new K4Options();
        c.K4.Banner = (c.K4.Banner ?? new()).Select(k => (k ?? "").Trim().ToLowerInvariant())
            .Where(k => TileKeys.Contains(k)).Distinct().Take(Tiles).ToList();
        if (c.K4.CacheSeconds < 5) c.K4.CacheSeconds = 5;
        c.Commands = (c.Commands ?? new()).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
        if (string.IsNullOrWhiteSpace(c.LayoutPath)) c.LayoutPath = new VdiConfig().LayoutPath;
        Config = c;
    }

    private bool _unloaded;

    public override void Load(bool hotReload)
    {
        _unloaded = false;
        ApplyConfig(ConfigFile.Load(ConfigDir, Logger));
        LoadPrefs();
        K4Configure();
        TrackClearAll();

        RegisterListener<Listeners.OnTick>(OnTick);
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            Array.Clear(_views);
            ClearRecaps();
            TrackClearAll();
            _match.Reset();
            HudReset();
        });
        RegisterListener<Listeners.OnClientPutInServer>(slot =>
        {
            if (!SlotOk(slot)) return;
            _views[slot] = null;
            TrackClearSlot(slot);
            var p = Utilities.GetPlayerFromSlot(slot);
            if (p != null && p.IsValid) HudScrubSlot(p);
        });
        RegisterListener<Listeners.OnClientDisconnect>(slot =>
        {
            if (!SlotOk(slot)) return;
            // The HUD caches stay: HudScrubSlot uses them to clean up for the next player in this slot.
            _views[slot] = null;
            TrackClearSlot(slot);
            RefreshSoon();
        });

        foreach (var cmd in Config.Commands)
            AddCommand(cmd, "PMM_ValorantDamageInfo: !vdi settings, !vdi on | off | test | hide", OnVdiCommand);

        if (hotReload)
            Server.NextFrame(() =>
            {
                if (Config.Enabled) EnsureHud();
                K4RequestAll();
            });
    }

    public override void Unload(bool hotReload)
    {
        _unloaded = true;
        _k4Generation++;
        Array.Clear(_views);
        HudRemove();
    }

    // ---------------------------------------------------------------- player commands

    private void OnVdiCommand(CCSPlayerController? p, CommandInfo info)
    {
        if (p == null || !p.IsValid || p.IsBot) return;
        string arg = info.ArgCount > 1 ? info.GetArg(1).Trim().ToLowerInvariant() : "";
        switch (arg)
        {
            case "on":
                UpdatePrefs(p, Prefs(p) with { Enabled = true });
                Reply(p, T(p, "chat.on"));
                break;
            case "off":
                UpdatePrefs(p, Prefs(p) with { Enabled = false });
                Reply(p, T(p, "chat.off"));
                break;
            case "test":
                if (!Config.Enabled)
                {
                    Reply(p, T(p, "chat.disabled"));
                    break;
                }
                string? style = info.ArgCount > 2 ? info.GetArg(2).Trim().ToLowerInvariant() : null;
                if (style != null && !ValidStyle(style))
                {
                    Reply(p, "!vdi test agent | medal | stats | duel | team | letter");
                    break;
                }
                BeginView(p, ViewKind.Test, previewStyle: style);
                Reply(p, T(p, "chat.test", KeyName() == "" ? "!vdi hide" : KeyName()));
                break;
            case "hide":
            case "show":
            case "toggle":
                if (HasView(p.Slot)) ToggleView(p);
                break;
            case "":
                OpenSettings(p);
                break;
            default:
                Reply(p, T(p, "chat.help"));
                break;
        }
    }

    // For a bind: bind r "+reload; css_vdi_toggle" (if the server does not see R while you are dead).
    [ConsoleCommand("css_vdi_toggle", "PMM_ValorantDamageInfo: hide / show the combat report")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnToggleCommand(CCSPlayerController? p, CommandInfo info)
    {
        if (p != null && p.IsValid && HasView(p.Slot)) ToggleView(p);
    }

    private void Reply(CCSPlayerController p, string text) =>
        p.PrintToChat($" {ChatColors.Red}[VDI]{ChatColors.Default} {text}");

    // ---------------------------------------------------------------- server console

    [ConsoleCommand("css_pmm_vdi", "PMM_ValorantDamageInfo status; css_pmm_vdi reload = read the config again")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void OnStatus(CCSPlayerController? caller, CommandInfo info)
    {
        if (info.ArgCount > 1 && info.GetArg(1).Equals("reload", StringComparison.OrdinalIgnoreCase))
        {
            ApplyConfig(ConfigFile.Load(ConfigDir, Logger));
            K4Configure();
            K4RequestAll();
            if (!Config.Enabled) ClearRecaps();
            for (int i = 0; i < MaxSlots; i++)
                if (_views[i] != null) RenderView(i);
            info.ReplyToCommand($"[PMM_ValorantDamageInfo] {ConfigFile.FileName} reloaded. Commands are applied after a plugin reload.");
            return;
        }
        info.ReplyToCommand($"[PMM_ValorantDamageInfo] {ModuleVersion} enabled={Config.Enabled} hud={(HudAlive ? "alive" : "none")} layout={Config.LayoutPath} key={Config.ToggleKey} style={Config.AvatarStyle}");
        info.ReplyToCommand($"  DLL={ModulePath}");
        info.ReplyToCommand($"  config={Path.Combine(ConfigDir, ConfigFile.FileName)}");
        info.ReplyToCommand($"  K4: config={K4ConfigPath}");
        info.ReplyToCommand($"  ShowOnDeath={Config.ShowOnDeath} ShowOnRoundEndAlive={Config.ShowOnRoundEndAlive} ShowDuringFreezeTime={Config.ShowDuringFreezeTime}");
        info.ReplyToCommand($"  K4: api={(_k4ApiMissing ? "missing" : "ok/unknown")} stats={(_k4Connect != null ? _k4Table : "off (" + (_k4Problem ?? "?") + ")")} cached={_k4Stats.Count} icons={K4IconSet()}");
        info.ReplyToCommand($"  K4: banner=[{string.Join(",", Config.K4.Banner)}] loading={_k4Loading.Count} error={_k4QueryFailure ?? "none"} retry={Math.Max(0, (int)(_k4RetryAt - DateTime.UtcNow).TotalSeconds)}s");
        foreach (var p in Utilities.GetPlayers())
        {
            if (p == null || !p.IsValid || p.IsBot || p.IsHLTV) continue;
            var v = SlotOk(p.Slot) ? _views[p.Slot] : null;
            string view = v == null ? "none" : $"{v.Kind.ToString().ToLowerInvariant()} hidden={v.Hidden}";
            if (v is { StatsFor: > 0 })
                view += " killerStats=" + (K4Cached(v.StatsFor) != null ? "cached" : _k4Loading.Contains(v.StatsFor) ? "loading" : "missing");
            bool deathRecorded = SlotOk(p.Slot) && _death[p.Slot] != null;
            var portrait = ReadPortrait(p);
            info.ReplyToCommand($"  {p.PlayerName}: off={IsOff(p)} alive={p.PawnIsAlive} deathRecorded={deathRecorded} report={view} key={(ToggleButton is { } b && IsDown(p, b) ? "down" : "up")} agent={portrait.Image("agent", p.Team)} pin={portrait.Medal ?? "none"}");
        }
    }

    private void Dbg(string msg, params object?[] args)
    {
        if (Config.Debug) Logger.LogInformation(msg, args);
    }
}
