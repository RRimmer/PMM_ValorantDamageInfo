using System.Text.Json;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace PMM_ValorantDamageInfo;

public partial class Plugin
{
    // The generator and the DLL use the same local list of CS2 inventory images.
    private static readonly HashSet<string> PortraitKeys = LoadPortraitKeys();

    private static HashSet<string> LoadPortraitKeys()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("VDI.Portraits")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!.Keys.ToHashSet(StringComparer.Ordinal);
    }

    internal readonly record struct Portrait(string? Agent, string? Medal)
    {
        public string? Image(string style, CsTeam team) => style switch
        {
            "medal" when Medal != null => Medal,
            "agent" or "medal" => Agent ?? (team == CsTeam.Terrorist ? "agent-t" : "agent-ct"),
            _ => null
        };
    }

    internal static Portrait ResolvePortrait(string? model, int pin)
    {
        string file = (model ?? "").Replace('\\', '/');
        file = file[(file.LastIndexOf('/') + 1)..].ToLowerInvariant();
        int dot = file.IndexOf('.');
        string agent = "agent-" + (dot < 0 ? file : file[..dot]);
        string medal = "medal-" + pin.ToString(Inv);
        return new(PortraitKeys.Contains(agent) ? agent : null, PortraitKeys.Contains(medal) ? medal : null);
    }

    // A report may repaint on every hurt event. Cache the other rows until
    // respawn, but always read the actual participants again at death.
    private readonly Portrait?[] _portraits = new Portrait?[MaxSlots];
    private Portrait CachedPortrait(CCSPlayerController p) => _portraits[p.Slot] ??= ReadPortrait(p);

    // WeaponSkins applies its selections to the same fields as the game.
    private Portrait ReadPortrait(CCSPlayerController player)
    {
        string? model = null;
        int pin = 0;
        try
        {
            if (player.PlayerPawn.Value is { IsValid: true } pawn &&
                pawn.CBodyComponent is { } body && body.Handle != IntPtr.Zero &&
                body.SceneNode is { } node && node.Handle != IntPtr.Zero &&
                node.GetSkeletonInstance() is { } skeleton && skeleton.Handle != IntPtr.Zero &&
                skeleton.ModelState is { } state && state.Handle != IntPtr.Zero)
                model = state.ModelName;
        }
        catch (Exception e) { Dbg("Agent unavailable: {Error}", e.Message); }
        try
        {
            var inventory = player.InventoryServices;
            if (inventory != null && inventory.Handle != IntPtr.Zero && inventory.Rank.Length > 5)
                pin = (int)inventory.Rank[5];
        }
        catch (Exception e) { Dbg("Medal unavailable: {Error}", e.Message); }
        return ResolvePortrait(model, pin);
    }
}
