# 0.8.7 verification

This release includes the [0.8.6 party and boss changes](RELEASE-0.8.6-CHECKS.md). Both archives target Windows x64, GOG Cuphead 1.3.4 with The Delicious Last Course, Unity 2017.4.9f1 and BepInEx 5.4.23.5. Use 0.8.7 on all PCs. The transport uses protocol 10.

## Test environment

The Windows test copies used the same game data with separate processes, copied saves, independent plugin folders and local UDP. The executable reported file version 2017.4.9.7177439. The loader reported 64-bit Windows. The test driver and private configuration are excluded from the release.

| File | SHA-256 |
| --- | --- |
| Cuphead.exe | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Cuphead_Data/Managed/Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| BepInEx/plugins/CupheadOnline3P.dll | `184d8ec5a9fbfd53b69d3bbfccce4fbdd249f73eaf3e09fc0ebdcd987d6b8abe` |

## Build and automated checks

Run these from the repository in PowerShell with the .NET 10 SDK, Python 3 with Pillow, and a compatible game folder with its multiplayer assembly and BepInEx libraries installed. Adjust the game path to your copy. The build creates a plugin update for an existing install. The full archives on GitHub include the deployment dependencies.

```powershell
$game = 'D:\Games\Cuphead-3P'
.\scripts\Build.ps1 -GameDirectory $game
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
.\tests\HookCheck\VerifyFailure.ps1 -GameDirectory $game
python tests/RoseFrames/check.py
git diff --check
```

- Built the online and GOG compatibility assemblies. The checker found all 81 Harmony targets and 85 reflected members. It skipped 13 lookups whose types are known only at runtime. The negative fixture correctly rejected an intentionally missing target.
- The protocol tests passed, including first-flush seat order, a 700-packet burst split over two receives, sequence wrap and the selective acknowledgement boundary. All 138 session assertions passed, including a stale opener after P3 removal and a fresh join without disturbing P2.
- The Rose frame test passed for 1,273 frames, 1,268 aliases and 13 sheets. This checks coverage and dimensions. It does not rate every animation visually.
- Roslyn analysis of both assemblies reported 27 CA2211 warnings for public mutable fields. They remain to avoid changing the existing plugin interface. The loader also logged a HarmonyX warning about Unity's isBatchMode property. The mod reported no failed game hooks during the scripted launches.

## Online and game checks

| Scenario | Observed |
| --- | --- |
| Two players, local UDP relay | The relay dropped the first Welcome and independently selected about 3% of datagrams for loss. It added 20–60 ms each way with a further 230 ms on selected packets. Of 23,961 datagrams, 739 were dropped and 232 received extra delay. The guest joined, reconnected after a separate 15-second interruption and reached the same results as the host. |
| Two-player boss | With the custom 3P target set to 450%, both screens still showed 2,470 maximum HP on the Root Pack. |
| Visibility on P2 | With bodies and shots set to zero, the renderer showed P1 at alpha 0 while P2's ghost was in range. After the ghost left, P1 reached alpha 1 while all five sampled P1 projectiles remained at 0. After P2 came back, P1 returned to alpha 0. |
| Three players | P3 left, used quick reconnect and rejoined the map. Dropping P2's traffic for 15 seconds triggered auto reconnect while P3 stayed connected. The host retained Rose, Cuphead and Mugman in order. A shorter 4.5-second interruption had also recovered without disconnecting. |
| Three-player boss | A 350% target gave 4,322 displayed maximum HP on all three screens. The effective multiplier went from 3.5 to 2 and back to 3.5 through a KO and return. Both the host and P2 were tested as the player who lost their ghost. Disabling the visibility switch restored the saved opacity immediately. |
| Results | The driver fired projectiles, invoked the game's level completion routine and loaded the win screen. All three processes received matching damage, accuracy, parry, revive and death rows. The third player could hide the rows locally. |

The network tests ran on the 0.8.7 candidate before final nameplate position, menu contrast, shortcut wording and diagnostics changes. The transport and ghost logic stayed identical. The packaged DLL was also launched on all three game copies. P2 saw the two survivors after the ghost left, while all nine friendly shots sampled remained hidden. All three processes reported matching results. A second run with the packaged DLL repeated the short outage, verified the same visibility transition for P3 and confirmed that P3 became P2 when the host removed P2 in a fight. Screenshots use test character names and positions. The first relay attempt exited on a Windows UDP reset during redial. The rerun handled the reset and completed. The scripted tests held ghosts in place, then released them to float naturally. Returns used the game's revive callback. The mod does not grant extra parries, force revivals or change the spare-HP rules.

## Check on separate computers

1. Install the same archive on both PCs and join one Radmin network. Enable the F11 connection indicators. Try a normal boss with teammate and teammate shot opacity at 0% on the guest.
2. Let a ghost rise past the top of the play area. The dead player should see the survivor, with friendly shots still hidden. Toggle **Show teammates after my ghost leaves** and check both states. Retry or return with spare HP and check the saved opacity.
3. Compare the connection indicators during a busy phase. If the host's upload is constrained, compare F8 **Every frame** and **Every 2 frames**. The percentage counts unanswered round trips, so it can differ from actual loss. F9 saves a local diagnostic report.
4. Finish a boss with results enabled on only one PC. Check that the other PC still shows the ordinary end card.

Separate-PC Radmin performance, long play sessions, full natural boss clears, live manual parries and the complete DLC boss roster remain unverified.
