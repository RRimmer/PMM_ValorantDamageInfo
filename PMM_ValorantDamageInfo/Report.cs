using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace PMM_ValorantDamageInfo;

// One player's combat report, built from the tracker (or made up for !vdi test).
public partial class Plugin
{
    internal enum DealtState { None, Killed, Assist }

    internal sealed class Row
    {
        public int Slot = -1;
        public string Name = "";
        public CsTeam Team;
        public bool Mate;
        public bool Killer;
        public Portrait Portrait;
        public Duel Duel;
        public bool Quiet;              // no exchange at all (ShowAllEnemies)
        public int Dealt;
        public DealtState DealtState;
        public bool KillHeadshot;
        public int DH, DB, DL;
        public int Received;
        public bool KilledYou;
        public int RH, RB, RL;
        public string WeaponIcon = "";  // "" = no icon
        public int Env = -1;            // EnvSelf / EnvWorld / EnvC4: no player, Paint names the row
    }

    internal sealed class Report
    {
        public bool HasKiller;
        public string KillerName = "";
        public string KillerClan = "";
        public CsTeam KillerTeam;
        public bool KillerMate;
        public bool KillerBot;
        public ulong KillerSteam;
        public int KillerHp;
        public Portrait KillerPortrait;
        public Duel KillerDuel;
        public string MatchKD = "—";
        public string Caption = "";     // weapon · headshot · wallbang · distance (translated by Paint)
        public int RankId = -1;
        public int Points = -1;
        public K4Stats? Stats;
        public readonly List<Row> Rows = new();
    }

    private Report BuildReport(CCSPlayerController viewer, IEnumerable<CCSPlayerController>? roster = null)
    {
        int me = viewer.Slot;
        ulong viewerId = MatchId(viewer);
        var r = new Report();
        CsTeam myTeam = viewer.Team;
        var death = SlotOk(me) ? _death[me] : null;

        if (death != null && death.Killer >= 0)
        {
            r.HasKiller = true;
            r.KillerName = death.KillerName;
            r.KillerClan = death.KillerClan;
            r.KillerTeam = death.KillerTeam;
            r.KillerMate = death.KillerTeam == myTeam;
            r.KillerBot = death.KillerBot;
            r.KillerSteam = death.KillerSteam;
            r.KillerHp = death.KillerHp;
            r.KillerPortrait = death.KillerPortrait;
            r.MatchKD = death.MatchKD ?? "—";
            r.RankId = death.RankId;
            r.Points = death.Points;
            r.Stats = death.KillerBot ? null : K4Cached(death.KillerSteam);
        }

        foreach (var p in roster ?? Utilities.GetPlayers())
        {
            if (p == null || !p.IsValid || p.IsHLTV || p.Slot == me || !SlotOk(p.Slot)) continue;
            if (p.Team != CsTeam.Terrorist && p.Team != CsTeam.CounterTerrorist) continue;
            int o = p.Slot;
            bool mate = p.Team == myTeam;
            var dealt = _ex[me, o];
            var recv = _ex[o, me];
            bool killer = death != null && death.Killer == o;
            bool any = dealt != null || recv != null || _killed[me, o] || _assist[me, o] || killer;

            if (mate && !killer && (!Config.ShowTeammates || !any)) continue;
            if (!mate && !any && !Config.ShowAllEnemies) continue;

            var score = _match.Score(viewerId, MatchId(p));
            if (killer) r.KillerDuel = score;
            var row = new Row
            {
                Duel = score,
                Portrait = killer ? death!.KillerPortrait : _death[o]?.VictimPortrait ?? CachedPortrait(p),
                Slot = o,
                Name = p.PlayerName ?? "",
                Team = p.Team,
                Mate = mate,
                Killer = killer,
                Quiet = !any,
                Dealt = dealt?.Dmg ?? 0,
                DealtState = _killed[me, o] ? DealtState.Killed : _assist[me, o] ? DealtState.Assist : DealtState.None,
                KillHeadshot = _death[o] is { Headshot: true } target && target.Killer == me,
                DH = dealt?.Head ?? 0,
                DB = dealt?.Body ?? 0,
                DL = dealt?.Legs ?? 0,
                Received = recv?.Dmg ?? 0,
                KilledYou = killer,
                RH = recv?.Head ?? 0,
                RB = recv?.Body ?? 0,
                RL = recv?.Legs ?? 0,
            };
            // On a kill show the finishing weapon, even if the victim hit back.
            string w = _killed[me, o] ? dealt?.Weapon ?? "" : recv?.Weapon ?? "";
            if (killer && death!.Weapon.Length > 0) w = death.Weapon;
            if (Weapons.Find(w) == null) w = dealt?.Weapon ?? "";
            if (Weapons.Find(w) == null) w = ActiveWeapon(p);
            row.WeaponIcon = Weapons.Find(w)?.Icon ?? "";
            r.Rows.Add(row);
        }

        // Damage without an enemy: your own grenade / fire, fall and the world, the bomb.
        if (Config.ShowEnvironmentDamage && SlotOk(me))
        {
            for (int k = 0; k < EnvKinds; k++)
            {
                var e = _env[me, k];
                bool killedYou = death != null && death.EnvKill == k;
                if (e == null && !killedYou) continue;
                r.Rows.Add(new Row
                {
                    Env = k,
                    Team = myTeam,
                    Killer = killedYou,
                    KilledYou = killedYou,
                    Received = e?.Dmg ?? 0,
                    WeaponIcon = Weapons.Find(e?.Weapon)?.Icon ?? (k == EnvC4 ? "planted_c4" : ""),
                });
            }
        }

        r.Rows.Sort((x, y) =>
        {
            if (x.Killer != y.Killer) return x.Killer ? -1 : 1;
            if (x.Quiet != y.Quiet) return x.Quiet ? 1 : -1;
            if (x.Mate != y.Mate) return x.Mate ? 1 : -1;
            if ((x.DealtState == DealtState.Killed) != (y.DealtState == DealtState.Killed))
                return x.DealtState == DealtState.Killed ? -1 : 1;
            return (y.Dealt + y.Received).CompareTo(x.Dealt + x.Received);
        });
        // Keep all HUD rows in snapshots so changing the personal limit can reveal more.
        if (r.Rows.Count > Rows) r.Rows.RemoveRange(Rows, r.Rows.Count - Rows);

        if (r.HasKiller && death != null) r.Caption = KillerCaptionKey(death);
        return r;
    }

    private static string ActiveWeapon(CCSPlayerController p)
    {
        try
        {
            if (!p.PawnIsAlive) return "";
            var w = p.PlayerPawn.Value?.WeaponServices?.ActiveWeapon.Value;
            return w != null && w.IsValid ? w.DesignerName ?? "" : "";
        }
        catch
        {
            return "";
        }
    }

    // Encoded caption: weapon name, then flags; Paint translates it for each viewer.
    private static string KillerCaptionKey(DeathInfo d)
    {
        string weapon = Weapons.Find(d.Weapon)?.Name ?? "";
        return string.Join('\u0001', weapon,
            d.Headshot ? "1" : "0",
            d.Wallbang ? "1" : "0",
            d.Noscope ? "1" : "0",
            d.Smoke ? "1" : "0",
            d.Distance.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
    }

    // A made-up report for !vdi test (layout check without dying).
    private Report DemoReport(CCSPlayerController viewer)
    {
        var enemy = viewer.Team == CsTeam.Terrorist ? CsTeam.CounterTerrorist : CsTeam.Terrorist;
        var r = new Report
        {
            HasKiller = true,
            KillerName = "Shadowbolts",
            KillerClan = "[SEM]",
            KillerTeam = enemy,
            KillerHp = 37,
            KillerPortrait = new Portrait(enemy == CsTeam.Terrorist ? "agent-tm_professional_varf5" : "agent-ctm_st6_variantj", "medal-874"),
            KillerDuel = new Duel(3, 7),
            MatchKD = "24 / 8",
            Caption = string.Join('\u0001', "AK-47", "1", "0", "0", "0", "12"),
            RankId = 6,
            Points = 11960,
            Stats = new K4Stats { Kills = 640, Deaths = 737, Assists = 88, Headshots = 301, Mvp = 325, RoundWin = 510, RoundLose = 490, Shoots = 9000, HitsGiven = 1710 },
        };
        if (!viewer.IsBot && K4Cached(viewer.SteamID) is { } own) r.Stats = own;
        r.Rows.Add(new Row { Name = "Shadowbolts", Team = enemy, Killer = true, KilledYou = true, Dealt = 0, Received = 160, RH = 1, RB = 1, WeaponIcon = "ak47" });
        r.Rows.Add(new Row { Name = "borec", Team = enemy, Dealt = 74, DealtState = DealtState.Killed, DH = 1, DB = 1, DL = 1, Received = 126, RB = 4, RL = 1, WeaponIcon = "m4a1_silencer" });
        r.Rows.Add(new Row { Name = "karola3vax", Team = enemy, Dealt = 42, DealtState = DealtState.Assist, DB = 2, Received = 0, WeaponIcon = "awp" });
        r.Rows.Add(new Row { Name = "Rimmer", Team = viewer.Team, Mate = true, Dealt = 0, Received = 12, RL = 1, WeaponIcon = "hegrenade" });
        r.Rows.Add(new Row { Env = EnvWorld, Team = viewer.Team, Received = 9 });
        r.Rows[0].Portrait = r.KillerPortrait;
        r.Rows[0].Duel = r.KillerDuel;
        r.Rows[1].Portrait = new Portrait(null, "medal-6132");
        r.Rows[1].Duel = new Duel(6, 2);
        r.Rows[2].Duel = new Duel(1, 1);
        return r;
    }
}
