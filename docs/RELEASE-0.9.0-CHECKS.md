# Cuphead 3P 0.9.0 verification

This local build uses protocol 11. The source changes start from v0.8.9 at `fa575e7d626da3b84598910d7d0500f16f0b20e0`. Tests ran in isolated copies of the game on one Windows PC. The host and guests ran as separate processes with their own copies of save data. No real VPN quality or Internet performance can be inferred from these results.

## Install and roll back

Back up the game and saves, close Cuphead, and extract **one** complete Copy-Paste archive beside `Cuphead.exe`. Use 0.9.0 on every PC. The ZIP and RAR each have 48 files. They include the multiplayer assembly, both plugins, the artwork and the player guide. They exclude the game executable, personal configuration, save data and test helpers. The game and DLC must already be installed.

To undo the change, close Cuphead and restore the game folder you backed up. Keep your current saves separate. Copying an earlier plugin over this version can leave mismatched assets or a different protocol in place.

## Build identity

| Component | Tested value |
| --- | --- |
| Game | GOG Cuphead 1.3.4, Windows x64, The Delicious Last Course installed |
| Runtime | Unity 2017.4.9f1, BepInEx 5.4.23.5, C# 7.3 targeting the game's managed runtime |
| Development tools | .NET SDK 10.0.402, PowerShell 7, Python 3.12.10, Pillow 13.0.0 |
| Cuphead.exe SHA-256 | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Multiplayer Assembly-CSharp.dll SHA-256 | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| CupheadOnline3P.dll SHA-256 | `23407bf238904a5893e5b2801d0a00b58961e73dcf9a150fd32285fd0e4673a2` |
| Copy-Paste ZIP SHA-256 | `a99bc92431fd9b6130042667accbf9e1bc019523ad7361d543e8cd948f960ea8` |
| Copy-Paste RAR SHA-256 | `5e3b14f1992f626a9da4432f7e2faaf79eb1a267d08c14ea659a0b7755ac7d4c` |

## Checks anyone with the source can run

The [test guide](../tests/README.md) lists prerequisites. From the repository root, run these commands in PowerShell. Set the game directory to a working 0.9.0 multiplayer installation for the last four steps.

```powershell
dotnet run --project tests/Protocol -c Release
dotnet run --project tests/Session -c Release
dotnet run --project tests/Backups -c Release
python tests/RoseFrames/check.py
python tests/Extra-checks-0.8.9/route89.py
$env:CUPHEAD_GAME_DIR = Read-Host 'Path to the folder containing Cuphead.exe'
pwsh -NoProfile -File scripts/Build.ps1 -GameDirectory $env:CUPHEAD_GAME_DIR
pwsh -NoProfile -File tests/HookCheck/VerifyFailure.ps1 -GameDirectory $env:CUPHEAD_GAME_DIR
python tests/Extra-checks-0.8.9/lookup89.py
```

| Check | Result |
| --- | --- |
| Build | Both plugins compiled. The checker resolved 84 Harmony targets and 89 named game members. A separate metadata test examined the 13 sites with runtime types and passed 36 checks including 29 weapon and super types. The negative fixture rejected all three deliberately broken references. |
| Network protocol | Passed 100,016 float cases, 13 string cases and 229 packet messages. |
| Session | Passed 276 assertions covering handshakes, password and approval flows, room locks, reserved seats, disconnects, pause timing, history and separate update rates. |
| UDP | Passed 73 localhost checks including 12 promotions, 24 dropped seat-order packets, 12 dropped welcomes and four guest returns. |
| Save backups | Passed isolated rotation, deduplication, locked saves, multi-block comparisons, empty files and file type filtering. |
| Sprite sheets | Verified 1,273 existing entries on 13 pages, 1,268 aliases and 32 new cels across four additional sheets. Every ki attack cel had visible pink pixels. |
| Packaging | Tested and extracted both formats, compared the full file lists and matched each file's SHA-256. The plugin files also matched the three game copies. |

## What ran in Cuphead

The following checks used scripted input, test saves and scene controls. Several scenarios force a death, a revive or a results screen. The zero times and grades in those captures are for layout testing. The scripts used to control these game instances are local development tools and are excluded from player packages.

- **Clean install.** Launched the ZIP in a separate game directory without BepInEx or an existing player configuration. The runtime reported the DLC installed and no failed hooks. Verified the native title menu, Room Options, Esc in the P2 join flow, 16 default settings and the absence of the test path and loopback address from the local diagnostic export.
- **Mercy.** Equipped Whetstone and sent Jump twice during a boss fight. At normal game speed the host logged each of the eight native parry frames resolving to its corresponding Mercy cel in order. The first and last logged frames were 0.2363 seconds apart. Slow playback was used separately for the [scythe screenshot](images/mercy-ki-0.9.0.png). The [equipment card](images/mercy-equip-0.9.0.png) retained the name Lobber. The two-player results showed a dash when no boss damage could be attributed.
- **Mercy on guest controllers.** In separate two- and three-player runs, P2 and P3 selected Mercy, opened the corresponding equipment card and triggered the native Whetstone move. Each participating game process logged all eight different attack cels during the normal-speed swing. The death, revival and victory sequences were also observed on the host and guests. When only the Mercy guest fired, every results panel credited that guest with 100% of the boss damage.
- **Visibility.** P1, P2 and P3 saw Mercy's optional pink shots. Hiding teammates' shots on one guest removed that glow. Disabling the glow on the other guest left the host's setting alone. A scripted death and parry exercised the revival animation. The three [results panels](images/team-results-0.9.0.png) agreed on the assigned characters and the 34%, 33%, 33% split. Boss share uses attributed timeline damage. The main damage column can also include other enemies.
- **Three-player boss clear.** Mercy fired Lobber, Cuphead fired Chaser and Mugman fired Peashooter against The Root Pack. Scripted controls set the aim and starting positions, with invincibility enabled. The three players depleted the boss's 3,458 HP through normal attacks, and the game advanced to the [results screen on P3](images/boss-clear-0.9.0.png) on its own. All three screens credited 26%, 28% and 46% respectively. Those values matched the recorded boss damage within one percentage point for each player.
- **Private rooms and pauses.** Both guests entered with a temporary password and host approval. Releasing one of two pause menus kept the game paused. Reopening a menu during the countdown interrupted it. Closing the last one started a fresh countdown. A short P2 outage paused the fight with protection on. P3 timed out, returned to a locked room and kept the selected character. All three picks survived.
- **Discovery and testing.** With LAN discovery redirected to loopback, a room appeared and expired when the host stopped listing it. A locked room left search and did not answer a [connection test](images/connection-test-0.9.0.png). Unlocked P2 and P3 ports returned ten replies each without occupying a seat. Both then joined the same running map.
- **Separate links.** The host used different sprite update intervals for P2 and P3. The history panel displayed separate values. Sixteen controlled client checks exercised movement smoothing. Only eligible teammate body updates eased. Local sprites, unowned objects, projectiles, ghosts, large jumps, fresh spawns and disabled smoothing updated immediately. The test does not measure a frame-rate gain.
- **Connection recovery.** A local UDP relay added 20–60 ms one-way delay, occasional 230 ms spikes and 3% random loss. It also discarded the first Welcome and briefly suppressed selected packets during a reconnect. Of 29,156 datagrams, 948 were dropped and 266 received the extra delay. Two returns to the same map retained the old view until the new one was ready. A third return loaded the boss that the host had entered while the guest was offline. A separate forced stale-load check simulated an exhausted scene-request limit and returned the guest to the title screen.
- **Level and character selection.** The host changed Beppi's difficulty and used Esc to return to the map when each player opened the card. With Ready disabled the host could start, and with Ready enabled the group started after three confirmations. An incomplete pick or an early confirmation left the card usable. Typing X and Z in a hostname, returning through four menu steps, cycling characters both ways and leaving character selection also passed.
- **DLC map and shop.** P1 chose Mugman, P2 chose Mercy and P3 chose Cuphead. All three entered Inkwell Isle Four and opened the correct cards at the same time. Esc closed each card. The [P2 card](images/dlc-mercy-0.9.0.png) showed Chaser. The [host shop](images/dlc-shop-0.9.0.png) showed Crackshot's description with both guests browsing. In the purchase run P1 bought Crackshot for four coins and P3 bought Heart Ring for three. Coin balances went from 5/5/3 to 1/5/3 to 1/5/0. P3's next purchase failed for insufficient coins. P3 returned to the map while P1 and P2 continued shopping. All three picks were intact at the end.
- **DLC reconnect.** With the room locked, a 15-second simulated interruption put P2 into reconnect mode. The host started loading Glumstone the Giant during the interruption. P2 rejoined as Mercy with the same weapons and Whetstone. Both games showed all eight scythe frames after reconnection. P2 paused and resumed the fight and both players returned to play after the countdown.
- **Input.** Scripted mouse positions covered eight directions in each of the three seats. The marker followed the ground during a jump and followed the aircraft in flight. Mouse direction was disabled for planes. The marker checks used sizes 24, 52 and 120.

During development, two additional three-process scenarios tested P3 moving into P2's seat, six guest returns, private menu state, custom boss scaling, defeat, revival and shared results. In the visibility trial each player saw their own body and shots at full opacity. The three players independently used 40%, 23% and 67% opacity for teammates and hid teammate shots.

## Frame rate and engine warnings

The [local test results](measurements/game-checks-0.9.0.json) cover 13 passing scripted scenarios, 31 game logs and 214 screenshots. The log checks found no exceptions, failed sync ticks or Mercy artwork fallback messages in those runs. Unity still reported temporary allocations older than four frames. It also logged five missing-script messages per game startup, including three that named the Rewired Input Manager. The [0.8.9 comparison](RELEASE-0.8.9-CHECKS.md#frame-rate-and-unity-warnings) recorded the same kinds of messages. These tests do not identify every missing script or establish whether a memory leak exists.

A separate two-player run measured Unity's `JobTempAlloc` messages during the Glumstone fight. Both hidden windows ran at 960 by 600 on the same PC with VSync off and no simulated network loss. The test requested 60 FPS, removed that limit, then requested 60 FPS again. Each period lasted 45 seconds and the first five seconds of each were excluded. Both players stayed connected throughout the samples.

| Screen | First 60 FPS target | Uncapped | Second 60 FPS target |
| --- | --- | --- | --- |
| Host | 60.31 FPS, 0 messages | 180.62 FPS, 2,223 messages | 60.29 FPS, 0 messages |
| P2 | 60.32 FPS, 0 messages | 351.12 FPS, 5,085 messages | 60.36 FPS, 0 messages |

The warnings were much less frequent with the 60 FPS target. These are one machine's results. The test did not change the game's frame rate defaults. If an uncapped session stutters, compare a 60 FPS limit on the affected PC before changing network settings.

## Artwork preview

The separate sprite pack contains the four new source sheets, a frame index with top-left rectangles and pivot positions, artwork prompts and an offline viewer. The viewer shows the raw frame artwork. In-game effects also use runtime fading and the portrait uses a soft edge. The attack uses an approximate 30 fps preview at full speed. The game still uses its own Whetstone animation clock.

The viewer was launched in a local browser. A scripted check selected every frame, verified nonempty output and exercised the play, step and background controls. Desktop and 320- and 390-pixel-wide layouts were inspected.

## Checks for separate PCs

1. Start at the normal room rate on a trusted LAN or Radmin. Test each advertised seat with the actual host address. Check that the connection test leaves both seats open. Try a wrong password and a declined request, then approve the intended guest.
2. Start a ground boss. Check Whetstone, the original weapon names and native controls with Mercy in each seat. Pay attention to aim while running, controller input, plane movement and visibility near the edges of the screen.
3. Enable countdown and disconnect protection. Pause on two PCs, close one menu, then close the other. Pause again during the count. Interrupt one guest's network briefly and check that a normal exit does not trigger the protection hold.
4. With copies of your saves, try a host scene change during an outage, including a DLC transition. Restore the connection within 60 seconds. Verify the new scene, character, equipment, pause state and controls.
5. On a longer session, compare F8 history and F9 reports with the normal and optional per-guest rates. Check that stable connections still play smoothly. Room access controls do not encrypt the traffic.

Remote Radmin sessions, physical controllers and mouse input, Steam transport, every DLC stage, every weapon and boss combination, and a full campaign were not tested in this build.
