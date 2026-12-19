using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Utils;

namespace PMM_ValorantDamageInfo;

public partial class Plugin
{
    internal readonly record struct Duel(int Mine, int Theirs);

    // Pair scores survive round changes and team swaps. Never give a new occupant
    // the previous player's score. Bots have no SteamID, use the controller serial.
    private static ulong MatchId(CCSPlayerController p) =>
        !p.IsBot && p.SteamID != 0 ? p.SteamID : p.EntityHandle.Raw;

    internal sealed class Match
    {
        private readonly Dictionary<(ulong, ulong), int> _kills = new();

        public void Reset() => _kills.Clear();

        public void RecordKill(ulong killer, ulong victim)
        {
            _kills[(killer, victim)] = _kills.GetValueOrDefault((killer, victim)) + 1;
        }

        public Duel Score(ulong viewer, ulong other) =>
            new(_kills.GetValueOrDefault((viewer, other)), _kills.GetValueOrDefault((other, viewer)));
    }

    private readonly Match _match = new();

    [GameEventHandler]
    public HookResult OnNewMatch(EventBeginNewMatch ev, GameEventInfo info)
    {
        FinishFreeze();
        _match.Reset();
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnWarmupEnd(EventWarmupEnd ev, GameEventInfo info)
    {
        FinishFreeze();
        _match.Reset();
        return HookResult.Continue;
    }

    private void RecordMatchKill(CCSPlayerController killer, CCSPlayerController victim)
    {
        if (killer.Team != victim.Team && killer.Team is CsTeam.Terrorist or CsTeam.CounterTerrorist
            && victim.Team is CsTeam.Terrorist or CsTeam.CounterTerrorist)
            _match.RecordKill(MatchId(killer), MatchId(victim));
    }
}
