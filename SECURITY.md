# Privacy and security

## What the app accesses

- With Stardew Valley running and detection enabled, the app reads the local farm save and can compare it to the game's previous-day backup. It checks the companion SaveGameInfo file, calculates statistics in memory and never writes to the save folder. Friendship and multiplayer progress contribute to the aggregate Perfection estimate. Names, IDs, social details and the files stay off the card. Please keep personal saves out of issues and tests.

- Game Presence starts with sharing disabled. With the window focused, it may read the current Steam profile to display the Dota activation state. Changing Dota launch options requires the **Activate** button. The app waits for Steam to close and creates a backup.
- With sharing enabled, the app checks local game processes and game folders. It reads local Valve GSI events on `127.0.0.1` and supported Siege replay headers. GSI configurations contain per-game tokens. The program does not require administrator privileges, a service, game memory access or a Discord account token.
- While enabled, Fortnite detection reads recent local log entries and matches final result events from completed replay files. Only the file's own embedded key is used for protected events. Recordings, keys, names and raw log lines stay off the card. No replay files or game settings are modified.
- During a Dota 2 match the app compares recent counters in memory to detect short highlights. The match ID helps separate matches and stays off the card. **Settings → Games → Dota 2 → Hide personal stats** also removes personal numbers and performance titles from the icon tooltips. The hero, level, side, team score, match time and confirmed result can still appear.
- Settings are stored per Windows user. Generated GSI files and Steam backups remain on disk. Game Presence keeps match data in memory and does not write raw match payloads to a log.
- During Cyberpunk 2077 detection the app reads local save metadata only while the game is running. It never writes to the save folder. The card can include the saved district, a change of district, build, difficulty and completed gig count. Each can be hidden under **Settings → Games → Cyberpunk 2077**. Save files, playthrough IDs, quest IDs, titles and coordinates stay off the card.
- Discord receives the activity through its desktop client, including the game name, stats, timestamps and public image URLs. The bundled application ID is public. The app does not send Steam IDs, local paths, replay files or GSI tokens in these cards.
- **Preview only** disables Discord publishing. Normal game detection can still prepare local game configurations. Select a demo and preview mode together to try the display without starting the game monitor.
- Closing the window stops game monitoring and the Discord session. See the [setup guide](docs/guide.md) for removing the generated configurations.

## Reporting a problem

Do not post tokens, Steam account details, full file paths, launch arguments, raw game events, replay files or private screenshots in an issue. Reproduce the issue with a [synthetic example](tests/fixtures) where possible.

If the repository has private vulnerability reporting enabled, use **Security → Report a vulnerability**. Otherwise ask the maintainer for a private channel without including sensitive details in the public request.

## На русском

При включённом показе адаптер Fortnite читает события локального журнала и итоговые блоки завершённых повторов. Ключ для защищённых событий берётся только из самого повтора. Записи, исходные строки журнала, ключи и имена игроков в Discord не отправляются. Файлы игры остаются без изменений.

При включённом показе и запущенной Stardew Valley приложение читает локальный файл фермы, проверяет наличие SaveGameInfo и может сравнить текущий день с предыдущей резервной копией игры. Дружба и прогресс участников учитываются только в общей оценке совершенства. Имена, идентификаторы, сведения об отношениях и файлы в Discord не передаются. Не публикуйте личные сохранения в отчётах об ошибках.

При включённом показе и запущенном Cyberpunk 2077 приложение может читать метаданные сохранений. В папку игры и сохранений оно ничего не записывает. Районы, билд, сложность и число заказов можно скрыть в настройках Cyberpunk. Файлы сейвов, идентификаторы прохождения и заданий, названия заданий и координаты в Discord не отправляются.

После запуска показ выключен. При фокусе окна приложение может проверить параметр Dota в профиле Steam. Его изменение начинается только по нажатию «Активировать». Параметры программы сохраняются для текущего пользователя Windows. Файлы GSI и резервные копии Steam остаются на диске после закрытия.

Игра передаёт данные локально. Discord получает текст карточки, время и публичные ссылки на значки. Для проверки без отправки в Discord выберите «Только предпросмотр» и демо-карточку. Не публикуйте файлы профиля Steam, записи матчей, токены GSI и необработанные события. О проблемах безопасности сообщайте по закрытому каналу. [Подробности настройки](docs/guide.ru.md).
