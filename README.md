# Cuphead three-player online

Version 0.7.3 for Windows x64, Cuphead GOG 1.3.4 and Unity 2017.4.9f1, with The Delicious Last Course.

Three players can connect by IP from separate computers. The host runs the game and saves progress. Each player can choose Cuphead, Mugman or the custom rose-haired character. Character reservations prevent duplicate picks.

## Download and install

Download the copy-paste package from the v0.7.3 release. Sign in to a GitHub account with access to this private repository. [Open the release](https://github.com/MoHazemZ/cuphead-three-player-online/releases/tag/v0.7.3)

- [Copy-paste RAR](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.3/Cuphead-3P-0.7.3-Copy-Paste.rar)
- [Copy-paste ZIP](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.3/Cuphead-3P-0.7.3-Copy-Paste.zip)
- [SHA-256 checksums](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.7.3/SHA256SUMS.txt)

1. Close Cuphead.
2. Extract the archive into the folder containing Cuphead.exe. Allow folders to merge and matching files to be replaced.
3. Launch that copy of Cuphead.exe. Everyone playing together should install the same release.
4. Press F8 to host or join and choose your character. F10 opens controls and F11 opens display settings.

The archive includes the mod plugins, loader files, custom sprite textures, GOG compatibility files and a full README. Use it with Windows x64 GOG Cuphead 1.3.4 and your installed DLC.

## Features

- F8 online menu with host address copying, address pasting and player selection.
- F10 keyboard and mouse bindings, cursor aiming and alternate keys.
- F11 local display settings.
- Private pause menus with shared gameplay pause.
- Reconnection with character retention when the character is available.
- Custom ground, map, plane and DLC event artwork, including the rose energy scythe.
- 1,273 custom drawings and 1,181 alternate sprite bindings.

Read USER-GUIDE.txt for installation, ports, controls, character trading and troubleshooting.

## Build on Windows

Install a .NET SDK with the C# compiler. Use a local game folder that already has the compatible multiplayer assembly and BepInEx 5 from the 0.7.3 copy-paste installation.

The mod calls the multiplayer assembly's Cuphead8Mod and PlayerThree APIs. Those APIs are required at build time and runtime. A stock Assembly-CSharp.dll does not supply them. Your local GOG copy also supplies the Galaxy, Rewired, Steamworks.NET and Unity references.

Run PowerShell from this repository.

```powershell
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
```

The script compiles CupheadOnline3P.dll and CupheadGogCompat.dll, then creates dist/Cuphead-3P-0.7.3-Plugin-Update.zip. Extract that update into an existing compatible installation. The script reads dependencies from the selected game folder and writes its outputs under this repository's dist directory.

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

Version 0.7.3 compiled and passed local tests using three separate game instances. Checks covered character reservations and trading, reconnect character retention, malformed input handling, stale input release, private pause menus, mouse-directed ground and plane shots, and the DLC Chalice tutorial. All 2,454 custom sprite bindings loaded.

Internet play between separate households and Steam invite flows were untested in this session. The inherited update checker currently queries the upstream project's releases.

## Credits and licensing

Based on nikrabaev's Online Co-op for Cuphead. The original MIT license and third-party notices are retained. [Upstream project](https://github.com/nikrabaev/cuphead-online-coop)

The custom artwork uses the character reference supplied for this project and AI-assisted sprite drawings. Cuphead, Sonic and Dragon Ball characters and trademarks belong to their respective owners.

