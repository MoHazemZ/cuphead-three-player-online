# Cuphead 3P 0.8.9 verification

This local update was reviewed against v0.8.8 at `166f72b38320bc5e632df2a20345c6d4a520ed83`. The game checks used Windows x64, GOG Cuphead 1.3.4 with the multiplayer assembly and The Delicious Last Course, Unity 2017.4.9f1, BepInEx 5.4.23.5 and protocol 10. The host and guests ran in separate folders on one PC with redirected copies of the saves. The test plugins and scripts are excluded from the installation archives.

## Installation and rollback

Close Cuphead on every PC. Back up the game folder and saves, then extract **one** 0.8.9 Copy-Paste archive beside `Cuphead.exe`. Merge folders and replace matching files. Keep all players on the same version. Launch the game and look for **Online Co-op** above Options. In a session, F8 opens the lobby by default and F9 exports local diagnostics. To roll back, close the game and restore your previous game folder.

## Fixes and how they were checked

| Reproduction | What went wrong | Local 0.8.9 result |
| --- | --- | --- |
| Press Left three times and Right three times in the native character selector | Both directions advanced in the same order | Starting at Cuphead, Left cycles through Mercy and Mugman. Right cycles through Mugman and Mercy. Back works even if the optional portrait cannot be read. |
| Type `play.xz-party.com:27960` in the join field | X and Z could act as menu commands | Both letters survive alone and in the address. Esc ends editing and then goes back. An older configuration that bound the lobby to Esc now opens it with F8. |
| Track 121 sprites and 61 UI elements through 90 captures | The last sprite and graphic received no full refresh | Each received three full updates. Material refresh passed with the host sending every frame, every second frame and every third frame. |
| Deliver an incomplete batch or an update before an object exists | Partial state or an early spawn could become visible | Truncated sprite and UI batches left existing state intact. A delta needed a full spawn first. A second guest joining preserved the first guest's scene. |
| Send a long multilingual label between short labels | The middle label disappeared | All three arrived. Late text retained the newer position. The standalone suite also exercised 65,535 bytes, reordered fragments, duplicates and two independent guests. |
| Attempt a reserved seat from a changed address, replay an old P3 request after promotion or acknowledge unsent data | The original checks failed | All three regression checks passed. Reopening a socket with a different port and the same player name and address still worked. |

## Multiplayer and game checks

Fifteen short scenarios produced **33 game logs and 193 screenshots**. The scan found zero unexpected exceptions. Six intentional script errors and one locked portrait warning were expected. Selected screens were checked visually. The timing comparisons, startup trials and 30-minute test below were separate.

- **Clean installation.** A new folder started with the game's remaining files and no pre-existing loader, plugins or mod settings. The ZIP supplied all 44 files in its manifest. After adding an isolated probe, the game reported DLC installed, loaded Mercy and displayed Online Co-op. Esc closed the menu. Eleven defaults matched, including Ready off, the boss bar off and survivor reveal on. F9 diagnostics reported zero hook failures and did not contain the tested user path, temporary game path or loopback address.
- **Character selection and Ready.** P1, P2 and P3 each opened Beppi's card. The host changed difficulty, backed out and started directly with Ready disabled. When enabled, one unready player blocked entry. Starting worked after all three were ready. A missing selection kept the card usable. A retry retained the characters and cleared the previous attempt's rescue count. With Mercy selected, the Astral Cookie kept its DLC behavior and the active fighter became Ms. Chalice.
- **Menus, shop and pause.** Three players opened independent equipment and shopping screens. The sampled fronts, weapon names and descriptions matched the chosen characters. P1 and P2 each spent four of five coins. P3's failed purchase kept all three coins. A player outside the menus could keep moving. Players changed equipment, traded characters and visited the DLC shop. With two pause requests, resuming one left the game paused until the second resumed.
- **Movement and HUD.** Each player passed eight on-foot aim directions. Running and pointing behind still fired forward. The local marker stayed at floor height during a jump and followed the plane in flight. Plane mode kept the mouse crosshair disabled. The placement tests covered nine stacks of names and 270 placements of the arrow, player number and names. Flight checks included P2 marker settings of 24, 52 and 120. Near the boss bar the arrow can shrink and the number can move to its side.
- **Discovery and disconnects.** On an isolated loopback route, room search found a host using a custom port. Turning listings off removed the room. Once it was listed again both guests joined directly on the map. P3 could leave and use Quick Reconnect. During a separate P2 outage P3 stayed connected and the host could not take P2's character.
- **Removing P2.** With P3's controls already open, the host removed P2. The promoted player kept Mugman and their loadout. The controls and health panel followed the new P2 position. A replacement joined as P3. The surviving guest stayed connected through plane and DLC transitions.
- **Simultaneous outages.** Both guests lost their link together three times. Between outages the host removed the current P2 twice. Each time P3 became P2 and the new P3 had to press Ready. All six automatic returns recovered the same controller assignment, character and Ready state on the three displays. Both absent characters stayed reserved.
- **Opacity.** With teammate shots hidden, a camera probe sampled sprites while firing all three Peashooters. Own shots and bodies reached full opacity on each screen. Teammate shots had zero alpha. P1, P2 and P3 saw teammate bodies at their chosen 40%, 23% and 67%. At zero opacity the downed player could see survivors after the ghost left parry range. Disabling that option or reviving restored the selected opacity.
- **Boss scaling.** In one test the 3.5× option dropped to 2× after a death and returned to 3.5× on revival. In another, the Root Pack's effective maximum health moved from 3,705 to 2,470 to 1,235, then back to 2,470 and 3,705 after two revivals. A two-player room stayed at 2,470 with the three-player option enabled.
- **Results.** A solo Mercy result showed one player. The two-player and three-player results agreed across screens. The first revival test triggered the ghost directly and could not credit a rescuer. A second test invoked the native parry callbacks with identified rescuers after a retry. Mercy rescued two players and Mugman rescued one. Each player died once. Every results table matched those counts. This verified attribution separately from a physical jump.

## Recovery during packet loss

A two-player UDP test saw 41,941 datagrams. The relay dropped 1,267, including the first welcome, and gave 403 another 230 ms of delay on top of 20–60 ms each way. P2 reconnected after a 15-second outage and saw the same results table as the host.

Early builds could discard the last picture before the replacement scene had a camera. Starting the two-second artwork timeout on the welcome message still exposed an empty scene under delay. The corrected build keeps the previous view active. The artwork timeout starts only after a matching scene and a usable camera arrive. A change of scene uses the normal game loader. Missing optional artwork can still yield a partial picture after the grace period.

A separate probe checked two same-map returns and one transition into a boss fight across three 15-second interruptions. It tracked the active old view, the hidden replacement and disposal of the old root. The relay saw 26,464 datagrams and dropped 852, including the initial welcome and 52 deliberately suppressed packets. The two maps became visible 486 ms and 1,129 ms after welcome. Each first visible frame had 34 sprites, seven UI elements, two cameras and no pending sprite references. The host switched to the Root Pack in the third outage. One periodic sample had a pending sprite. A higher-frequency trace saw brief waits for effects such as jump dust. Its last active reading at 6,403 ms had 37 sprites, 12 UI elements and two cameras with no pending references.

A separate .NET 10 test ran three isolated copies of the session code with real UDP sockets on the same PC. It used the production transport, protocol, connection and session code with simulated game callbacks. The host removed P2 twelve times. On each removal the test dropped the first one to three seat-order datagrams and the replacement guest's first welcome. P3 became P2 every time. Each new P3 joined, both players' input reached the correct game slot and the host's reliable queues drained. Two simultaneous 15-second guest outages also produced four successful returns. All 68 checks passed with 24 seat-order datagrams and 12 welcomes deliberately dropped. This exercise covers routing and delivery independently of Unity.

## 30-minute two-player test

Two local instances ran behind a UDP relay with 20–60 ms of one-way delay, about 2% random loss and an extra 230 ms added to about 1% of forwarded packets. In 1,801.33 seconds the relay saw 995,873 datagrams. It dropped 19,103 at random, suppressed 46,352 during intentional outages and delayed 9,397 by the extra 230 ms. These counts end before the final expiry test.

Both players opened and closed equipment on the map. After a short 4.5-second interruption, two consecutive 15-second outages forced another reconnect just after the first welcome. The guest retained the old picture for 15.39 seconds after that welcome. Each fight had an additional 15-second outage. All four replacement views had two cameras and resolved sprite and UI references when shown. Unity released all four old scene roots.

The host frame number and the guest's most recent mirrored sprite frame advanced between consecutive checks within each group. These 204 readings were taken roughly eight seconds apart during the connected portions of the fights. Each fight had a different workload, so this is not a speed comparison between send intervals.

| Fight | Host sends updates | Readings | Median round trip | Peak host queue | Peak guest queue |
| --- | --- | ---: | ---: | ---: | ---: |
| Root Pack | Every frame | 64 | 93.8 ms | 3 | 0 |
| Hilda Berg | Every second frame | 70 | 94.8 ms | 5 | 0 |
| Glumstone the Giant | Every third frame | 70 | 96.2 ms | 8 | 0 |

A separate five-second sample included setup and recovery periods. The host's median queue was one message and the peak was 446 during a forced outage. The guest peaked at one. Among 357 connected guest readings with loading off, five included a pending sprite. One was a hidden replacement with pending UI references. The remaining four were clear by the next comparable reading. Sampling can miss brief glitches.

After the timed run the relay stayed offline. Both sides ended the session and the guest reached the title screen within 73.72 seconds. That includes detecting the dropped link and waiting through the 60-second reservation. Neither game log contained an exception.

## Frame rate and Unity warnings

The long run logged 15,525 Unity `JobTempAlloc` warnings on the host and 76,093 on the guest. The hidden game windows ran much faster than 60 FPS. To investigate, a separate comparison used the same DLC fight with two local 960 × 600 instances, VSync off and no simulated loss. Each version went through three 45-second periods. The table excludes the first five seconds of each period. The test changed the frame target temporarily and left the game defaults intact.

| Version and screen | First 60 target | Uncapped | Second 60 target |
| --- | ---: | ---: | ---: |
| 0.8.9 host | 60.14 FPS, 0 warnings | 129.28 FPS, 1,267 warnings | 59.22 FPS, 1 warning |
| 0.8.9 guest | 60.34 FPS, 0 warnings | 329.09 FPS, 3,851 warnings | 60.36 FPS, 0 warnings |
| 0.8.8 host | 60.06 FPS, 26 warnings | 174.35 FPS, 2,436 warnings | 60.11 FPS, 0 warnings |
| 0.8.8 guest | 60.27 FPS, 0 warnings | 329.13 FPS, 4,264 warnings | 60.36 FPS, 0 warnings |

Both versions logged far fewer warnings near 60 FPS. These were single trials sharing one PC. The uncapped host rates differed. The measurements do not establish an overall performance change, identify a particular allocator or rule out a leak. A separate 30-second check from title through save selection on an earlier 0.8.9 build saw 22 of the same warnings with the online plugin disabled and 21 with it enabled. GOG compatibility and test save redirection were present in both.

## Build and code review

- Both the PowerShell packaging build and the SDK Release build used local game assemblies. The SDK build reported zero compiler errors and zero warnings.
- A separate checkout of the v0.8.8 base with the source changes applied passed the portable tests, both builds and the check for broken hooks. All 19 plugin files matched the copy-paste release after allowing for line endings in text files and the compiler-generated PE timestamp and module ID in each DLL. No executable code was excluded from the comparison.
- Roslyn analyzed 57 runtime and compatibility C# files. The original scan counted 64 C# files across 15,216 lines including tests and tools, before the three [supplemental C# test files](../tests/Extra-checks-0.8.9/README.md) were added. The additional analyzer pass flagged 27 mutable public static fields under CA2211. The public plugin interfaces were retained. Both PowerShell scripts and the CI workflow parsed successfully. The five CI commands referenced existing projects. See [GitHub Actions](https://github.com/MoHazemZ/cuphead-three-player-online/actions/workflows/protocol-checks.yml) for the hosted checks.
- The checker resolved 82 Harmony targets, 85 reflected online plugin member references and four GOG compatibility references. Thirteen lookups depend on runtime types and were skipped. A negative fixture caught an absent method, an inherited field requested as declared-only and a missing setter. Both valid inherited lookups passed.
- The protocol suite checked 100,016 float bit patterns, 13 string cases and 229 packet messages on .NET 10.0.14 x64. The session suite passed 220 assertions. Save tests covered rapid rotation, identical saves, locked files, multiple blocks, empty files, extension handling and unrelated folders.
- Unity Mono preserved 100,024 float representations and nine UTF-8 cases. The input probe rejected malformed state and released stale input.
- The artwork check validated 1,273 drawings, 1,268 aliases and 13 pages. Unity loaded 2,559 bindings. With the optional Mercy portrait locked, the selector used his idle sprite. Mapping validation and sampled animation checks cannot grade every drawing by eye.

## Additional checks for dynamic lookups

The standard checker skips 13 sites where the game type or member name is computed at runtime. A separate Mono.Cecil inspection verified the expected fields, properties and method signatures in this game's managed assemblies. All 36 checks passed. This confirms the targets are present on this build. It does not exercise Steam services or prove that every call will succeed at runtime.

| Code path | Sites | What the second check covered |
| --- | ---: | --- |
| Steam manager persistence | 2 | `SteamManager.s_instance` and `Awake` |
| Shot ownership | 1 | The `player` field on four weapon and super base classes and its resolution for all 29 concrete types |
| Save backups | 1 | The readable string property `OnlineInterfaceSteam.SavePath` |
| Join slots | 1 | The Boolean field `PlayerManager.PlayerSlot.canJoin` |
| DLC introductions | 1 | `IsIntroB`, `ScaredChalice` and `StartChaliceIntroHold` |
| Control assignments | 1 | Three ControlMapper conflict methods with a Boolean `skipOtherPlayers` parameter |
| Private pause | 4 | The map and level pause and options fields, plus `GetButtonDown` and `GetButton` on three menu classes |
| Private shop | 2 | Six `ShopScenePlayer` fields and five declared `Awake` methods |

## Remaining limits

- One earlier 0.8.9 launch stayed at `scene_start` for the 145-second harness timeout. The cause remains unknown. All 16 subsequent timed trials reached the title. Median times on Unity's clock were 1.90 s with the online plugin disabled, 6.51 s on 0.8.8, 6.14 s on 0.8.9 and 6.37 s with 0.8.9 automatic three-player hosting. Each group had four launches at 960 × 600. These times exclude work before Unity starts.
- The enabled and disabled comparisons each logged five missing-script lines, including three naming the Rewired Input Manager object. This Windows game assembly includes `Rewired.InputManager` and `Rewired.Data.UserDataStore_Cuphead`. It lacks `Rewired.Platforms.Switch.NintendoSwitchInputManager`, which a game resource references. That accounts for a missing reference without identifying every log line. The game's input resources were left intact.
- A reconnect reservation matches the peer address or Steam identity and display name. Changing the address or name can prevent a match. Two players sharing both values can still match. Use a trusted group.
- All gameplay runs used local scripted instances. Tests included direct scene loads, protected health during setup, forced deaths, simulated controls and forced completion for results checks. Separate PCs over Radmin or the internet, Steam matchmaking, physical mouse and controller behavior and a complete campaign remain unverified.

## Build identity

The game reports 1.3.4 and the Windows x64 executable reports 2017.4.9.7177439. The mod uses C# 7.3 on the game's .NET 3.5 profile under Unity Mono. The local SDK was 10.0.402. The ZIP and RAR were extracted independently and compared by SHA-256. All 44 files matched across formats. The two plugin DLLs and player guide were the only changed files compared with the 0.8.8 archive.

The archives include the loader, multiplayer assembly and required resources. They exclude the game executable, saves, mod settings, QA DLLs and logs. They require the corresponding installed game.

| File | SHA-256 |
| --- | --- |
| Tested game executable | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Tested `Cuphead_Data/Managed/Assembly-CSharp.dll` | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| Tested and packaged `CupheadOnline3P.dll` | `af3f3b57f15692a0dfcc7433d39b317379e6194f9fe64c8377166089c7f48eaf` |
| Tested and packaged `CupheadGogCompat.dll` | `f63b8b3b6eddbc19747960f80bd5490bba8e0db281df08c8aa939387624c6425` |
| `Cuphead-3P-0.8.9-Copy-Paste.zip` | `ea18640eada6552906d27b3ee850635ffdd76e7944a8f8fd34210f488ba9453d` |
| `Cuphead-3P-0.8.9-Copy-Paste.rar` | `5325bc0223bed09c315930a17421749012fc94c1d753186b4b059e21d6ac9ec1` |

## Repeating the checks

Use PowerShell 7, .NET SDK 10 and Python with Pillow. Run the commands from the repository root. The first four work without the game. For the remaining commands set `CUPHEAD_GAME_DIR` to your compatible GOG multiplayer installation with BepInEx 5. The packaging script writes a plugin update under `dist`. The checks that run inside Unity used separate local probes.

```powershell
dotnet run --project tests/Protocol -c Release
dotnet run --project tests/Session -c Release
dotnet run --project tests/Backups -c Release
python tests/RoseFrames/check.py
dotnet build CupheadOnline.csproj -c Release "-p:GameDirectory=$env:CUPHEAD_GAME_DIR"
./scripts/Build.ps1 -GameDirectory $env:CUPHEAD_GAME_DIR
./tests/HookCheck/VerifyFailure.ps1 -GameDirectory $env:CUPHEAD_GAME_DIR
```

## Checks for separate PCs

Use a spare save and the same 0.8.9 release on all PCs. Swap hosts for the two-player checks. Record the player number, character, scene, F8 ping, pending messages and which screen showed a problem. Export diagnostics with F9 before restarting and check for names or other private details before sharing.

1. Join while the host is already on the map. Test Radmin discovery and direct IP separately. Check both guest slots and try a different available game port.
2. Use a real keyboard or controller to select each character in both directions. Press Esc in the address field, equipment, shop and boss card. Check that Back returns one step and pause opens only where expected.
3. With Ready off, select a character on every PC and have P1 start. Turn Ready on, leave one guest unready, then ready up and retry. Compare choices after a retry, a death and a DLC transition.
4. Open the shop and equipment on different PCs at once. Verify portraits, descriptions, coins and purchases. Pause from both PCs and continue individually. Check that each player's private settings stay private.
5. Compare eight ground aim directions with a physical mouse. Walk right while pointing left. Check straight and diagonal shots, plane controls, local arrows, teammates at 0% opacity and the results screen. Verify survivor visibility before and after the ghost leaves parry range.
6. Disconnect one guest's network for 15 seconds. Keep the same player name and address. Confirm that the other guest continues and the returning character and HUD slot are correct. Repeat with the host changing scenes. Let a two-player disconnection run past 75 seconds to check expiry.
7. In a three-player room remove P2. Confirm P3 becomes P2 and keeps their character and equipment, then admit a new P3. Compare the order on all screens.
