using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace PMM_ValorantDamageInfo;

// Who has a report on screen, hiding / showing it with the key (R by default), and repainting
// when something changes (a late assist, a grenade kill after your death, K4 data arriving).
public partial class Plugin
{
    private enum ViewKind { Death, RoundEnd, Freeze, Test }

    private sealed class View
    {
        public ViewKind Kind;
        public bool Test => Kind == ViewKind.Test;
        public Report? Snapshot;
        public ulong StatsFor;
        public string? PreviewStyle;
        public bool Hidden;
        public float Started;
        public bool KeyDown = true;    // the key must be released once before a press counts
        public float LastToggle;
    }

    private readonly View?[] _views = new View?[MaxSlots];
    private bool _refreshQueued;

    private const float TestSeconds = 20f;
    private const float ToggleDebounce = 0.2f;

    internal bool HasView(int slot) => SlotOk(slot) && _views[slot] != null;

    private bool CanShow(PlayerPrefs prefs, ViewKind kind) => Config.Enabled &&
        (kind == ViewKind.Test || (prefs.Enabled != false && (kind switch
        {
            ViewKind.Death => prefs.ShowOnDeath ?? Config.ShowOnDeath,
            ViewKind.RoundEnd => prefs.ShowOnRoundEndAlive ?? Config.ShowOnRoundEndAlive,
            ViewKind.Freeze => prefs.ShowDuringFreezeTime ?? Config.ShowDuringFreezeTime,
            _ => false
        })));

    private void BeginView(CCSPlayerController p, ViewKind kind, Recap? recap = null, string? previewStyle = null)
    {
        if (!Config.Enabled || p.IsBot || p.IsHLTV || !SlotOk(p.Slot)) return;
        bool test = kind == ViewKind.Test;
        if (!CanShow(Prefs(p), kind)) return;
        var v = new View
        {
            Kind = kind,
            Snapshot = recap?.Report,
            PreviewStyle = previewStyle,
            Hidden = !test && (recap?.Hidden == true || (!(Prefs(p).AlwaysShowOnDeath ?? Config.AlwaysShowOnDeath) && IsHiddenPref(p))),
            Started = Server.CurrentTime,
        };
        _views[p.Slot] = v;
        RenderView(p.Slot);

        // A freeze view no longer has a live death record.
        if (v.StatsFor != 0) K4Request(new[] { v.StatsFor });
    }

    private void EndView(int slot)
    {
        if (!SlotOk(slot) || _views[slot] == null) return;
        _views[slot] = null;
        var p = Utilities.GetPlayerFromSlot(slot);
        if (p != null && p.IsValid) PaintHidden(p);
    }

    private void EndAllViews()
    {
        for (int i = 0; i < MaxSlots; i++) EndView(i);
    }

    private void RenderView(int slot)
    {
        if (!SlotOk(slot) || _views[slot] is not { } v) return;
        var p = Utilities.GetPlayerFromSlot(slot);
        if (p == null || !p.IsValid || p.IsBot)
        {
            _views[slot] = null;
            return;
        }
        if (!CanShow(Prefs(p), v.Kind))
        {
            EndView(slot);
            return;
        }
        var saved = v.Snapshot ?? (_roundEnding && _recaps[slot] is { Dirty: false } recap ? recap.Report : null);
        var report = v.Test ? DemoReport(p) : saved ?? BuildReport(p);
        v.StatsFor = !v.Test && report.HasKiller && !report.KillerBot ? report.KillerSteam : 0;
        if (v.StatsFor != 0) report.Stats = K4Cached(v.StatsFor) ?? report.Stats;
        Paint(p, report, v.Hidden, v.PreviewStyle ?? Prefs(p).AvatarStyle ?? Config.AvatarStyle);
    }

    // Both the round-wide preload and individual requests can satisfy multiple viewers.
    private void RefreshK4Views(List<ulong> loaded)
    {
        for (int i = 0; i < MaxSlots; i++)
            if (_views[i] is { StatsFor: > 0 } view && loaded.Contains(view.StatsFor))
                RenderView(i);
    }

    // Repaint every open report once, on the next frame (several events in one frame = one repaint).
    private void RefreshSoon()
    {
        if (_refreshQueued) return;
        _refreshQueued = true;
        Server.NextFrame(() =>
        {
            _refreshQueued = false;
            UpdateRecaps();
            for (int i = 0; i < MaxSlots; i++)
                if (_views[i] is { Test: false, Snapshot: null }) RenderView(i);
        });
    }

    private void ToggleView(CCSPlayerController p)
    {
        int slot = p.Slot;
        if (!SlotOk(slot) || _views[slot] is not { } v) return;
        v.Hidden = !v.Hidden;
        v.LastToggle = Server.CurrentTime;
        if (!v.Test && !(Prefs(p).AlwaysShowOnDeath ?? Config.AlwaysShowOnDeath)) SetHiddenPref(p, v.Hidden);
        RenderView(slot);
    }

    // ---------------------------------------------------------------- every tick

    private PlayerButtons? ToggleButton => (Config.ToggleKey ?? "").Trim().ToUpperInvariant() switch
    {
        "R" or "RELOAD" => PlayerButtons.Reload,
        "E" or "USE" => PlayerButtons.Use,
        "F" or "INSPECT" => PlayerButtons.Inspect,
        _ => null,
    };

    private void OnTick()
    {
        float now = Server.CurrentTime;
        var button = ToggleButton;
        for (int slot = 0; slot < MaxSlots; slot++)
        {
            var v = _views[slot];
            if (v == null) continue;

            if (v.Test ? now - v.Started > TestSeconds : Config.HideAfterSeconds > 0f && now - v.Started > Config.HideAfterSeconds)
            {
                EndView(slot);
                continue;
            }
            if (button == null) continue;

            var p = Utilities.GetPlayerFromSlot(slot);
            if (p == null || !p.IsValid) continue;
            bool down = IsDown(p, button.Value);
            if (down && !v.KeyDown && now - v.LastToggle >= ToggleDebounce)
                ToggleView(p);
            v.KeyDown = down;
        }
    }

    // The buttons of the pawn the player controls now: the observer pawn while dead, his own while alive.
    private static bool IsDown(CCSPlayerController p, PlayerButtons button)
    {
        try
        {
            var pawn = p.Pawn.Value;
            if (pawn == null || !pawn.IsValid) return false;
            var ms = pawn.MovementServices;
            if (ms == null) return false;
            return (ms.Buttons.ButtonStates[0] & (ulong)button) != 0;
        }
        catch
        {
            return false;
        }
    }
}
