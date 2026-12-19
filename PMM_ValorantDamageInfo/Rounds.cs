using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Utils;

namespace PMM_ValorantDamageInfo;

public partial class Plugin
{
    // Keep only display data across respawn. Player entities and team assignments
    // can already be different by the time the next round starts.
    private sealed class Recap(ulong owner, Report report)
    {
        public readonly ulong Owner = owner;
        public Report Report = report;
        public bool Dirty;
        public bool Hidden;
    }

    private readonly Recap?[] _recaps = new Recap?[MaxSlots];
    private bool _roundEnding;
    private int _roundEpoch;

    private static bool Participant(CCSPlayerController? p) =>
        p != null && p.IsValid && !p.IsBot && !p.IsHLTV && SlotOk(p.Slot)
        && p.Team is CsTeam.Terrorist or CsTeam.CounterTerrorist;

    private void ClearRecaps()
    {
        _roundEpoch++;
        _roundEnding = false;
        Array.Clear(_recaps);
    }

    // Damage, kills and assists can still occur during mp_round_restart_delay.
    private void MarkChanged(int slot)
    {
        if (_roundEnding && SlotOk(slot) && _recaps[slot] is { } recap) recap.Dirty = true;
    }

    private void UpdateRecaps()
    {
        if (!_roundEnding) return;
        for (int i = 0; i < MaxSlots; i++)
        {
            if (_recaps[i] is not { Dirty: true } recap) continue;
            var p = Utilities.GetPlayerFromSlot(i);
            if (p != null && Participant(p) && MatchId(p) == recap.Owner)
                recap.Report = BuildReport(p);
            recap.Dirty = false;
        }
    }

    [GameEventHandler]
    public HookResult OnRoundEnd(EventRoundEnd ev, GameEventInfo info)
    {
        FinishFreeze();
        if (!Config.Enabled)
            return HookResult.Continue;

        _roundEnding = true;
        var roster = Utilities.GetPlayers();
        foreach (var p in roster)
        {
            if (p == null || !Participant(p) || IsOff(p)) continue;
            int slot = p.Slot;
            if (CanShow(Prefs(p), ViewKind.Freeze))
                _recaps[slot] = new Recap(MatchId(p), BuildReport(p, roster));
            if (_death[slot] == null && p.PawnIsAlive)
                BeginView(p, ViewKind.RoundEnd);
        }
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnRoundPrestart(EventRoundPrestart ev, GameEventInfo info)
    {
        if (_roundEnding)
        {
            UpdateRecaps();
            for (int i = 0; i < MaxSlots; i++)
                if (_recaps[i] is { } recap && _views[i] is { Test: false } view)
                    recap.Hidden = view.Hidden;
            _roundEnding = false;
        }
        else ClearRecaps();
        EndAllViews();
        TrackClearAll();
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnRoundStart(EventRoundStart ev, GameEventInfo info)
    {
        int epoch = _roundEpoch;
        Server.NextFrame(() =>
        {
            if (!Config.Enabled) return;
            EnsureHud();
            // Let the new HUD entity reach clients before sending per-player classes.
            if (_recaps.Any(x => x != null))
                Server.NextFrame(() => ShowFreezeRecaps(epoch));
        });
        K4RequestAll();
        return HookResult.Continue;
    }

    private void ShowFreezeRecaps(int epoch)
    {
        if (epoch != _roundEpoch || !Config.Enabled) return;
        var rules = Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules")
            .FirstOrDefault()?.GameRules;
        if (rules is not { FreezePeriod: true, WarmupPeriod: false })
        {
            ClearRecaps();
            return;
        }
        foreach (var p in Utilities.GetPlayers())
        {
            if (p == null || !Participant(p) || _recaps[p.Slot] is not { } recap
                || recap.Owner != MatchId(p) || _death[p.Slot] != null) continue;
            BeginView(p, ViewKind.Freeze, recap);
        }
    }

    private void FinishFreeze()
    {
        ClearRecaps();
        for (int i = 0; i < MaxSlots; i++)
            if (_views[i]?.Kind == ViewKind.Freeze) EndView(i);
    }

    [GameEventHandler]
    public HookResult OnRoundFreezeEnd(EventRoundFreezeEnd ev, GameEventInfo info)
    {
        if (!_roundEnding) FinishFreeze();
        return HookResult.Continue;
    }
}
