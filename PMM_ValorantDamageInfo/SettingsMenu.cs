using System.Runtime.CompilerServices;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using MenuManager;
using Microsoft.Extensions.Logging;

namespace PMM_ValorantDamageInfo;

public partial class Plugin
{
    private enum SettingsPage { Main, Timing, Appearance, Banner, Reset }
    private static readonly string[] Styles = ["agent", "medal", "stats", "duel", "team", "letter"];
    private static readonly string[] RowChoices = Enumerable.Range(1, Rows).Select(i => i.ToString(Inv)).ToArray();

    private IReadOnlyList<string> BannerFor(PlayerPrefs prefs) =>
        prefs.Banner is { } keys ? keys : Config.K4.Banner;

    // Keep slot order, even for empty tiles. Selecting a metric already in use swaps the two.
    private static string[] SetTile(IReadOnlyList<string> current, int slot, string key)
    {
        var result = Enumerable.Range(0, Tiles).Select(i => i < current.Count ? current[i] : "").ToArray();
        int other = key == "" ? -1 : Array.IndexOf(result, key);
        if (other >= 0) result[other] = result[slot];
        result[slot] = key;
        return result;
    }

    private void OpenSettings(CCSPlayerController player, SettingsPage page = SettingsPage.Main)
    {
        if (_unloaded || !player.IsValid || player.SteamID == 0) return;
        try
        {
            ShowPmmMenu(player, page);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Unable to open the PMM settings menu");
            Reply(player, T(player, "menu.unavailable"));
        }
    }

    // Resolve the shared API only on demand so the report still works without PMM.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ShowPmmMenu(CCSPlayerController player, SettingsPage page)
    {
        var api = new PluginCapability<IMenuApi>("menu:nfcore").Get()
            ?? throw new InvalidOperationException("MenuManagerCore is not loaded");
        var prefs = Prefs(player);
        string Label(string key) => T(player, "menu." + key);
        void Home(CCSPlayerController p) => OpenSettings(p);
        var menu = api.GetMenu(Label(page.ToString().ToLowerInvariant()), page == SettingsPage.Main ? null : Home);
        void Change(CCSPlayerController p, PlayerPrefs next)
        {
            UpdatePrefs(p, next);
            OpenSettings(p, page);
        }

        void Toggle(string name, bool value, Func<PlayerPrefs, bool, PlayerPrefs> update) =>
            api.AddToggle(menu, Label(name), value, (p, _) => Change(p, update(Prefs(p), !value)));

        void Select(string name, string[] choices, int current, Func<PlayerPrefs, int, PlayerPrefs> update)
        {
            void Pick(CCSPlayerController p, int index)
            {
                if ((uint)index < choices.Length) Change(p, update(Prefs(p), index));
            }
            string label = Label(name);
            var type = api.GetMenuType(player);
            if (type is MenuType.PanoramaMenu or MenuType.CsgoMenu)
            {
                var option = api.AddSelect(menu, label, choices[current], choices, (p, _, index) => Pick(p, index));
                // Panorama renders the selected value separately. CS:GO menus use only the text.
                if (type == MenuType.PanoramaMenu) option.Text = label;
            }
            else
                menu.AddMenuOption($"[{choices[current]}] {label}", (p, _) => Pick(p, (current + 1) % choices.Length));
        }

        switch (page)
        {
            case SettingsPage.Main:
                Toggle("enabled", !IsOff(player), (s, v) => s with { Enabled = v });
                menu.AddMenuOption(Label("timing"), (p, _) => OpenSettings(p, SettingsPage.Timing));
                menu.AddMenuOption(Label("appearance"), (p, _) => OpenSettings(p, SettingsPage.Appearance));
                menu.AddMenuOption(Label("banner"), (p, _) => OpenSettings(p, SettingsPage.Banner), !Config.K4.Enabled);
                menu.AddMenuOption(Label("defaults"), (p, _) => OpenSettings(p, SettingsPage.Reset));
                if (!Config.Enabled) Reply(player, T(player, "chat.disabled"));
                break;
            case SettingsPage.Timing:
                Toggle("death", prefs.ShowOnDeath ?? Config.ShowOnDeath, (s, v) => s with { ShowOnDeath = v });
                Toggle("expand", prefs.AlwaysShowOnDeath ?? Config.AlwaysShowOnDeath, (s, v) => s with { AlwaysShowOnDeath = v });
                Toggle("alive", prefs.ShowOnRoundEndAlive ?? Config.ShowOnRoundEndAlive, (s, v) => s with { ShowOnRoundEndAlive = v });
                Toggle("freeze", prefs.ShowDuringFreezeTime ?? Config.ShowDuringFreezeTime, (s, v) => s with { ShowDuringFreezeTime = v });
                break;
            case SettingsPage.Appearance:
                Select("position", Positions.Select(Label).ToArray(), Array.IndexOf(Positions, prefs.Position ?? Config.Position),
                    (s, i) => s with { Position = Positions[i] });
                Select("style", Styles.Select(Label).ToArray(), Array.IndexOf(Styles, prefs.AvatarStyle ?? Config.AvatarStyle),
                    (s, i) => s with { AvatarStyle = Styles[i] });
                Select("rows", RowChoices, (prefs.MaxRows ?? Config.MaxRows) - 1, (s, i) => s with { MaxRows = i + 1 });
                break;
            case SettingsPage.Banner:
                var keys = BannerFor(prefs);
                string[] choices = [Label("empty"), .. TileKeys.Select(k => T(player, "tile." + k))];
                for (int i = 0; i < Tiles; i++)
                {
                    int slot = i;
                    int current = i < keys.Count ? Array.IndexOf(TileKeys, keys[i]) + 1 : 0;
                    Select("tile" + slot, choices, current, (s, index) => s with
                    {
                        Banner = SetTile(BannerFor(s), slot, index == 0 ? "" : TileKeys[index - 1])
                    });
                }
                menu.AddMenuOption(Label("defaults"), (p, _) => Change(p, Prefs(p) with { Banner = null }));
                break;
            case SettingsPage.Reset:
                menu.AddMenuOption(Label("confirm"), (p, _) =>
                {
                    UpdatePrefs(p, Defaults);
                    Home(p);
                });
                menu.AddMenuOption(Label("cancel"), (p, _) => Home(p));
                break;
        }
        menu.Open(player);
    }
}
