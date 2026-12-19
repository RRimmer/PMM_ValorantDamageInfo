# PMM_ValorantDamageInfo 0.1.1

## English

Survivors can review the round during `mp_round_restart_delay`. Players can also review the previous round during `mp_freezetime`. Late kills and assists carry over into that report.

Open `!vdi` to choose when the report appears, where to place it, which portrait to show and how many rows to display. Choose four K4 statistics or leave slots empty. The plugin keeps existing opt-outs when saving preferences in the new format.

When upgrading from 0.1.0, check `ShowOnRoundEndAlive` in your existing config. Set it to `true` for survivors. `ShowOnDeath` and `ShowDuringFreezeTime` default to `true` when omitted. Rebuild the addon for the color SAS and Phoenix portraits. See [installation](INSTALL.md#english).

## Русский

Выжившие могут посмотреть итоги во время `mp_round_restart_delay`. В начале следующего раунда сводка доступна во время `mp_freezetime`. В ней учтены поздние убийства и помощь.

Через `!vdi` игрок выбирает моменты показа, положение сводки, портрет и количество строк. Для баннера K4 можно выбрать четыре показателя или оставить ячейки пустыми. При сохранении в новом формате плагин учитывает прежний список игроков, отключивших сводку.

При обновлении с 0.1.0 проверьте `ShowOnRoundEndAlive` в существующем конфиге. Для показа выжившим задайте `true`. Если параметры `ShowOnDeath` и `ShowDuringFreezeTime` отсутствуют, оба показа включены. Для цветных портретов SAS и Phoenix пересоберите аддон. Подробнее в [инструкции](INSTALL.md#русский).
