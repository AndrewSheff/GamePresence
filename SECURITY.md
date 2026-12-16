# Privacy and security

## What the app accesses

- Game Presence starts with sharing disabled. With the window focused, it may read the current Steam profile to display the Dota activation state. Changing Dota launch options requires the **Activate** button. The app waits for Steam to close and creates a backup.
- With sharing enabled, the app checks local game processes and game folders. It reads local Valve GSI events on `127.0.0.1` and supported Siege replay headers. GSI configurations contain per-game tokens. The program does not require administrator privileges, a service, game memory access or a Discord account token.
- Settings are stored per Windows user. Generated GSI files and Steam backups remain on disk. Game Presence keeps match data in memory and does not write raw match payloads to a log.
- Discord receives the activity through its desktop client, including the game name, stats, timestamps and public image URLs. The bundled application ID is public. The app does not send Steam IDs, local paths, replay files or GSI tokens in these cards.
- **Preview only** disables Discord publishing. Normal game detection can still prepare local game configurations. Select a demo and preview mode together to try the display without starting the game monitor.
- Closing the window stops game monitoring and the Discord session. See the [setup guide](docs/guide.md) for removing the generated configurations.

## Reporting a problem

Do not post tokens, Steam account details, full file paths, launch arguments, raw game events, replay files or private screenshots in an issue. Reproduce the issue with a [synthetic example](tests/fixtures) where possible.

If the repository has private vulnerability reporting enabled, use **Security → Report a vulnerability**. Otherwise ask the maintainer for a private channel without including sensitive details in the public request.

## На русском

После запуска показ выключен. При фокусе окна приложение может проверить параметр Dota в профиле Steam. Его изменение начинается только по нажатию «Активировать». Параметры программы сохраняются для текущего пользователя Windows. Файлы GSI и резервные копии Steam остаются на диске после закрытия.

Игра передаёт данные локально. Discord получает текст карточки, время и публичные ссылки на значки. Для проверки без отправки в Discord выберите «Только предпросмотр» и демо-карточку. Не публикуйте файлы профиля Steam, записи матчей, токены GSI и необработанные события. О проблемах безопасности сообщайте по закрытому каналу. [Подробности настройки](docs/guide.ru.md).
