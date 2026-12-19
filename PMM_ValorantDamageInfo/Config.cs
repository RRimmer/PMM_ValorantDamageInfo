using System.Text.Json.Serialization;

namespace PMM_ValorantDamageInfo;

// Loaded from configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc by ConfigFile.cs.
// A new key must also be added to ConfigFile.Render and ../configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc.
public class VdiConfig
{
    [JsonPropertyName("Enabled")] public bool Enabled { get; set; } = true;

    // Compiled layout inside the client addon (note the _c).
    [JsonPropertyName("LayoutPath")] public string LayoutPath { get; set; } = "panorama/layout/custom_game/pmm_vdi.vxml_c";

    // Key that hides / shows the report while it is on screen: "R" (reload), "E" (use), "F" (inspect), "none".
    [JsonPropertyName("ToggleKey")] public string ToggleKey { get; set; } = "R";

    // true: every new death shows the report again, even if the player hid it with the key before.
    // false: a player who hid it keeps it hidden on the next deaths until they press the key again.
    [JsonPropertyName("AlwaysShowOnDeath")] public bool AlwaysShowOnDeath { get; set; } = true;

    // A small "[R] combat report" pill while the report is hidden.
    [JsonPropertyName("ShowMiniHint")] public bool ShowMiniHint { get; set; } = true;

    // Where the report is: left, right, center.
    [JsonPropertyName("Position")] public string Position { get; set; } = "right";

    // Size in percent: 90, 100, 115, 130.
    [JsonPropertyName("Scale")] public int Scale { get; set; } = 100;

    // See Plugin.ValidStyle. No external plugin is required for any of the six modes.
    [JsonPropertyName("AvatarStyle")] public string AvatarStyle { get; set; } = "agent";

    // Most rows in the report (1-8). The killer is always the first row.
    [JsonPropertyName("MaxRows")] public int MaxRows { get; set; } = 6;

    // true: also enemies you never exchanged damage with (dimmed rows).
    [JsonPropertyName("ShowAllEnemies")] public bool ShowAllEnemies { get; set; } = false;

    // true: team mates you hurt or who hurt you get a row too.
    [JsonPropertyName("ShowTeammates")] public bool ShowTeammates { get; set; } = true;

    // true: rows for damage without an enemy - your own grenade / fire, fall and the world, the bomb.
    [JsonPropertyName("ShowEnvironmentDamage")] public bool ShowEnvironmentDamage { get; set; } = true;

    // The killer's K4 points ("experience") under his rank emblem.
    [JsonPropertyName("ShowKillerExperience")] public bool ShowKillerExperience { get; set; } = true;

    // Killer block: health left, clan tag, caption (weapon, headshot, wallbang, distance).
    [JsonPropertyName("ShowKillerHealth")] public bool ShowKillerHealth { get; set; } = true;
    [JsonPropertyName("ShowClanTag")] public bool ShowClanTag { get; set; } = true;
    [JsonPropertyName("ShowKillerCaption")] public bool ShowKillerCaption { get; set; } = true;

    // Independent automatic triggers. AlwaysShowOnDeath only controls the hidden preference.
    [JsonPropertyName("ShowOnDeath")] public bool ShowOnDeath { get; set; } = true;
    [JsonPropertyName("ShowOnRoundEndAlive")] public bool ShowOnRoundEndAlive { get; set; } = true;
    [JsonPropertyName("ShowDuringFreezeTime")] public bool ShowDuringFreezeTime { get; set; } = true;

    // Optional limit per opening. Freeze reports always close at round_freeze_end.
    [JsonPropertyName("HideAfterSeconds")] public float HideAfterSeconds { get; set; } = 0f;

    [JsonPropertyName("K4")] public K4Options K4 { get; set; } = new();

    // Chat commands: css_vdi = !vdi and /vdi.
    [JsonPropertyName("Commands")] public List<string> Commands { get; set; } = new() { "css_vdi" };

    [JsonPropertyName("Debug")] public bool Debug { get; set; } = false;

    [JsonPropertyName("ConfigVersion")] public int Version { get; set; } = 1;
}

public class K4Options
{
    // false: no K4 data at all (the banner stays empty, no rank emblem).
    [JsonPropertyName("Enabled")] public bool Enabled { get; set; } = true;

    // Tiles in the killer banner, at most 4:
    // kd, hs, mvp, win, kills, deaths, assists, acc, points. Empty list = empty banner.
    [JsonPropertyName("Banner")] public List<string> Banner { get; set; } = new() { "kd", "hs", "mvp", "win" };

    // Rank emblem at the right end of the banner: "auto" (as in K4's panorama.rank-icons), "competitive", "wingman", "none".
    [JsonPropertyName("RankIcons")] public string RankIcons { get; set; } = "auto";

    // Statistics (K/D, HS %, MVP, win rate ...) are read from K4's database (SQLite or MySQL from
    // configs/plugins/K4-System/k4-system.jsonc), SELECT only. How old they may get, seconds.
    [JsonPropertyName("CacheSeconds")] public int CacheSeconds { get; set; } = 60;
}
