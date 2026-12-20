# Cuphead three-player online

Version 0.9.1 for Windows x64, Cuphead GOG 1.3.4 and Unity 2017.4.9f1, with The Delicious Last Course.

Three players can connect by IP from separate computers. The host runs the game and saves progress. Each player can choose Cuphead, Mugman or Mercy. Character reservations prevent duplicate picks.

**[Download v0.9.1 ZIP](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Cuphead-3P-0.9.1-Copy-Paste.zip)** or **[download the RAR](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Cuphead-3P-0.9.1-Copy-Paste.rar)**

Choose one full Copy-Paste archive. Both include the same 48 files. Install v0.9.1 on every PC. The mod uses protocol 11.

[Installation](#download-and-install) · [Full guide](USER-GUIDE.txt) · [Changelog](CHANGELOG.md) · [Checks and limits](docs/RELEASE-0.9.1-CHECKS.md)

## 0.9.1 fixes pauses, guest departures and Mercy's movement

- **Dash toward cursor** in F10 makes an on-foot dash go left or right toward the pointer, even while running the other way. It starts off. If only mouse aim is on, a standing or locked dash follows your visible facing. Planes keep their usual controls.
- **Esc** freezes Mercy's idle along with the fight. Private pause menus use the game's paused audio mix. Every player who paused needs to close their menu to resume. Late arrivals start with the gameplay mix and the map music chosen by the host.
- **Keep playing after a disconnect.** Leave the optional disconnect hold off. After about 12 seconds without a packet, the missing guest leaves the fight. The host keeps playing and reserves the guest's place for up to 60 seconds. Rejoining during a pause waits for Resume.
- **Mercy** has a steadier folded-arm idle and smoother running, aiming, rolling, flying and walking. His ki scythe appears on ordinary on-foot parries. Whetstone still controls axe damage.
- **Pink projectile glow** in F11 saves immediately and works in solo play and after restarting. Apply only changes resolution, fullscreen and VSync.

| Mercy parries without Whetstone | F10 controls |
| --- | --- |
| ![Mercy with his ki scythe during a normal jump parry](docs/images/mercy-parry-0.9.1.png) | ![The new Dash toward cursor option enabled with mouse aim off](docs/images/cursor-dash-0.9.1.png) |

[Download the playtest gallery](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Playtest-0.9.1.html) to compare 17 captures, including the host and guest during the same pause. [Download Mercy in Motion](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Mercy-0.9.1-Animation-Viewer.zip) to inspect 120 clips and 18 sprite sheets. Extract the viewer ZIP separately and open Mercy-in-motion.html. Both extras are optional.

## Mercy's ki scythe and equipment card

Choose Mercy and press Jump again in the air. Equip **Whetstone** to add the game's axe damage. The pink blade and handle form a single arc of light. He folds his arms when idle and holds the scythe on the results screen. His animated equipment card keeps the normal power names. The artwork leaves damage, hitboxes and attack timing unchanged.

| Whetstone parry | Animated equipment card |
| --- | --- |
| ![Mercy spins with his ki scythe](docs/images/mercy-ki-0.9.0.png) | ![Mercy on his plum card with the original weapon name](docs/images/mercy-equip-0.9.0.png) |

### Playing with friends

- **Host options** — Open ONLINE CO-OP → HOST GAME → ROOM OPTIONS before hosting, or use F8 during a session. Add a temporary password, approve guests or lock the room and hide it from search. A returning player can reconnect with their existing session ticket. Use a trusted LAN or VPN. Room passwords do not encrypt game traffic.
- **Resuming** — The host can enable a 3–2–1 countdown and protection against disconnects separately. With both on, the fight waits for the missing player and the last private pause menu to close, then counts down. The host can continue early from F8.
- **Connection test** — Test a P2 or P3 address before joining. F8 shows 30 seconds of connection history. The host can choose a different sprite update rate for each guest. Leave Room selected if play is already smooth. Automatic adjustments and guest motion smoothing are opt-in.
- **Your screen** — F11 controls pink shots, entrance and revival effects, motion smoothing and optional results statistics. BOSS % reports each player's share of attributable boss damage. A dash means no boss damage could be attributed.

| Host access and pause controls | Connection quality by guest |
| --- | --- |
| ![Room options with masked password entry](docs/images/room-options-0.9.0.png) | ![P2 and P3 history and individual update rates](docs/images/link-history-0.9.0.png) |

[Testing the connection](docs/images/connection-test-0.9.0.png) · [The Root Pack results on P3](docs/images/boss-clear-0.9.0.png) · [Countdown on a guest screen](docs/images/countdown-0.9.0.png) · [Pink projectile glow](docs/images/mercy-shots-0.9.0.png)

Screenshots come from scripted local game sessions. In the Root Pack fight, the three players used invincibility and defeated the boss with normal weapon fire. Further down, older screenshots and menu labels describe earlier versions.

## 0.8.9 fixes online rooms, character selection and screen updates

- On the save screen, Left cycles backward and Right cycles forward. If the Mercy portrait file is locked, the selector can use his idle sprite.
- In the join menu you can type hostnames containing X and Z. Esc finishes editing, then backs through the menus.
- A reconnect reservation checks the previous address and player name. A friend can reconnect from a different UDP port. Changing the IP or name during the reservation can prevent a match.
- A returning guest keeps the last picture while the replacement camera and artwork load. If the host changes scenes during the outage, the guest loads the new scene.
- The host refreshes every visible sprite and graphic over 30 captures. Large public labels travel in order, and a late label keeps the current card position.
- A guest who moves from P3 to P2 keeps their character and gets the P2 health-bar position. The local arrow and nameplates leave room for the optional boss bar and connection display.

| P1 shopping while both guests browse | The difficulty screen on P2’s PC |
| --- | --- |
| ![The host can see Spread's price and description](docs/images/shop-host-0.8.9.png) | ![The guest can see Beppi's name and the difficulty options](docs/images/boss-card-guest-0.8.9.png) |

[Mercy in character selection](docs/images/mercy-selector-0.8.9.png) · [Three-player results](docs/images/team-results-0.8.9.png) · [Checks and limitations](docs/RELEASE-0.8.9-CHECKS.md)

These screenshots come from scripted local sessions. The scorecard test forced a win to check the player order and rescue counts, so its time reads 00:00.

## 0.8.8 introduces Mercy

Rose is now **Mercy**. Select him with Left or Right in the save menu or choose Mercy in F8. His plum equipment card, selector and results now share the new name. Existing picks, weapons, controls and animation timing carry over.

![Mercy equipment card on the map](docs/images/mercy-card-0.8.8.png)

### Connection and save fixes

- The host keeps the lobby open after an incompatible join. If someone times out, their character stays reserved for the 60-second reconnect window.
- A connected guest whose controller drops on the map can rejoin without changing islands.
- Delayed updates can no longer bring back removed sprites and menu items. The local arrow follows the ghost during the rescue window.
- Save backups keep rapid changes separate. Cleanup skips unrelated folders, links and folders containing other file types.

Use the matching artwork and plugin together. [Checks and limitations](docs/RELEASE-0.8.8-CHECKS.md).

## 0.8.7 online play and visibility

Version 0.8.7 used protocol 10. Install 0.9.1 on every PC for the current protocol. [Installation](#download-and-install) · [Full guide](USER-GUIDE.txt)

- **F11 → Show teammates after my ghost leaves** starts on. While a parry is still possible, teammate opacity stays at your chosen value. Once the game considers your ghost above the play area, surviving teammates become fully visible on your screen. Your opacity returns when you rejoin the fight. Projectiles keep their separate settings.
- F11 also has optional teammate names, ping and missed checks, team results after a win, and boss bar layout controls. Each player chooses their own settings.
- **F8 → Harder 3P bosses → Custom 3P health multiplier** lets the host choose 200% to 600% of solo effective HP. It only affects fights with three players. Death and revival scaling remains a separate switch.
- The online Join menu and F8 let guests reconnect to their last successful UDP room. Choose **Clear shortcut** in F8 to remove the saved reconnect target. Join packets are separated from the first game updates, stale requests release vacant slots, and incoming packet bursts are split across frames.
- [Verification and limits](docs/RELEASE-0.8.7-CHECKS.md)

### What P2 sees at zero teammate opacity

| The ghost can still be parried | The ghost has left the play area |
| --- | --- |
| ![P2 sees their own ghost while teammates stay hidden](docs/images/ghost-0.8.8.png) | ![Mercy and Mugman become visible while their shots stay hidden](docs/images/spectating-0.8.8.png) |

### Settings and victory

| F11 display settings | Optional team results |
| --- | --- |
| ![Local visibility, names and boss bar controls](docs/images/display-0.8.8.png) | ![All three characters and their individual results](docs/images/team-results-0.8.8.png) |

These are in-game captures from a scripted local session. The connection warning in the first screenshot followed a simulated 4.5-second outage. The results test loaded the scorecard directly, so the timer reads 00:00.

## 0.8.6 party controls and boss fights

- The host can use **Pause → Manage Players** or **F8** to remove one guest. Removing P2 promotes P3 while keeping that guest connected. A new friend can join the open P3 seat.
- **Options → Controls** shows only your character online. Offline it shows up to three local profiles.
- **F8 → Harder 3P bosses** applies the solo-to-duo effective health increase a second time. On the default preset this gives 3× instead of 2.8×. **Scale down on death and back up on revive** follows the living count. Both switches start off.
- **F11 → Show boss HP bar** adds a local numeric display and phase marker. Each PC chooses independently. [Test notes](docs/RELEASE-0.8.6-CHECKS.md)

<details>
<summary>Host controls in the native pause menu</summary>

![Manage Players with separate P2 and P3 controls](docs/images/manage-players-0.8.7.png)

</details>

## 0.8.5 character animation fixes

Mercy keeps a steadier size when running, jumping and parrying. Ground and plane revives use his own poses, and he appears on the results screen with his own label. Update the plugin and the RoseFrames folder on each PC. [Verification and limits](docs/RELEASE-0.8.5-CHECKS.md)

## 0.8.4 independent in-game menus

Open your equipment card on the map or interact with Porkrind at the shop. Each PC shows its own Cuphead menu. Friends can walk, shop or equip at the same time. The host checks and saves each purchase and loadout for the player who requested it.

P3 keeps the chosen character’s colors without the green player tint.

Esc goes back inside a menu. Pausing stops the party, and each player can open Options privately. Play resumes when the last player continues.

[Menu checks and limitations](docs/RELEASE-0.8.4-CHECKS.md)

## 0.8.3 room search and controls

- The host chooses **Online Co-op > Host Game** and leaves **List on LAN / Radmin** enabled. Match the five-character code on the save screen or in F8 with **Join Game > Find Sessions**. Select the room line to cycle through matches, then pick an available seat. Manual IP and Steam options remain available.
- Search is local to the network and uses UDP 27959. Other people on the network can see listed rooms. The code identifies the room and provides no authentication. Turn off listing for direct IP only. If a VPN blocks discovery broadcasts, paste the host's VPN address in the IP join page.
- After jumping, the local arrow tracks the floor below you. In a plane the arrow follows your aircraft in both directions.

- **Esc** opens a separate game menu on each PC. The game stays paused until everyone closes their menus. Only the host controls retry and shared exits. It backs out of open cards and menus. **F8** stays the lobby, **F10** opens your controls and **F11** opens your display settings.
- Turn on **Aim weapons at cursor** in F10. On foot, shoot or hold Lock to use eight-way aim. You keep facing forward while running. Stop or lock to shoot behind you. Planes keep native weapons and have no reticle.
- **F10 or F11** adjusts the crosshair from 16 to 120 pixels. **F11** adjusts the outlined gold arrow and player badge from 24 to 120 pixels. The defaults are 44 and 52 pixels respectively.
- All three seats show the selected character's card. Mercy keeps the plum artwork. Weapons, supers and charms use the game's names.

[Build checks and test coverage](docs/RELEASE-0.8.3-CHECKS.md)

## 0.8.1 reliability update

A connection-generation marker keeps stale input out of fresh connections. The handshake preserves the first valid reconnect request. Returning P2/P3 state resets independently and stale-input release uses each peer's clock.

F8 shows per-peer bandwidth and offers separate P2/P3 address copying. P3 invites use `p3://host:actual-port`; plain/base-port joining remains supported. F9 or the F8 Export button saves a bounded local diagnostics report under `BepInEx/CupheadOnline/Diagnostics`. Address/path/credential patterns are redacted; player names and other log content can remain. Nothing uploads automatically. Update checks now target this repository.

`Build.ps1` runs HookCheck before packaging. Portable protocol and actual-session source tests run without game binaries; [GitHub Actions passed](https://github.com/MoHazemZ/cuphead-three-player-online/actions/runs/48183219440) for the v0.8.1 source. Real internet play remains unverified.

See [v0.8.1 verification results](docs/RELEASE-0.8.1-CHECKS.md) for exact-artifact checks, runtime coverage, and remaining test limits.

## Retained from 0.8.0

The host can navigate difficulty and Esc/Back on cards opened by any seat. Ready validation runs before the native card enters Loading, preserving its start callback when blocked. F8 adds the host-only **Require everyone Ready before starting** setting, off by default. With it off, the host starts directly once all connected seats have a character; guests retain navigation/Back. With it on, every connected player must Ready.

Guest boss/level titles resolve runtime atlas clones correctly. Native equipment overflow text with zero-size rectangles is mirrored too. Mercy has a full custom printed front-card illustration replacing the stock Cuphead artwork, plus a themed power-selection back. Version 0.8.4 restores the game's own item names and descriptions for every character.

Scene capture uses reusable per-scene discovery lists, preserving same-capture dynamic spawns and instance ordering. Parent alpha and camera classification reuse per-capture results. Client UI skips stable layout/clipping updates and groups dirty-canvas sorting; UDP receive reuses its endpoint placeholder with independent peer ownership. See the [release checks](docs/RELEASE-0.8.0-CHECKS.md) for measured scope and limits.

## Retained from 0.7.9

Reduces float/text/packet allocations, reuses input/camera writers and local visibility lists, and caches fixed reflection metadata. Per-connection snapshot storage preserves queued payload copies; reliable ACK/retransmit storage stays separate. Protocol 7, send cadence, dynamic renderer discovery and periodic recovery refreshes are retained. The full copy-paste package preserves all existing artwork and DLC compatibility files. See [performance measurements and test limits](docs/PERFORMANCE.md).

## Retained from 0.7.8

Esc now backs out of native ONLINE CO-OP/Join-P2/P3 pages and save selection, including guest input. It opens the native pause menu on the root world map and acts as Back in equipment, shop and map dialogs. An open F8 lobby or private settings page closes first and consumes the key until release. F10/F11 remain private settings shortcuts. Equipment ownership now checks its independent active state, and guests distinguish a root map from an open native page. All PCs should update together.

## Retained from 0.7.7

F11 / F8 > My display adds local hide/fade settings for teammates and friends' bullets, each with a 0-100% numeric field and slider. Own character/shots and enemies remain visible. The default revive exception shows teammates' ghosts at native opacity; living characters return to the selected visibility after reviving. Each PC saves its own preferences. Protocol 7 carries shot ownership/revive metadata, so all peers should install the same release together.

[Current display options](docs/images/display-0.8.8.png)

## Retained from 0.7.6

Version 0.7.6 repairs missed UDP snapshot fields on continuously changing sprites/UI and material-property refresh scheduling at lower update rates. F8 adds host update-frequency controls (every 1/2/3 frames), latest ping, reliable backlog and separate P3 connection details. These help inspect lag and reduce upload use; real internet reliability is not asserted.

## Retained from 0.7.5

Version 0.7.5 adds an ONLINE CO-OP title-menu entry with native Host 2/3 Players, Join P2/P3, clipboard/IP entry and Back navigation. The F8 lobby and private settings use a paper-style theme. The original animated health sprites and full-size three-player HUD replace the inherited plain health boxes and eight-player spacing.

![Native online menu](docs/images/native-online-menu-0.7.5.png)

[Current three-player HUD](docs/images/three-player-0.8.8.png)

## Download and install

Choose the [v0.9.1 ZIP](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Cuphead-3P-0.9.1-Copy-Paste.zip) or [RAR](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/Cuphead-3P-0.9.1-Copy-Paste.rar). Back up your game folder and saves before merging. The automatic source archives are for developers. [SHA-256 checksums](https://github.com/MoHazemZ/cuphead-three-player-online/releases/download/v0.9.1/SHA256SUMS-0.9.1.txt) cover both downloads and the optional extras.

1. Close Cuphead.
2. Extract the archive into the folder containing Cuphead.exe. Allow folders to merge and matching files to be replaced.
3. Launch that copy of Cuphead.exe. Everyone playing together should install the same release.
4. Press F8 to host or join, choose your character, and optionally enable Require everyone Ready. F10 opens controls and F11 opens display settings.

Copy-Paste includes the loader, multiplayer assembly, matching resources, GOG compatibility plugin, online mod, Mercy art, licenses and user guide. Keep your own installation, DLC and saves. Use the same release on all three PCs.

## Features

- Three-player limit, automatic guest joining on the map, and F8 character selection with unique picks and Ready states.
- F8 host-address copying and address pasting.
- Native ONLINE CO-OP title menu, Host 2/3 Players and Join P2/P3 with editable/pasted addresses.
- Original animated health sprites and full-size three-player HUD positioning.
- F10 keyboard and mouse bindings, cursor aiming and alternate keys.
- F11 local display settings, independent teammate/friend-shot opacity (typed 0-100% and sliders), hide toggles, a revival-visibility exception, and a local-player arrow. Your own shots and enemy attacks remain visible.
- Native level and world-map pause, contextual Back and private F10/F11 settings.
- Periodic sprite/UI/material refresh after packet loss; F8 host update-frequency controls, latest/smoothed RTT and P3/backlog statistics.
- A 60-second automatic reconnect window preserves the character and Ready state for a dropped seat.
- Esc/Back routing for shop and equipment, configurable Unequip, readable host shop descriptions and guest text/icons.
- World-space text replication and friendly-projectile collision filtering.
- Custom ground, map, plane and DLC event artwork, including the rose energy scythe.
- 1,273 custom drawings and 1,268 alternate sprite bindings across 13 pages.

Read [USER-GUIDE.txt](USER-GUIDE.txt) for installation, ports, controls, character trading and troubleshooting, and [CHANGELOG.md](CHANGELOG.md) for the v0.7.4–v0.9.1 history. All PCs should install v0.9.1. The network protocol is 11.

## Build on Windows

Install .NET SDK 8 or newer. Use a local game folder that already has the compatible multiplayer assembly and BepInEx 5 from a compatible copy-paste installation.

The mod calls the multiplayer assembly's Cuphead8Mod and PlayerThree APIs. Those APIs are required at build time and runtime. A stock Assembly-CSharp.dll does not supply them. Your local GOG copy also supplies the Galaxy, Rewired, Steamworks.NET and Unity references.

Run PowerShell from this repository.

```powershell
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
```

The script compiles CupheadOnline3P.dll and CupheadGogCompat.dll, then creates dist/Cuphead-3P-0.9.1-Plugin-Update.zip. Extract that update into an existing compatible installation. The script reads dependencies from the selected game folder and writes its outputs under this repository's dist directory.

The SDK-style CupheadOnline.csproj is also available for development of the online plugin.

```powershell
dotnet build .\CupheadOnline.csproj -c Release -p:GameManaged='D:\Games\Cuphead-3P\Cuphead_Data\Managed'
```

## Project layout

- src contains the online plugin, character selector, input routing and rendering synchronization.
- compat contains the GOG compatibility plugin source.
- assets/CupheadOnline3P contains the custom portrait, texture pages and frame registration tables.
- scripts/Build.ps1 compiles both plugins, validates hooks and packages an update.
- tests/Backups checks save rotation against temporary files on Windows.
- tests/Protocol and tests/Session link production network sources for game-free correctness checks.
- .github/workflows/protocol-checks.yml runs the protocol, session and save backup suites in CI.
- tools/HookCheck checks named game hooks for the SDK-style build.

## Verification

See the [0.9.1 test report](docs/RELEASE-0.9.1-CHECKS.md) for the current build.

### Earlier releases

v0.8.0 is the release version of the tested 0.7.10 candidate plus the plum card. The only production source change for this promotion is the version constant. Earlier runtime evidence below remains labeled with the candidate version.

Local v0.7.10 compiled and passed actual native boss-card tests, optional Ready/host-start gating, all-seat Rose card and guest artwork/text checks, and capture/layout lifecycle regressions. The gameplay suite covers aiming, projectile ownership/visibility, revival, map/equipment/shop Back, plane and DLC scenes. Simulated UDP loss/jitter and a 15-second P2 blackout/reconnect passed while P3 stayed connected. RAR/ZIP have identical 44-file payloads: updated online DLL and README plus the new Rose card PNG. Real internet remains unverified. [Machine-readable coverage and limits](docs/measurements/performance-0.7.10.json).

![Current plum Mercy equipment-card artwork](assets/CupheadOnline3P/rose-equipment-front.png)

Earlier runtime checks used the orange palette; the later plum recolor preserves texture dimensions and changes only the PNG in the full package.

v0.7.9 compiled and passed exact-source codec/queue tests, actual-game Mono operation benchmarks, scripted three-player menu/gameplay/visibility/revival/DLC checks, and fresh protocol-7 simulated loss/reconnect checks. The full RAR/ZIP have identical 43-file payloads; only the online plugin and README changed from v0.7.8. Whole-game frame timings were mixed; no general FPS gain is established. [Measurements and coverage](docs/PERFORMANCE.md).

All v0.7.5-v0.7.8 plugins compiled. Local three-instance checks covered native menus/original HUD, protocol-6 simulated loss/reconnect recovery, independent visibility with death/revival/plane/DLC rendering, and scripted Esc routing. Real Escape was observed in the v0.7.8 host Join P2 lobby; physical guest/map/equipment coverage remains unverified. Full RAR/ZIP payloads were independently tested, extracted and compared; SHA-256 checksums are attached to the release.

For current coverage and the separate-PC test plan, see the [0.9.1 verification report](docs/RELEASE-0.9.1-CHECKS.md). The [0.7.8 checklist](docs/testing/Friend-Test-Checklist.md) describes older menus and protocol 7. The update checker uses this repository's latest GitHub release.

## Credits and licensing

Based on nikrabaev's Online Co-op for Cuphead. The original MIT license and third-party notices are retained. [Upstream project](https://github.com/nikrabaev/cuphead-online-coop)

The custom artwork uses the character reference supplied for this project and AI-assisted sprite drawings. Cuphead, Sonic and Dragon Ball characters and trademarks belong to their respective owners.

Native menu Text cloning and virtual-entry navigation adapted from [Xillo23/CupheadOnlineCoop](https://github.com/Xillo23/CupheadOnlineCoop), MIT. The license is retained under licenses/Xillo23-CupheadOnlineCoop-MIT.txt. This project keeps its existing three-player networking.
