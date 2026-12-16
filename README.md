<h1 align="center">Game Presence</h1>

<p align="center">Share match stats in Discord from a single Windows app.</p>

<p align="center">
  <a href="https://github.com/AndrewSheff/GamePresence/releases/latest/download/GamePresence.exe"><strong>Download GamePresence.exe for Windows</strong></a>
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ru.md">Русский</a> · <a href="docs/guide.md">Setup</a> · <a href="CHANGELOG.md">Changes</a>
</p>

<p align="center">
  <img src="docs/images/dota2-en.png" width="48%" alt="Dota 2 preview with Puck, level, Radiant side and score">
  <img src="docs/images/cs2-en.png" width="48%" alt="Counter-Strike 2 preview with Mirage, CT side and score">
</p>

*Game Presence previews using sample matches. The Discord client controls the final layout.*

| Game | What friends can see | Source |
| --- | --- | --- |
| Dota 2 | Hero portrait, level, Radiant or Dire, kills/deaths/assists, score and match clock | Valve Game State Integration |
| Counter-Strike 2 and CS:GO Legacy | Map badge, mode, side, round score and personal stats | Valve Game State Integration |
| [Rainbow Six Siege](docs/images/r6siege-en.png) | Operator, playlist, mode and team score after a saved round | Local Match Replay files |

## Get started

Run `GamePresence.exe` directly. No installation or extraction is required. You need Windows, .NET Framework 4.7.2 or later and the Discord desktop app for sharing.

1. Open Game Presence. It starts **off**.
2. For Dota 2, use **Activate** once if prompted. Hover over it to review the Steam change. For Siege, enable Match Replay in the game.
3. Click **Enable** and launch the game normally. Minimize the window to keep sharing.
4. **Disable** stops sharing. Closing the window exits the app completely. There is no tray process or auto-start.

**Try a demo privately** by opening [Settings](docs/images/settings-en.png), selecting a demo and checking **Preview only** before enabling it. Without that check, the demo can appear on Discord.

The **Language** menu offers **Windows default**, **Русский** and **English**. Automatic mode uses Russian on a Russian Windows display language and English otherwise. Saving changes updates the app and its Discord cards.

## Build and test

Use Windows PowerShell 5.1 and the .NET Framework 4.7.2 targeting pack. Run from the project root.

```powershell
.\scripts\Build.ps1
.\scripts\Test.ps1
```

The first build restores verified [artwork](docs/artwork.md) from Steam and GitHub. Later builds can use `.\scripts\Build.ps1 -Offline`. The result is `bin\Release\GamePresence.exe`. Tests use synthetic data and a separate Discord test pipe.

## Learn more

- [Setup and troubleshooting](docs/guide.md) covers Steam, saved rounds, performance labels and missing data.
- [Privacy and security](SECURITY.md) explains local data access and what leaves the computer.
- [Contributing](CONTRIBUTING.md) includes the project layout and checks for pull requests.

The project code uses the [MIT License](LICENSE). Game artwork and trademarks belong to their respective owners. Game Presence is an independent project.
