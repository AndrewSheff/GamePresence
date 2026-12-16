# Contributing

Game Presence is a small Windows Forms application. Keep it usable as one executable. Start with one change and a synthetic example that demonstrates it.

## Local checks

1. Install the .NET Framework 4.7.2 developer pack on Windows. Use Windows PowerShell 5.1.
2. Run `.\scripts\Build.ps1` at the repository root. For the first build, allow the public image downloads described in [Artwork](docs/artwork.md).
3. Close any running Game Presence window before the full test suite. Run `.\scripts\Test.ps1`. The GSI test refuses to take over an active source.
4. For UI changes, inspect the synthetic previews in `obj\preview\en` and `obj\preview\ru`. Refresh the relevant images in `docs/images` if their appearance changed.

## Project layout

| Path | Responsibility |
| --- | --- |
| [src/Core](src/Core) | Common activity model, local settings, translation lookup and preview assets |
| [src/UI](src/UI) | Window lifetime, drawing, settings and explicit Dota activation |
| [src/Discord](src/Discord) | One desktop IPC session, updates and cleanup |
| [src/Games](src/Games) | Source selection, game adapters and shared Valve loopback transport |
| [locales](locales) | English and Russian text bundled in the same executable |
| [tests](tests) | PowerShell checks, synthetic game events, mock Discord pipe and window renders |

Keep game parsing inside its adapter. A running process alone cannot establish that a match is active. Expire stale data. Do not change unrelated game configs, system network settings or startup behavior. Keep the window off by default and ensure the close button ends the process.

For new text, add matching keys to both catalogs. Keep formatting arguments identical and check longer labels at Windows display scaling above 100%. Hero and map names come from the game. Avoid using raw game strings as URLs or translation keys.

## Pull requests

Describe the user-visible change and the checks you ran. Distinguish synthetic tests, local previews and checks on another Discord account. Redact private information as described in [Security](SECURITY.md). Review the [release checklist](docs/release-checklist.md) when preparing a build.
