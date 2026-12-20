# Cuphead 3P 0.9.1 verification

[Recorded measurements](measurements/game-checks-0.9.1.json) | [Player guide](../USER-GUIDE.txt)

## What was tested

The test machine ran Windows x64, the GOG 1.3.4 build of Cuphead with The Delicious Last Course, Unity 2017.4.9f1 and BepInEx 5.4.23.5. The tests used one to three isolated game processes on this PC, local UDP, a temporary probe and copies of save files. The game and the mod ran their normal scene, input, movement and rendering paths with scripted buttons and pointer positions. The test tools are excluded from the player archives. These results cover development builds of 0.9.1 and a final set of tests on the packaged files.

The packaged plugins passed 25 scripted runs covering 23 scenarios plus two repeat checks. There were nine single-process runs, eight two-process runs and eight three-process runs. The 49 game logs from those runs contained no detected exceptions, plugin errors, failed hooks or failed player removals. The count excludes four unsuccessful hidden-window click attempts, one test with the glow set to off by a previous run and one stalled start. Details and limitations appear below. The final guide revision changed only README-Cuphead-3P.txt in the 48-file archives. Both a clean ZIP install and an upgrade using the RAR passed after that revision.

### Two and three players

| Check | Observed result |
| --- | --- |
| Pause during combat | A guest paused, the host also paused, then the guest closed their menu. The game stayed paused until the host closed the last menu. Movement and fire input left the players in place. Mercy held the same idle drawing and position in both room sizes. |
| Audio and HUD | Game speed reached zero, the mixer selected Paused and the game paused sound effects. Stacked menus produced one pause and one release. Both screens restored the active mix after resume. The boss bar cleared the space for the pause notice and returned with gameplay. |
| Connection loss with protection off | The 0.9.0 two-player test showed the controller prompt at the 12-second network timeout. In 0.9.1 the missing guest left the playable roster. P1 moved in a two-player room and P1 and P3 moved in a three-player room. No physical controller was requested. |
| Rejoin with the host paused | P2 reconnected, saw the paused scene and entered the fight after Resume. The roster kept the characters that had been selected. A voluntary exit freed the seat. |
| Cursor dash | Each slot passed 12 ground-level dash cases, 36 total. Tests recorded facing, dash direction and horizontal displacement. They covered both directions, all four aim and dash settings, movement against the pointer, locked aim, an air dash and moving the pointer after a dash started. |
| Plane controls | Switching to a flying level disabled both pointer flags and the custom crosshair. Normal plane shots retained their native direction. |
| Mercy's idle | The camera logs on all three screens recorded all 15 idle poses. The short steps took about 42 ms. Intentional holds extend beyond one step. |
| Parry | With no Whetstone equipped, both room sizes showed all eight energy scythe poses on every screen. The artwork is selected at render time. It adds no attack, hitbox or damage. |
| Projectiles | Both host and guest showed the pink tint on the moving sprites for Spread, a fully charged shot and Lobber. Turning the effect off on P2 left it enabled on P1. |

### Pause in the bee fight

In Honeycomb Herald, the host opened the native pause card on a moving platform. The test held movement and fire for 2.4 seconds. On both screens, Mercy stayed on the same folded-arm drawing at the same world coordinates. The host saw the pause card and the guest saw the pause notice. When the guest subsequently paused and lost contact, the host resumed at the timeout and the guest could rejoin.

Short samples of Unity's mixed audio output during the pause measured 12.53 dB lower on the host and 12.13 dB lower on the guest. This compares the RMS amplitude against the average of the unpaused samples before and after the pause. The samples include gameplay sounds, and the music is still audible. These readings describe that run on this machine. They do not establish a fixed music gain or a physical speaker level.

The camera test recorded every pose or position change and sampled unchanged poses about every 0.45 seconds. During the first bee pause, both screens logged 12 identical samples of pose 06 at x = -405.00 and y = -31.42. A separate solo test logged nine identical samples of pose 05 over 3.6 seconds, including the movement and fire test. In both runs gameplay and the normal mix returned on Resume.

P2 also paused a second fight while P1 was airborne in a normal parry without Whetstone. The test slowed that swing to select the pause moment. Both cameras held scythe pose 02 at x = -348.00 and y = -97.74 while the controls were held. Mercy finished the swing and landed after Resume. In a separate full-speed swing during a screenshot, the game jumped directly from the fifth native parry frame to the seventh across an 88 ms gap. All eight frames appeared in the three-player test without a screenshot during the swing. The artwork follows the game's frame selection and does not extend a parry to compensate for missed render frames.

| Host's pause menu | Guest's pause notice |
| --- | --- |
| ![Mercy paused on the left platform in Honeycomb Herald](images/pause-host-0.9.1.png) | ![The guest sees Paused by P1 in the same fight](images/pause-guest-0.9.1.png) |

### Joining a running session

- In the plane fight, P3 opened their pause menu and lost connection. At 12.25 seconds, P3 left the active roster and P1 and P2 resumed without a controller prompt. P2 moved right and fired normally. P3 returned as Mugman in the same fight, then left normally. The game kept P1 and P2 playing throughout the voluntary exit.
- One screenshot showed P2 down to two HP when P3 returned. A repeat recorded the game calls. P1 and P2 both had three HP before and after the rejoin. The game's `AbstractPlayerController.LevelJoin` calls `OnPreRevive`, which sets the joining player to one HP in this fight. At frame 39858, `PlayerStatsManager.OnPreRevive` changed only P3 from three to one. At frame 41029, the test recorded 3/3/1 HP. P2 lost a point to `TakeDamage` at frame 41321. There was no `OnPartnerStealHealth` call. This confirms the distinction for the repeat. The first screenshot alone cannot establish the cause of that earlier HP loss.
- With protection off and P2 disconnected on the map, the host continued alone into a boss fight. The reservation expired after 60 seconds and the room stayed open. P2 joined the new scene manually. No controller prompt appeared.
- During an earlier run, the guest had the menu mix when joining after a scene change. On Inkwell Isle III the same late join also missed the map music. The guest now initializes the gameplay mix before replaying the host's audio events. The host sends the selected map track to the new connection. The tracks match but playback positions are local. P3 joined before P2 in a separate test. P3's music continued without restarting when P2 joined, and all three instances still had the same track after a pause and resume.
- In the three-player test, both guests passed the room admission checks. A pause during the resume countdown interrupted it. The optional disconnect hold worked for a short P2 outage and a P3 timeout. P3 returned to the locked room and kept their character. All screens agreed on the damage totals.

| P1 and P3 continued after P2 left | P3 returned to a plane fight with one HP |
| --- | --- |
| ![Mercy and Mugman still in the fight after P2 timed out](images/continue-fight-0.9.1.png) | ![Three planes after rejoining with three, three and one HP](images/rejoin-plane-0.9.1.png) |

### Guest characters and DLC

- P2 and P3 each played as Mercy with Whetstone. With Mercy in P3, all three screens showed all eight scythe poses at normal speed. With Mercy in P2, both screens showed seven poses on the first swing. Both had recorded all eight after a slower repeat. Every screen showed the swing, revival and the four victory poses. All clients reported the same damage share for the attacking guest.
- Three players opened their own equipment cards and shops on the DLC map. Two different players made purchases with their own balances, and a purchase without enough coins was rejected. Each player's character choice survived the trip.

### Solo and artwork

- A solo run enabled pink shots, reloaded the fight and exited. A new process used the saved setting on the first attempt and the retry. The tests never applied video settings.
- Peashooter, Spread, Chaser, Charge, Roundabout, Lobber, Converge, Twist-Up and Crackshot all produced the effect in a ground fight. The test used the standard attack of each weapon.
- The art audit covered 1,273 indexed drawings and 115 source animation groups. Frame placement or scale changed on 293 entries in 49 groups. The folded-arm idle and parry use separate runtime drawings. Two back-facing map idle loops now use standing poses.
- The sprite test checks page bounds, blank and overlapping cells, aliases, motion across loop boundaries, planted feet, jump and flight alignment, 48 parry bindings across both underlying rigs and 32 extra source drawings. Runtime checks resolved 2,559 named entries including aliases and generated portal frames.

An initial restart check ran after a different test had explicitly switched the glow off. It stopped at the check for an enabled setting. With the setup and the restart run back to back, both processes rendered the pink glow on the first fight and the retry. The new process read the enabled value before entering the level.

The hidden game windows ignored direct pointer events on the modal, so a separate test simulated a user choice at the return of Unity's two visible checkbox controls. The test did not write the saved values. The menu itself saved Dash toward cursor and Pink projectile glow independently. A new game process loaded both settings, rendered the effect before reopening either menu, and saved each toggle independently when switching it off. Physical mouse clicks remain unverified.

| Pink shots after the upgrade | The local setting in F11 |
| --- | --- |
| ![Mercy firing the pink Lobber projectile after upgrading](images/mercy-glow-0.9.1.png) | ![The auto-saved pink projectile option](images/pink-glow-option-0.9.1.png) |

### Fresh install, upgrade and offline viewer

- The upgrade test extracted the full 0.9.0 ZIP to an isolated game folder and created a test configuration with the existing input and display preferences. It then extracted the full 0.9.1 RAR over that folder. All 48 files matched the manifest and the configuration was byte-for-byte unchanged at extraction. After launch the game recognized nine preferences, including the new cursor dash default. Mercy fired glowing shots in the first offline fight and after a retry without opening settings.
- The complete ZIP was extracted over a separate copy of the same game without a previous mod or config. The game reported DLC installed and no failed hooks. The checks covered the native online menu, Back through both hosting and joining, 17 default values and diagnostic export.
- The optional Mercy viewer passed offline browser checks on a desktop layout and a 390-pixel layout. All 120 clips and 1,732 playback positions were exercised with the timeline and controls. The preview covers 115 source tracks plus victory, the equipment portrait and three effects. An offline playtest report includes 17 original captures. Desktop and mobile browser checks verified the images, switching by keyboard, and the side-by-side host and guest comparison. The viewer uses a reference cadence for moves whose timing depends on the game.

## Repeatable checks

From the repository root, use the .NET 10 SDK, PowerShell 7 and Python 3.10 or newer with Pillow. The game-dependent checks need an isolated installation with the tested plugins. Set `$game` to its directory.

```powershell
pwsh -NoProfile -File scripts/Build.ps1 -GameDirectory $game
dotnet run --project tests/Protocol -c Release
dotnet run --project tests/Session -c Release
dotnet run --project tests/Backups -c Release
python tests/Controller/check.py
python tests/RoseFrames/check.py
python tests/Extra-checks-0.8.9/route89.py
$env:CUPHEAD_GAME_DIR = $game
python tests/Extra-checks-0.8.9/lookup89.py
pwsh -NoProfile -File tests/HookCheck/VerifyFailure.ps1 -GameDirectory $game
```

- Both plugins compiled. The hook checker found 85 Harmony targets, 85 reflected game members and four compatibility members. The standard scan skipped 13 runtime-typed lookups. The supplementary metadata suite passed 36 checks. The negative fixture rejected three intentionally broken targets.
- The controller suite passed 923 checks and the session suite passed 316 assertions, including delivery of normal and alternate music, stale cue rejection and pause restoration. The protocol checks covered 100,016 float cases, 13 string cases and 229 messages. The backup tests passed.
- The separate UDP suite passed 73 checks including 12 player promotions, 24 lost seat-order packets, 12 lost welcome packets and four guest returns.

## Package identity

ZIP and RAR integrity checks passed. Extraction produced identical file contents for all 48 entries. The installer contains no saves, private BepInEx configuration, test probe or game executable. Merge a single archive beside `Cuphead.exe` on each PC. Keep a backup before replacing files.

| File | SHA-256 |
| --- | --- |
| Test Cuphead.exe | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Test Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| CupheadOnline3P.dll | `def9c0c4a20b70150a5067115519a2fe1f7cad2194c6e47c576691e051cd9a0a` |
| CupheadGogCompat.dll | `fda1adb0c9dd57c173fa4265fc4baf826a974029af8ce0100c4656877ac92bff` |
| Cuphead-3P-0.9.1-Copy-Paste.zip | `580d1db1fa66b66470442de81befef9a2a467d4742c8f0e9df8d4842b5938c28` |
| Cuphead-3P-0.9.1-Copy-Paste.rar | `cad10f8e2a4d3ccadc4eec28a059edac895a7004563c3d13616de1c0b28d59aa` |

## Remaining playtests

Two isolated launches stalled before the title screen, once on the host during development and once on P3 before the packaged dash test. Both times the startup checks showed one pending asset load and the sprite atlases still loading. Both scenarios passed after relaunching. A clean install passed too. The cause of the startup stall is unconfirmed.

Check real mouse and controller input, the sound on each PC, separate machines over Radmin or the internet, Steam transport, the full campaign and DLC, and interactions with other mods. The test sessions used scripted input and local connections. Frame inspection measures alignment and timing. It cannot establish how every animation feels in play.
