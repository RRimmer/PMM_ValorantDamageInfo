using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Utils;

namespace PMM_ValorantDamageInfo;

// What happened between every two players this round: damage and hits by body part (both ways),
// kills, assists, and how each player died. Indexed by controller slot; cleared at round start and
// for a slot when its player leaves.
public partial class Plugin
{
    internal const int MaxSlots = 65;

    internal sealed class Exchange
    {
        public int Dmg;
        public int Head;
        public int Body;
        public int Legs;
        public string Weapon = "";   // last weapon of these hits (event name)
    }

    internal sealed class DeathInfo
    {
        public int Killer = -1;          // slot, -1 = world / self / bomb
        public ulong KillerSteam;
        public string KillerName = "";
        public string KillerClan = "";
        public CsTeam KillerTeam;
        public bool KillerBot;
        public int KillerHp;
        public Portrait KillerPortrait, VictimPortrait;
        public string? MatchKD;
        public string Weapon = "";
        public bool Headshot;
        public bool Wallbang;
        public bool Noscope;
        public bool Smoke;
        public float Distance;
        public int RankId = -1;          // K4, read at the moment of the death
        public int Points = -1;
        public int EnvKill = -1;         // EnvSelf / EnvWorld / EnvC4 when no player killed you
    }

    // Damage without an enemy: your own grenade or fire, the world (fall, trigger_hurt), the bomb.
    internal const int EnvSelf = 0;
    internal const int EnvWorld = 1;
    internal const int EnvC4 = 2;
    internal const int EnvKinds = 3;

    private readonly Exchange?[,] _env = new Exchange?[MaxSlots, EnvKinds];  // [victim, kind]

    private static bool IsC4(string? weapon) =>
        weapon != null && (weapon.Equals("planted_c4", StringComparison.OrdinalIgnoreCase) || weapon.Equals("c4", StringComparison.OrdinalIgnoreCase));

    // -1: a player hurt another player.
    private static int EnvKind(CCSPlayerController? attacker, int victim, string? weapon)
    {
        if (IsC4(weapon)) return EnvC4;
        if (attacker == null || !attacker.IsValid || !SlotOk(attacker.Slot)) return EnvWorld;
        return attacker.Slot == victim ? EnvSelf : -1;
    }

    private readonly Exchange?[,] _ex = new Exchange?[MaxSlots, MaxSlots];   // [attacker, victim]
    private readonly bool[,] _killed = new bool[MaxSlots, MaxSlots];       // [killer, victim]
    private readonly bool[,] _assist = new bool[MaxSlots, MaxSlots];       // [assister, victim]
    private readonly DeathInfo?[] _death = new DeathInfo?[MaxSlots];

    private static bool SlotOk(int s) => s >= 0 && s < MaxSlots;

    private void TrackClearAll()
    {
        Array.Clear(_ex);
        Array.Clear(_killed);
        Array.Clear(_assist);
        Array.Clear(_death);
        Array.Clear(_env);
        Array.Clear(_portraits);
    }

    private void TrackClearSlot(int slot)
    {
        if (!SlotOk(slot)) return;
        _recaps[slot] = null;
        _portraits[slot] = null;
        for (int i = 0; i < MaxSlots; i++)
        {
            _ex[slot, i] = null;
            _ex[i, slot] = null;
            _killed[slot, i] = _killed[i, slot] = false;
            _assist[slot, i] = _assist[i, slot] = false;
            if (_death[i] is { } d && d.Killer == slot) d.Killer = -1;
        }
        _death[slot] = null;
        for (int k = 0; k < EnvKinds; k++) _env[slot, k] = null;
    }

    internal Exchange? Ex(int attacker, int victim) =>
        SlotOk(attacker) && SlotOk(victim) ? _ex[attacker, victim] : null;

    // ---------------------------------------------------------------- events

    [GameEventHandler]
    public HookResult OnPlayerSpawn(EventPlayerSpawn ev, GameEventInfo info)
    {
        var p = ev.Userid;
        if (p == null || !p.IsValid) return HookResult.Continue;
        int slot = p.Slot;
        if (!SlotOk(slot)) return HookResult.Continue;
        // Invalidate any pending death callback before the next frame.
        _portraits[slot] = null;
        _death[slot] = null;
        if (_views[slot]?.Kind != ViewKind.Freeze) EndView(slot);
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnPlayerHurt(EventPlayerHurt ev, GameEventInfo info)
    {
        var victim = ev.Userid;
        if (victim == null || !victim.IsValid) return HookResult.Continue;
        int v = victim.Slot;
        if (!SlotOk(v)) return HookResult.Continue;

        // Include the full killing hit even when it exceeds remaining HP.
        int damage = ev.DmgHealth;
        if (damage <= 0) return HookResult.Continue;
        MarkChanged(v);
        var attacker = ev.Attacker;
        string weapon = ev.Weapon ?? "";
        int env = EnvKind(attacker, v, weapon);
        if (env >= 0)
        {
            var e = _env[v, env] ??= new Exchange();
            e.Dmg += damage;
            if (weapon.Length > 0) e.Weapon = weapon;
            RefreshSoon();
            return HookResult.Continue;
        }

        int a = attacker!.Slot;
        MarkChanged(a);
        var x = _ex[a, v] ??= new Exchange();
        x.Dmg += damage;
        if (weapon.Length > 0) x.Weapon = weapon;
        if (!Weapons.IsUtility(weapon))
        {
            switch (ev.Hitgroup)
            {
                case 1: x.Head++; break;             // head
                case 6: case 7: x.Legs++; break;     // legs
                default: x.Body++; break;            // chest, stomach, arms, neck, generic
            }
        }
        RefreshSoon();
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnPlayerDeath(EventPlayerDeath ev, GameEventInfo info)
    {
        var victim = ev.Userid;
        if (victim == null || !victim.IsValid) return HookResult.Continue;
        int v = victim.Slot;
        if (!SlotOk(v)) return HookResult.Continue;

        var d = new DeathInfo
        {
            VictimPortrait = ReadPortrait(victim),
            Weapon = ev.Weapon ?? "",
            Headshot = ev.Headshot,
            Wallbang = ev.Penetrated > 0,
            Noscope = ev.Noscope,
            Smoke = ev.Thrusmoke,
            Distance = ev.Distance,
        };

        var killer = ev.Attacker;
        int envKill = EnvKind(killer, v, d.Weapon);
        if (envKill >= 0)
        {
            d.EnvKill = envKill;
            // A death without a hurt event before it (e.g. a fall that kills at once) still gets its row.
            var e = _env[v, envKill] ??= new Exchange();
            if (e.Weapon.Length == 0) e.Weapon = d.Weapon;
        }
        else if (killer != null)
        {
            int k = killer.Slot;
            MarkChanged(k);
            _killed[k, v] = true;
            d.Killer = k;
            d.KillerSteam = killer.SteamID;
            d.KillerName = killer.PlayerName ?? "";
            d.KillerClan = SafeClan(killer);
            d.KillerTeam = killer.Team;
            d.KillerBot = killer.IsBot;
            d.KillerPortrait = _death[k]?.VictimPortrait ?? ReadPortrait(killer);
            RecordMatchKill(killer, victim);
            d.KillerHp = killer.PlayerPawn.Value is { IsValid: true } kp && killer.PawnIsAlive ? Math.Max(0, kp.Health) : 0;
            // Remember the finishing weapon even when player_hurt was missing.
            var x = _ex[k, v] ??= new Exchange();
            if (d.Weapon.Length > 0) x.Weapon = d.Weapon;
            if (!killer.IsBot) K4ReadRank(killer, d);
        }

        var assister = ev.Assister;
        if (assister != null && assister.IsValid && assister.Slot != v && SlotOk(assister.Slot))
        {
            _assist[assister.Slot, v] = true;
            MarkChanged(assister.Slot);
        }

        _death[v] = d;
        MarkChanged(v);
        if (_views[v]?.Kind is ViewKind.RoundEnd or ViewKind.Freeze) EndView(v);

        if (!victim.IsBot && !victim.IsHLTV)
        {
            Server.NextFrame(() =>
            {
                // PawnIsAlive can still reflect the previous frame. Only this death
                // may open the report, until spawn, disconnect or a round reset.
                if (_death[v] != d) return;
                // Read the scoreboard after this kill has been processed.
                try
                {
                    if (d.Killer >= 0 && Utilities.GetPlayerFromSlot(d.Killer) is { IsValid: true } attacker
                        && attacker.ActionTrackingServices?.MatchStats is { } stats)
                        d.MatchKD = $"{stats.Kills} / {stats.Deaths}";
                }
                catch (Exception e) { Dbg("Match stats unavailable: {Error}", e.Message); }
                MarkChanged(v);
                var p = Utilities.GetPlayerFromSlot(v);
                if (p != null && p.IsValid) BeginView(p, ViewKind.Death);
            });
        }
        RefreshSoon();
        return HookResult.Continue;
    }

    private static string SafeClan(CCSPlayerController p)
    {
        try { return (p.Clan ?? "").Trim(); }
        catch { return ""; }
    }
}
