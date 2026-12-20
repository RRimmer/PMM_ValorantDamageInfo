# PMM_ValorantDamageInfo

[![Boosty](https://img.shields.io/badge/Boosty-Support%20%2F%20%D0%9F%D0%BE%D0%B4%D0%B4%D0%B5%D1%80%D0%B6%D0%B0%D1%82%D1%8C-F15F2C?style=for-the-badge&logo=boosty&logoColor=white)](https://boosty.to/rimmerquinella)

<h3 align="center">Больше моих плагинов и более подробная информация на моем сайте</h3>
<h2 align="center"><a href="https://genesis-cs.space/menuconstructor/menumanager/plugins/">GENESIS-CS.SPACE</a></h2>
<p align="center">
  <a href="https://genesis-cs.space/menuconstructor/menumanager/plugins/"><img src="images/PMMPluginsMini.jpg" width="100%" alt="PMM MenuManager — many plugins in one place"></a><br>
  <a href="https://genesis-cs.space/menuconstructor/menumanager/plugins/"><img src="images/pmm_valorantdamageinfo.png" width="100%" alt="PMM Valorant Damage Info for CS2"></a>
</p>

[English](#english) · [Русский](#русский) · [Installation / Установка](INSTALL.md) · [0.1.1](CHANGELOG.md#011)

## English

**PMM_ValorantDamageInfo 0.1.1** by **Rimmer** is a Valorant-style combat report for Counter-Strike 2. After you die, the top card shows who killed you, the weapon, distance and remaining HP. Below it, each row compares the damage you dealt and received and shows where each hit landed.

<img align="right" width="300" src="images/combat-report.png" alt="In-game combat report showing damage, hits, a kill and an assist">

- Review kills, assists, headshots, damage from grenades, falls and the bomb. A lethal hit counts its full damage.
- Survived the round? Review the report during the restart delay. The previous round is also available during freeze time.
- Choose an agent, medal, match K/D, duel score, team emblem or initial. Display up to eight rows.
- With [K4-System](https://github.com/karola3vax/K4-System), see the killer's rank, XP and four statistics of your choice.

### Player controls

| Control | Action |
| --- | --- |
| `!vdi` | Open personal settings in [PanoramaMenuManager](https://github.com/RRimmer/PanoramaMenuManagerCS2) |
| `!vdi on` / `!vdi off` | Enable or disable automatic reports |
| **R** / `!vdi hide` | Toggle the current report |
| `!vdi test` | Preview a report for 20 seconds |
| `!vdi test medal` | Preview a portrait style without changing your preference |

<br clear="right">

### Steam Workshop addon

The client addon is already available on [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3823363089). To use it without building it yourself, add this line to your MultiAddonManager configuration.

```cfg
mm_extra_addons "3823363089"
```

If you already use `mm_extra_addons`, add `3823363089` to the existing list and keep your other addon IDs.

### Build and modify

This repository contains the server and Panorama sources. Build from the repository root with the .NET 10 SDK. NuGet restores the packages. The two shared API projects are included.

```sh
dotnet build PMM_ValorantDamageInfo.sln -c Release
```

- [Damage tracking](PMM_ValorantDamageInfo/Tracker.cs) records hits. [Report.cs](PMM_ValorantDamageInfo/Report.cs) selects and sorts rows. [Rounds.cs](PMM_ValorantDamageInfo/Rounds.cs) carries the report across respawn.
- [SettingsMenu.cs](PMM_ValorantDamageInfo/SettingsMenu.cs) defines the PMM menu. [Prefs.cs](PMM_ValorantDamageInfo/Prefs.cs) saves per-player overrides. See the [server defaults](configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc).
- [Hud.cs](PMM_ValorantDamageInfo/Hud.cs) sends the values and classes to Panorama. Edit [gen_layout.py](tools/gen_layout.py) and run `python tools/gen_layout.py` with Python 3.10+ to regenerate XML and CSS. Keep the row and tile counts in sync with the C# constants.
- [portraits.json](tools/portraits.json) maps portrait keys to CS2 resources. After editing it, regenerate the layout and rebuild both the plugin and the Workshop addon.

See [INSTALL.md](INSTALL.md#english) for server paths, addon setup and verification.

## Русский

**PMM_ValorantDamageInfo 0.1.1** от **Rimmer** добавляет в CS2 боевую сводку в стиле Valorant. После смерти в верхней карточке видны убийца, оружие, дистанция и оставшееся здоровье. Слева в каждой строке показан нанесённый урон, справа — полученный. Цифры у силуэтов показывают попадания в голову, корпус и ноги.

- В сводке отмечены убийства, помощь, урон от гранат, падения и взрыва бомбы. Смертельный удар учитывается полностью.
- Выжившие видят итоги в конце раунда. Во время заморозки можно ещё раз посмотреть результат прошлого раунда.
- Доступны шесть вариантов оформления портрета и от одной до восьми строк. Для баннера [K4-System](https://github.com/karola3vax/K4-System) можно выбрать четыре показателя.
- Язык меню и сводки зависит от языка игрока. В комплекте есть русский и английский переводы.

### Управление

| Команда | Действие |
| --- | --- |
| `!vdi` | Открыть личные настройки в [PanoramaMenuManager](https://github.com/RRimmer/PanoramaMenuManagerCS2) |
| `!vdi on` / `!vdi off` | Включить или отключить автоматический показ |
| **R** / `!vdi hide` | Скрыть или развернуть открытую сводку |
| `!vdi test` | Посмотреть пример на 20 секунд |
| `!vdi test medal` | Посмотреть вариант с медалью без сохранения выбора |

### Аддон в Steam Workshop

Клиентский аддон уже загружен в [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3823363089). Чтобы подключить его без самостоятельной сборки, добавьте в конфиг MultiAddonManager следующую строку.

```cfg
mm_extra_addons "3823363089"
```

Если у вас уже задан `mm_extra_addons`, добавьте `3823363089` в существующий список, сохранив ID остальных аддонов.

### Сборка и доработка

Установите .NET 10 SDK и выполните в корне проекта следующую команду. NuGet восстановит пакеты, а оба общих API соберутся из исходников.

```sh
dotnet build PMM_ValorantDamageInfo.sln -c Release
```

| Что изменить | Где искать |
| --- | --- |
| Учёт попаданий, сортировку и показ между раундами | [Tracker.cs](PMM_ValorantDamageInfo/Tracker.cs), [Report.cs](PMM_ValorantDamageInfo/Report.cs), [Rounds.cs](PMM_ValorantDamageInfo/Rounds.cs) |
| Меню и сохранение личных настроек | [SettingsMenu.cs](PMM_ValorantDamageInfo/SettingsMenu.cs), [Prefs.cs](PMM_ValorantDamageInfo/Prefs.cs) |
| Настройки сервера | [Config.cs](PMM_ValorantDamageInfo/Config.cs), [ConfigFile.cs](PMM_ValorantDamageInfo/ConfigFile.cs), [пример JSONC](configs/plugins/PMM_ValorantDamageInfo/PMM_ValorantDamageInfo.jsonc) |
| Подписи и переводы | [lang/ru.json](PMM_ValorantDamageInfo/lang/ru.json), [lang/en.json](PMM_ValorantDamageInfo/lang/en.json) |
| Статистику и значения в карточке | [K4.cs](PMM_ValorantDamageInfo/K4.cs), [Hud.cs](PMM_ValorantDamageInfo/Hud.cs) |
| Разметку, стили и портреты | [gen_layout.py](tools/gen_layout.py), [portraits.json](tools/portraits.json), [Panorama](PMM_ValorantDamageInfo/panorama) |

Для изменения XML и CSS правьте генератор и запускайте `python tools/gen_layout.py` с Python 3.10+. Сверяйте число строк и ячеек с константами в `Hud.cs`. Каталог портретов используется и генератором, и DLL. После его изменения запустите генератор и пересоберите плагин и аддон.

[Установка и проверка](INSTALL.md#русский) · [История изменений](CHANGELOG.md)

## Credits / Авторы

- **Rimmer** · [PanoramaMenuManagerCS2](https://github.com/RRimmer/PanoramaMenuManagerCS2) · [GPL v3](LICENSE)
- [K4-System](https://github.com/karola3vax/K4-System) by karola3vax · `K4-SharedApi`, weapon and rank icons · [GPL v3](LICENSE)
- [CSGO-API](https://github.com/ByMykel/CSGO-API) by ByMykel · portrait catalog data · [MIT](LICENSE-CSGO-API)
