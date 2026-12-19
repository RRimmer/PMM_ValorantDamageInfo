using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PMM_ValorantDamageInfo;

// configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc: JSON with comments and trailing commas.
// CounterStrikeSharp loads only .json / .toml, so the plugin reads this file itself.
// No file: one with the defaults and comments is written. An existing file is never rewritten.
internal static class ConfigFile
{
    public const string FileName = "PMM_ValorantDamageInfo.jsonc";

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
    };

    public static VdiConfig Load(string dir, ILogger log)
    {
        string path = Path.Combine(dir, FileName);
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<VdiConfig>(File.ReadAllText(path), ReadOptions) ?? new VdiConfig();

            var config = new VdiConfig();
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, Render(config), new UTF8Encoding(false));
            return config;
        }
        catch (Exception e)
        {
            log.LogError("{File} was not read, using the defaults: {Error}", path, e.Message);
            return new VdiConfig();
        }
    }

    private static string J(object value) => JsonSerializer.Serialize(value);
    private static string B(bool v) => v ? "true" : "false";
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    // The file with comments. Keep in step with ../configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc.
    public static string Render(VdiConfig c)
    {
        var s = new StringBuilder();
        s.Append("// PMM_ValorantDamageInfo — боевая сводка после смерти и по итогам раунда.\n");
        s.Append("// Комментарии // и /* */ и запятая после последнего элемента разрешены.\n");
        s.Append("// После правки: css_pmm_vdi reload в консоли сервера (Commands — после перезапуска плагина).\n");
        s.Append("{\n");
        s.Append("  // false — плагин ничего не показывает.\n");
        s.Append($"  \"Enabled\": {B(c.Enabled)},\n\n");
        s.Append("  // Скомпилированный layout в клиентском аддоне (с _c на конце).\n");
        s.Append($"  \"LayoutPath\": {J(c.LayoutPath)},\n\n");
        s.Append("  // Кнопка, которая скрывает и показывает сводку, пока она есть на экране:\n");
        s.Append("  //   \"R\" — перезарядка, \"E\" — использовать, \"F\" — осмотр оружия, \"none\" — без кнопки (только !vdi hide).\n");
        s.Append("  // Сервер видит действие, а не клавишу: если игрок переназначил перезарядку, работает его кнопка.\n");
        s.Append($"  \"ToggleKey\": {J(c.ToggleKey)},\n\n");
        s.Append("  // true — при каждой новой смерти сводка снова показывается, даже если игрок скрыл её кнопкой.\n");
        s.Append("  // false — если игрок скрыл сводку, при следующих смертях она остаётся скрытой, пока он не нажмёт кнопку снова.\n");
        s.Append($"  \"AlwaysShowOnDeath\": {B(c.AlwaysShowOnDeath)},\n\n");
        s.Append("  // Маленькая плашка «[R] Боевая сводка», пока сводка скрыта.\n");
        s.Append($"  \"ShowMiniHint\": {B(c.ShowMiniHint)},\n\n");
        s.Append("  // Где появляется меню (сводка): right — справа (по умолчанию), left — слева, center — по центру.\n");
        s.Append($"  \"Position\": {J(c.Position)},\n\n");
        s.Append("  // Размер в процентах: 90, 100, 115, 130.\n");
        s.Append($"  \"Scale\": {c.Scale},\n\n");
        s.Append("  // agent — агент CS2, medal — активная медаль Valve или !pin (если её нет, агент).\n");
        s.Append("  // stats — убийства и смерти за матч только вверху, duel — личный счёт (вы слева).\n");
        s.Append("  // team — нашивка T/CT, letter — первая буква ника. Пример проверки — !vdi test duel.\n");
        s.Append($"  \"AvatarStyle\": {J(c.AvatarStyle)},\n\n");
        s.Append("  // Сколько строк в сводке (1–8). Убийца всегда первой строкой.\n");
        s.Append($"  \"MaxRows\": {c.MaxRows},\n\n");
        s.Append("  // true — показывать и врагов, с которыми не было обмена уроном (бледными строками).\n");
        s.Append($"  \"ShowAllEnemies\": {B(c.ShowAllEnemies)},\n\n");
        s.Append("  // true — союзники, которых вы ранили или которые ранили вас, тоже попадают в сводку.\n");
        s.Append($"  \"ShowTeammates\": {B(c.ShowTeammates)},\n\n");
        s.Append("  // true — строки урона без противника: своя граната / огонь, падение и мир, бомба.\n");
        s.Append($"  \"ShowEnvironmentDamage\": {B(c.ShowEnvironmentDamage)},\n\n");
        s.Append("  // Опыт (очки K4) убийцы крупными цифрами под значком звания.\n");
        s.Append($"  \"ShowKillerExperience\": {B(c.ShowKillerExperience)},\n\n");
        s.Append("  // Блок убийцы: сколько HP у него осталось, клантег, подпись (оружие, в голову, сквозь стену, дистанция).\n");
        s.Append($"  \"ShowKillerHealth\": {B(c.ShowKillerHealth)},\n");
        s.Append($"  \"ShowClanTag\": {B(c.ShowClanTag)},\n");
        s.Append($"  \"ShowKillerCaption\": {B(c.ShowKillerCaption)},\n\n");
        s.Append("  // Показывать сводку сразу после смерти.\n");
        s.Append($"  \"ShowOnDeath\": {B(c.ShowOnDeath)},\n\n");
        s.Append("  // Показывать выжившим итоги раунда во время mp_round_restart_delay.\n");
        s.Append($"  \"ShowOnRoundEndAlive\": {B(c.ShowOnRoundEndAlive)},\n\n");
        s.Append("  // Показывать всем участникам итоги прошлого раунда во время mp_freezetime.\n");
        s.Append($"  \"ShowDuringFreezeTime\": {B(c.ShowDuringFreezeTime)},\n\n");
        s.Append("  // Лимит в секундах с каждого открытия (0 — без таймера). Конец заморозки закрывает итоги.\n");
        s.Append($"  \"HideAfterSeconds\": {F(c.HideAfterSeconds)},\n\n");
        s.Append("  // Интеграция с K4-System (необязательно). Без K4 баннер убийцы пустой и звания нет.\n");
        s.Append("  \"K4\": {\n");
        s.Append("    // false — не брать из K4 ничего.\n");
        s.Append($"    \"Enabled\": {B(c.K4.Enabled)},\n");
        s.Append("    // Плитки в баннере убийцы, не больше 4. Пустой список — пустой баннер.\n");
        s.Append("    //   kd — K/D, hs — % хедшотов, mvp — MVP, win — % выигранных раундов, kills — убийства,\n");
        s.Append("    //   deaths — смерти, assists — помощь, acc — точность, points — очки K4.\n");
        s.Append($"    \"Banner\": {J(c.K4.Banner)},\n");
        s.Append("    // Значок звания в конце баннера: \"auto\" (как panorama.rank-icons у K4), \"competitive\", \"wingman\", \"none\".\n");
        s.Append($"    \"RankIcons\": {J(c.K4.RankIcons)},\n");
        s.Append("    // Статистика читается из базы K4 (SQLite или MySQL — из configs/plugins/K4-System/k4-system.jsonc), только SELECT.\n");
        s.Append("    // Как часто перечитывать, секунд.\n");
        s.Append($"    \"CacheSeconds\": {c.K4.CacheSeconds}\n");
        s.Append("  },\n\n");
        s.Append("  // Команды в чат: css_vdi = !vdi и /vdi (on / off / test / hide).\n");
        s.Append($"  \"Commands\": {J(c.Commands)},\n\n");
        s.Append("  // Подробный лог.\n");
        s.Append($"  \"Debug\": {B(c.Debug)},\n\n");
        s.Append($"  \"ConfigVersion\": {c.Version}\n");
        s.Append("}\n");
        return s.ToString();
    }
}
