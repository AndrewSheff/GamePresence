# Artwork and attribution

Fortnite uses an [Epic Games icon](https://cdn1.epicgames.com/item/fn/FN_Logo_512x512_1024x1024-0a19a924e7f61249ab0c76569abfdc31) in Discord. Game Presence draws its own landscape and local Fortnite illustrations. Fortnite belongs to Epic Games.

The MIT license covers the project code. It does not grant rights to third-party game art, names or trademarks.

| Asset | Source |
| --- | --- |
| Dota 2, Counter-Strike and Siege logos | Steam-hosted images listed in [GameActivity](../src/Core/GameActivity.cs) and [BadgeAsset](../src/Core/BadgeAsset.cs) |
| Cyberpunk 2077 portrait | [Steam game icon](https://avatars.akamai.steamstatic.com/6897c3848f3e0350d512f59d5bae174a1e3739f9_full.jpg) by CD PROJEKT RED |
| Cyberpunk build badges and event emblems | 22 original Game Presence icons from the [artwork branch](https://github.com/AndrewSheff/GamePresence/tree/e1a09b036d76e37e0ed28eee980ad4ba70e3f15d/assets/cyberpunk) |
| Stardew Valley farm portraits and daily badges | 16 original seasonal farm illustrations and 7 pixel icons from the [artwork branch](https://github.com/AndrewSheff/GamePresence/tree/532bbb0badd30c330da944728be2dd45a73b052b/assets/stardew). Stardew Valley is a game by ConcernedApe. |
| Dota 2 hero names and portraits | [Valve hero list](https://www.dota2.com/datafeed/herolist?language=english) and [Steam's Dota image CDN](https://cdn.steamstatic.com/apps/dota2/images/dota_react/heroes/icons/puck.png) |
| CS2 map badges | [MurkyYT/cs2-map-icons](https://github.com/MurkyYT/cs2-map-icons/tree/4c79f4a9e1502c138102cedf30cbe40430764d7d/images) |
| Additional legacy badges | [vgalisson/csgo-map-icons](https://github.com/vgalisson/csgo-map-icons/tree/62aea83e8533a7d22328ca693acc52807f6bab85/256x256) |

Dota 2 and Counter-Strike artwork belongs to Valve. Rainbow Six Siege artwork belongs to Ubisoft. Discord is a trademark of Discord Inc. Project screenshots show sample cards. This project is independent of the game publishers and Discord.

## Reproducing the preview

The repository contains a [SHA-256 manifest](../assets/artwork.sha256). Individual game PNG and JPEG files are excluded from Git. [Restore-Artwork.ps1](../scripts/Restore-Artwork.ps1) downloads missing images from fixed public hosts, checks their hashes before writing them, and stops on a changed local file. Inspect any mismatch before updating a hash. Review usage permissions before redistributing a binary containing third-party artwork.

The resulting EXE contains the artwork for local previews. At runtime Discord receives the public image URL associated with a known game, hero, map, build or event. Only embedded badge names can resolve to URLs. If a host is unreachable the local preview can still show the icon.

When adding a badge, update the manifest and verify the corresponding [asset mapping](../src/Core/BadgeAsset.cs). Run the tests for both locales.
