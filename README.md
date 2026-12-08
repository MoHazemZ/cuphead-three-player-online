# Cuphead three-player online

Version 0.7.4 for Windows x64, Cuphead GOG 1.3.4 and Unity 2017.4.9f1, with The Delicious Last Course.

Three players can connect by IP from separate computers. The host runs the game and saves progress. Each player can choose Cuphead, Mugman or the custom rose-haired character. Character reservations prevent duplicate picks.

Version 0.7.4 adds Ready states, automatic map joining, three-seat limits, Esc/Back routing, clearer guest text and icons, local-player arrows, teammate fading, and improved cursor aiming.

![Three-player gameplay with local-player marker and faded teammates](docs/images/three-player-0.7.4.png)

## Download and install

Download the complete copy-paste package from the v0.7.4 release. [Open the release](https://github.com/MoHazemZ/cuphead-three-player-online/releases/tag/v0.7.4)

- [Copy-paste RAR](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.4/Cuphead-3P-0.7.4-Copy-Paste.rar)
- [Copy-paste ZIP](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.4/Cuphead-3P-0.7.4-Copy-Paste.zip)
- [SHA-256 checksums](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.4/SHA256SUMS-0.7.4.txt)

1. Close Cuphead.
2. Extract the archive into the folder containing Cuphead.exe. Allow folders to merge and matching files to be replaced.
3. Launch that copy of Cuphead.exe. Everyone playing together should install the same release.
4. Press F8 to host or join, choose your character, and press I'm Ready. F10 opens controls and F11 opens display settings.

The archive includes the mod plugins, loader files, custom sprite textures, GOG compatibility files and a full README. Use it with Windows x64 GOG Cuphead 1.3.4 and your installed DLC.

## Features

- Three-player limit, automatic guest joining on the map, and F8 character selection with unique picks and Ready states.
- F8 host-address copying and address pasting.
- F10 keyboard and mouse bindings, cursor aiming and alternate keys.
- F11 local display settings, teammate opacity (40% by default), and a local-player arrow.
- Private pause menus with shared gameplay pause.
- Reconnection with character and Ready-state retention when the character is available.
- Esc/Back routing for shop and equipment, configurable Unequip, readable host shop descriptions and guest text/icons.
- World-space text replication and friendly-projectile collision filtering.
- Custom ground, map, plane and DLC event artwork, including the rose energy scythe.
- 1,273 custom drawings and 1,181 alternate sprite bindings.

Read USER-GUIDE.txt for installation, ports, controls, character trading and troubleshooting.

## Build on Windows

Install a .NET SDK with the C# compiler. Use a local game folder that already has the compatible multiplayer assembly and BepInEx 5 from a compatible copy-paste installation.

The mod calls the multiplayer assembly's Cuphead8Mod and PlayerThree APIs. Those APIs are required at build time and runtime. A stock Assembly-CSharp.dll does not supply them. Your local GOG copy also supplies the Galaxy, Rewired, Steamworks.NET and Unity references.

Run PowerShell from this repository.

```powershell
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
```

The script compiles CupheadOnline3P.dll and CupheadGogCompat.dll, then creates dist/Cuphead-3P-0.7.4-Plugin-Update.zip. Extract that update into an existing compatible installation. The script reads dependencies from the selected game folder and writes its outputs under this repository's dist directory.

The SDK-style CupheadOnline.csproj is also available for development of the online plugin.

```powershell
dotnet build .\CupheadOnline.csproj -c Release -p:GameManaged='D:\Games\Cuphead-3P\Cuphead_Data\Managed'
```

## Project layout

- src contains the online plugin, character selector, input routing and rendering synchronization.
- compat contains the GOG compatibility plugin source.
- assets/CupheadOnline3P contains the custom portrait, texture pages and frame registration tables.
- scripts/Build.ps1 compiles both plugins and packages an update.
- tools/HookCheck checks named game hooks for the SDK-style build.

## Verification

Version 0.7.4 compiled and passed checks using three separate local game instances. Checks covered Ready states, reconnect retention, automatic map joining (including P3 before P2), shop/equipment Esc behavior, readable host/guest text and icons, local-player arrows and teammate fading, P2 projectile travel and aiming, plane aiming, and the DLC Chalice tutorial. The RAR and ZIP were independently extracted and compared.

Real internet play, a full boss/weapon/DLC playthrough, dedicated death/game-over retries, and a manual cursor/focus interaction test were not run. The inherited update checker currently queries the upstream project's releases.

## Credits and licensing

Based on nikrabaev's Online Co-op for Cuphead. The original MIT license and third-party notices are retained. [Upstream project](https://github.com/nikrabaev/cuphead-online-coop)

The custom artwork uses the character reference supplied for this project and AI-assisted sprite drawings. Cuphead, Sonic and Dragon Ball characters and trademarks belong to their respective owners.
