# Project Natanz

**English** · [Türkçe](README.tr.md)

**An open-source player-assist bot for Silkroad Online (vSRO 1.188 / ExSRO) private servers** — C# .NET 8, WinForms, proxy based. MIT licensed.

Project Natanz sits as a local proxy between `sro_client.exe` and the game server, decodes the game protocol and automates potions, hunting, pickup, party commands, resurrection and smart enemy targeting. It never touches the client process.

## Download

Latest version: **v2.2.8** — [release page](https://github.com/halillcam/ProjectNatanz/releases/tag/v2.2.8) · [all releases](https://github.com/halillcam/ProjectNatanz/releases)

| Edition | Fresh install | Update an existing install |
|---|---|---|
| **Full** | [⬇ Full Setup](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_Full_Setup_v2.2.8.zip) | [⬇ Full Update](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_Full_Update_v2.2.8.zip) |
| **NoTS** (without Target Support) | [⬇ NoTS Setup](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_NoTS_Setup_v2.2.8.zip) | [⬇ NoTS Update](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_NoTS_Update_v2.2.8.zip) |

- **Full:** every feature, including the **Target Support** page (Smart Target Enemy key) and the **Target Bot** page (master-based targeting).
- **NoTS:** the same bot **without** Target Support and Target Bot: no targeting pages, no targeting hotkey, and the GM radar's "stop Target Support" option is hidden. Everything else (protection, attack, pickup, party CMD, Auto-Res, alerts, chat…) is identical.
- **Setup:** first-time install into `%LOCALAPPDATA%\ProjectNatanz` with a desktop shortcut.
- **Update:** finds your existing install and replaces only the program; your `settings.json` and `profiles\` are kept. You can switch between Full and NoTS with an Update package; settings stay the same.

Unzip the package and run the `.exe` inside. Run the program as administrator. From v2.2.6 on the bot checks for new releases itself, asks you, and updates in place.

## Disclaimer

- Use it only on **your own account** and on servers whose **administrator allows bot use**. Many servers forbid bots and ban for them.
- The software is provided "as is" (see [LICENSE](LICENSE)); you are responsible for how you use it.
- This project is not meant to bypass anti-cheat and contains no such feature. It does not inject code into the game client and does not patch client files. (The optional "Fake Game Console" only changes one UI line inside `Media.pk2` and can be reverted.)

## Features

| Page | What it does |
|---|---|
| Dashboard | HP/MP/Berserk, level, SP, gold, position + region name, kills, bot / client / in-game time |
| Connection | Auto-fills gateway/domain/port from `Media.pk2` when you pick the client, hosts / portproxy redirect, packet log, optional auto login after a crash or disconnect |
| Protection | HP/MP/Vigor potions picked from the real inventory, pills, delays with random jitter |
| Training & Attack | Area center + radius, continuous attack on every mob in the area (Party/Unique filters), skill/buff rotation, imbue, Berserk rules, recorded path back to the area |
| Unique | Searchable unique list, alarm on server announcement or when one is in view, unique attack with its own skills and imbue |
| Pickup | CH / EU weapon, armor and accessory groups (each with degree and SOS / SOM / SUN), tablets, stones, elixir, gold, item alarm, pickup with pet or character, town/bank/repair loop (experimental) |
| Party & CMD | Chat commands (trace/move/stop/sit/return), commander list |
| Auto-Res | Choose which party members this bot resurrects; walks into range and casts |
| Target Support | Smart Target Enemy key: picks the best enemy (opposing team, not protected, unbuffed, low HP) |
| Target Bot | Master based targeting (primary and backup master), hotkey |
| Chat | In-game chat with All / PM / Party / Global / Guild / Union / Notice / Unique filters and search |
| Sounds & Alerts | Player-attack alert, GM radar, death alert, built-in sounds you can replace, master volume |
| Extra | Fortress Heart / Unique auto-select, Fake Game Console |

Settings are saved automatically to `settings.json` and per character to `profiles/<character>.json`. The UI is available in Turkish, English and Arabic (RTL).

## How it works

```
sro_client.exe  ⇄  Project Natanz (local proxy 7001 / 16001)  ⇄  game server
```

The bot injects nothing into the client. It sits in the network path, decodes packets and adds its own when needed. `Media.pk2` (items, mobs, skills, names) is read from the client folder, read-only.

## Install and use

1. Download the latest build from [Releases](../../releases). **Setup** is a fresh install, **Update** upgrades an existing install (keeps your settings). **NoTS** packages are the Target Support-free edition.
2. Unzip, then run the `.exe` inside. Run the program **as administrator** (needed for the hosts redirect).
3. On the **Connection** page pick your `sro_client.exe`; gateway details are filled in automatically, fix them by hand if needed.
4. Press **Start Client**, log in, adjust the settings and press **Start Bot**.

Protection, Party CMD, Auto-Res, GM radar and Extra run whenever you are connected, independent of Start Bot.

## Build

Requirements: Windows and .NET SDK 8 (see `global.json`).

```powershell
dotnet build ProjectNatanz.sln
# Single-file publish:
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/publish
# Edition without Target Support:
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:Edition=NoTargetSupport -o dist/publish_nots
```

**Encrypted skill tables:** some servers encrypt their `skilldata_*enc.txt` files. The decryption key is derived from game data, so it is not in this repository. Put it at `src/ProjectNatanz.Core/Data/skilldata_enc.key` and it is embedded at build time; without it the bot still works, only skills that exist solely in those tables (for example some Res skills on ExSRO) are not recognized automatically.

## Code structure

- `src/ProjectNatanz.Core` — proxy, protocol parsing, game state, `Media.pk2` data, bot modules, settings (no UI dependency).
- `src/ProjectNatanz.App` — WinForms UI; one file per page (`Pages/`), custom-drawn controls (`Ui/`), texts in `Strings*.cs`.
- Details and rules: [docs/architecture.md](docs/architecture.md).

## Contributing

Bug reports and pull requests are welcome. Rules: keep behavior-neutral refactors in separate commits; `dotnet build` must finish with 0 warnings / 0 errors (warnings are errors); put texts in the `Strings` files, not in code. Contributions aimed at bypassing anti-cheat are not accepted.

## How it was built

This project was developed with the help of AI models — **Claude Opus 5.5** and **Gemini 4 Neon**. The architecture and all design decisions were designed entirely by **DeveloperNatanz**.

## License

[MIT](LICENSE) © 2026 DeveloperNatanz

Interface icons: [Tabler Icons](https://tabler.io/icons) (MIT) — see [docs/THIRD_PARTY.md](docs/THIRD_PARTY.md).
