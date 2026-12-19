# PMM_ValorantDamageInfo 0.1.1

[English](#english) · [Русский](#русский) · [README](README.md)

## English

### Requirements

- A CS2 x64 server with [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp) 1.0.377 or newer and a client addon distributed to players through MultiAddonManager.
- The .NET 10 SDK to compile the server plugin. CS2 Workshop Tools to compile the client addon.
- [PanoramaMenuManager](https://github.com/RRimmer/PanoramaMenuManagerCS2) 1.3.01 for the `!vdi` settings menu. The report itself has its own layout.
- Optional [K4-System](https://github.com/karola3vax/K4-System) 8.x for rank, XP and statistics. The plugin reads equipped agents and medals from CS2. WeaponSkins is optional.

### Install from source

1. Run `dotnet build PMM_ValorantDamageInfo.sln -c Release` at the repository root.
2. Copy the **contents** of `PMM_ValorantDamageInfo/bin/Release/net10.0/` into `game/csgo/addons/counterstrikesharp/plugins/PMM_ValorantDamageInfo/`. Include the dependency manifest, language files and native SQLite runtimes. PMM and K4 install their own shared API assemblies. Leave both API projects' build outputs out of the plugin folder.
3. For a new installation, copy the [example configuration](configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc) to the same relative path under `game/csgo/addons/counterstrikesharp/`, or let the plugin generate it. Keep your existing configuration and the plugin's `players.json` on upgrades.
4. Merge [the panorama folder](PMM_ValorantDamageInfo/panorama) into your addon's content folder, preserving the `panorama/layout`, `panorama/styles` and `panorama/images` paths. Compile the addon in Workshop Tools, update the addon distributed by the server and reconnect. Use the existing XML and CSS unless you changed the generator.
5. Load the plugin and type `!vdi test` in chat. Check `!vdi` for personal settings. The position in `!menu` controls the PMM panel. The position in `!vdi` controls the report.

### Verify an update

- In the server console, `css_pmm_vdi` should print a single status block. If two appear, check `css_plugins list` and move backup copies outside the plugins tree before restarting.
- Run `css_pmm_vdi reload` after changing the JSONC. Reload the plugin itself after changing `Commands`. A player's saved choices override individual defaults. The global `Enabled` and `K4.Enabled` switches still apply.
- Check the death card, survive a round and review it during the next freeze time. These triggers are independent. The report closes when freeze time ends.
- If the rank appears but the tiles are missing, inspect `stats`, `cached`, `banner` and `error` in the status. Rank and XP come from K4's shared API. Most tiles use read-only queries against its SQLite or MySQL statistics table. The plugin reads the storage settings from `configs/plugins/K4-System/k4-system.jsonc` on the server. Keep that file private.

## Русский

### Требования

- Сервер CS2 x64 с [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp) 1.0.377 или новее и клиентский аддон, который игроки получают через MultiAddonManager.
- .NET 10 SDK для сборки плагина и CS2 Workshop Tools для сборки аддона.
- Для личного меню `!vdi` нужен [PanoramaMenuManager](https://github.com/RRimmer/PanoramaMenuManagerCS2) 1.3.01. У самой сводки своя разметка.
- Для звания, опыта и статистики можно установить [K4-System](https://github.com/karola3vax/K4-System) 8.x. Сведения об экипированном агенте и медали берутся из CS2. WeaponSkins необязателен.

### Установка из исходников

1. В корне репозитория выполните `dotnet build PMM_ValorantDamageInfo.sln -c Release`.
2. Перенесите **содержимое** `PMM_ValorantDamageInfo/bin/Release/net10.0/` в `game/csgo/addons/counterstrikesharp/plugins/PMM_ValorantDamageInfo/`. Сохраните файл `.deps.json` и структуру папок `lang` и `runtimes`. Общие DLL устанавливаются с PMM и K4 в `shared`. Выходные папки проектов API копировать на сервер не нужно.
3. При первой установке скопируйте [пример конфига](configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc) с сохранением пути относительно `game/csgo/addons/counterstrikesharp/` или дождитесь автоматического создания файла. При обновлении сохраните рабочий конфиг и `players.json` рядом с DLL плагина.
4. Объедините [папку panorama](PMM_ValorantDamageInfo/panorama) с содержимым клиентского аддона. Сохраните пути `panorama/layout`, `panorama/styles` и `panorama/images`. Соберите аддон в Workshop Tools, обновите его на сервере и переподключитесь. XML и CSS уже включены в проект.
5. Загрузите плагин и введите в чате `!vdi test`. Откройте настройки через `!vdi`. Положение самого меню задаётся в `!menu`, а положение сводки — в `!vdi`.

### Проверка после обновления

- В серверной консоли команда `css_pmm_vdi` должна вывести один блок состояния. Если их два, проверьте `css_plugins list`, вынесите резервные копии из дерева `plugins` и перезапустите сервер.
- После правки JSONC выполните `css_pmm_vdi reload`. Изменение `Commands` требует перезагрузки плагина. Личные настройки игрока применяются поверх серверных значений по умолчанию. Общие выключатели `Enabled` и `K4.Enabled` сохраняют приоритет.
- Проверьте сводку после смерти, в конце раунда для выживших и во время следующей заморозки. Каждый показ включается отдельно. При завершении заморозки сводка закрывается.
- Если видно звание, но отсутствуют показатели, проверьте поля `stats`, `cached`, `banner` и `error`. Звание и опыт идут через API K4. Остальные показатели читаются из таблицы статистики SQLite или MySQL. Параметры подключения берутся из серверного файла `configs/plugins/K4-System/k4-system.jsonc`. Не публикуйте его вместе с исходниками.
