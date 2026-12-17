<h1 align="center">Game Presence</h1>

<p align="center">Share match stats and character progress in Discord from a single Windows app.</p>

<p align="center">
  <a href="https://github.com/AndrewSheff/GamePresence/releases/latest/download/GamePresence.exe"><strong>Download GamePresence.exe for Windows</strong></a>
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ru.md">Русский</a> · <a href="docs/guide.md">Setup</a> · <a href="CHANGELOG.md">Changes</a>
</p>

<p align="center">
  <img src="docs/images/cyberpunk-en.png" width="48%" alt="Cyberpunk 2077 character and progress preview">
  <img src="docs/images/stardew-en.png" width="48%" alt="Stardew Valley farm progress and daily highlight preview">
</p>

*Game Presence previews using sample data. The Discord client controls the final layout.*

| Game | What friends can see | Source |
| --- | --- | --- |
| [Dota 2](docs/images/dota2-en.png) | Hero portrait, level, Radiant or Dire, kills/deaths/assists, score and match clock | Valve Game State Integration |
| [Counter-Strike 2 and CS:GO Legacy](docs/images/cs2-en.png) | Map badge, mode, side, round score and personal stats | Valve Game State Integration |
| [Rainbow Six Siege](docs/images/r6siege-en.png) | Operator, playlist, mode and team score after a saved round | Local Match Replay files |
| [Fortnite](docs/guide.md#fortnite) | Battle Royale Solo and Duos phases, placement, eliminations, assists and session totals | Local game log and completed replays |
| [Cyberpunk 2077](docs/images/cyberpunk-en.png) | Build, level, Street Cred, district, gigs and session gains | Local save metadata |
| [Stardew Valley](docs/images/stardew-en.png) | Year, a progress title, a statistic of your choice and the previous day's highlight | Local 1.6 farm saves |

[Dota 2 card settings](docs/guide.md#dota-2-card) let you preview 12 match situations, highlight fights, pin a stat or keep personal numbers private.

[Main window](docs/images/off-en.png) · [Game settings](docs/images/settings-games-en.png) · [Fortnite result](docs/images/fortnite-result-main-en.png)

For [Cyberpunk 2077](docs/guide.md#cyberpunk-2077), save the game to update your card. In [Stardew Valley](docs/guide.md#stardew-valley), finish a day on a farm you host. Both integrations work without mods.

## Get started

Run `GamePresence.exe` directly. No installation or extraction is required. You need Windows, .NET Framework 4.7.2 or later and the Discord desktop app for sharing.

1. Open Game Presence. It starts **off**.
2. For Dota 2, use **Activate** once if prompted. Hover over it to review the Steam change. For Siege, enable Match Replay. For Fortnite results and session totals, enable replay recording in the game.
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
