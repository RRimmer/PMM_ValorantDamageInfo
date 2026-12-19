namespace PMM_ValorantDamageInfo;

// Weapon names from game events ("ak47", "knife_t", "inferno") and entity designer names
// ("weapon_ak47") -> icon class of the layout (w-<icon>, see tools/gen_layout.py WEAPONS) and a display name.
internal static class Weapons
{
    internal readonly record struct Info(string Icon, string Name, bool Utility);

    private static readonly Dictionary<string, Info> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ak47"] = new("ak47", "AK-47", false),
        ["aug"] = new("aug", "AUG", false),
        ["awp"] = new("awp", "AWP", false),
        ["bizon"] = new("bizon", "PP-Bizon", false),
        ["cz75a"] = new("cz75a", "CZ75-Auto", false),
        ["deagle"] = new("deagle", "Desert Eagle", false),
        ["elite"] = new("elite", "Dual Berettas", false),
        ["famas"] = new("famas", "FAMAS", false),
        ["fiveseven"] = new("fiveseven", "Five-SeveN", false),
        ["g3sg1"] = new("g3sg1", "G3SG1", false),
        ["galilar"] = new("galilar", "Galil AR", false),
        ["glock"] = new("glock", "Glock-18", false),
        ["hkp2000"] = new("hkp2000", "P2000", false),
        ["p2000"] = new("p2000", "P2000", false),
        ["m249"] = new("m249", "M249", false),
        ["m4a1"] = new("m4a1", "M4A4", false),
        ["m4a4"] = new("m4a1", "M4A4", false),
        ["m4a1_silencer"] = new("m4a1_silencer", "M4A1-S", false),
        ["m4a1_silencer_off"] = new("m4a1_silencer", "M4A1-S", false),
        ["mac10"] = new("mac10", "MAC-10", false),
        ["mag7"] = new("mag7", "MAG-7", false),
        ["mp5sd"] = new("mp5sd", "MP5-SD", false),
        ["mp7"] = new("mp7", "MP7", false),
        ["mp9"] = new("mp9", "MP9", false),
        ["negev"] = new("negev", "Negev", false),
        ["nova"] = new("nova", "Nova", false),
        ["p250"] = new("p250", "P250", false),
        ["p90"] = new("p90", "P90", false),
        ["revolver"] = new("revolver", "R8 Revolver", false),
        ["sawedoff"] = new("sawedoff", "Sawed-Off", false),
        ["scar20"] = new("scar20", "SCAR-20", false),
        ["sg556"] = new("sg556", "SG 553", false),
        ["ssg08"] = new("ssg08", "SSG 08", false),
        ["taser"] = new("taser", "Zeus x27", false),
        ["tec9"] = new("tec9", "Tec-9", false),
        ["ump45"] = new("ump45", "UMP-45", false),
        ["usp_silencer"] = new("usp_silencer", "USP-S", false),
        ["usp_silencer_off"] = new("usp_silencer", "USP-S", false),
        ["xm1014"] = new("xm1014", "XM1014", false),
        ["hegrenade"] = new("hegrenade", "HE", true),
        ["inferno"] = new("molotov", "Molotov", true),
        ["molotov"] = new("molotov", "Molotov", true),
        ["incgrenade"] = new("incgrenade", "Incendiary", true),
        ["flashbang"] = new("flashbang_assist", "Flashbang", true),
        ["smokegrenade"] = new("hegrenade", "Smoke", true),
        ["decoy"] = new("hegrenade", "Decoy", true),
        ["planted_c4"] = new("planted_c4", "C4", true),
        ["c4"] = new("planted_c4", "C4", true),
    };

    private static readonly Info Knife = new("knife", "Knife", false);

    // Every icon the layout has (w-<icon>), for clearing stale classes.
    internal static readonly string[] Icons = Map.Values.Select(i => i.Icon).Append("knife").Distinct().ToArray();

    // null: not a weapon (world, fall damage, trigger_hurt ...).
    internal static Info? Find(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string n = raw.Trim();
        if (n.StartsWith("weapon_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(7);
        if (Map.TryGetValue(n, out var info)) return info;
        if (n.Contains("knife", StringComparison.OrdinalIgnoreCase) || n.Contains("bayonet", StringComparison.OrdinalIgnoreCase))
            return Knife;
        return null;
    }

    internal static bool IsUtility(string? raw) => Find(raw) is not { } i || i.Utility;
}
