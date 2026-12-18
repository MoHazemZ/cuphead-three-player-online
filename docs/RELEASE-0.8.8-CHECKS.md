# Cuphead 3P 0.8.8 verification

Tested locally on Windows x64 with Cuphead GOG 1.3.4, The Delicious Last Course, Unity 2017.4.9f1 (file version 2017.4.9.7177439), BepInEx 5.4.23.5 and network protocol 10. The starting source revision was `4997d517aa484c71f4f430e8142ac96dd3b8e110`. Runtime checks used separate Cuphead processes, loopback UDP, copies of the saves and a temporary test plugin. The copy-paste archives exclude the test plugin and saves.

## Changes verified

The final three-instance run checked the updated lobby and native player names, the [printed Mercy card](images/mercy-card-0.8.8.png), recovery from an outage and the [team results](images/team-results-0.8.8.png). Each instance reported P1 Mercy, P2 Cuphead and P3 Mugman. The separate two-player relay, promotion, plane and DLC checks used the earlier 0.8.8 build before the rename. The rename preserved the network protocol, character index, sprite keys and weapon names.

| Check | Observed result |
| --- | --- |
| Wrong game version | The old two-player host stopped. The new one rejected the incompatible guest and accepted a valid player on the same listener, even after an empty UDP datagram. |
| Packet handling | A malformed trailing message used to allow an ACK and earlier input to take effect. The whole datagram now fails framing checks first. Duplicate probe replies no longer change the latency estimate. |
| Two-player connection | The local relay dropped the first Welcome, applied 20–60 ms one-way delay and added 230 ms to 231 packets. Of 23,876 datagrams, 738 were dropped. P2 automatically reconnected after a separate 15-second outage. The Root Pack showed 2,470 HP on both instances with the three-player difficulty override enabled. |
| Three-player map | P1 Mercy, P2 Cuphead and P3 Mugman each saw their own equipment card simultaneously. Simulated Esc closed all three individually. A forced release of the native P2 slot was followed by three joined controllers and three map characters on the same map. |
| Reconnect and selection | P3 left and used Quick Reconnect. During a 15-second P2 outage, P3 stayed connected and P1's request for P2's character returned false. P2 rejoined with the original picks intact. The game-free session test also checked refresh on expiry. |
| Delayed graphics | The guest received synthetic sprite and UI removals for a new ID at frame 100, then older removal and snapshot messages. Both remained hidden at frame 100. |
| Boss health | All three screens showed 4,322 HP with a 3.5× setting. The multiplier fell to 2× on death and returned to 3.5× on recovery. Default harder mode also followed 3×, 2×, 1×, 2×, 3× as players died and returned. |
| Ghost and visibility | The arrow sat under P2's floating ghost. With teammate and shot opacity at zero, P1's body stayed hidden until P2's ghost left range. The body became fully visible while the four sampled shots stayed hidden. Returning to play restored the original opacity. The local option also turned this behavior off. |
| Party management | A guest could not remove a player. After the host removed P2, Mugman became P2 and kept the loadout and local controls page. A replacement joined as P3. Removing the replacement left the promoted guest connected through Hilda Berg and the DLC Glumstone encounter. The host used the Astral Cookie in the DLC check. |
| Results | Player names, choices and statistics matched between instances in both two-player and three-player tests. The test triggered the results scene directly. |
| Backups | The old cleanup deleted an unrelated test folder. The revised code preserved unrelated and mixed-content folders, skipped unchanged saves, rotated legacy dated backups, kept distinct rapid snapshots and handled a locked save without publishing an incomplete copy. These checks used disposable files. |

## Build and automated checks

The game installation used for compilation must already have the compatible multiplayer assembly and BepInEx. Run from the source root in Windows PowerShell with .NET SDK 10 and Python 3.12 with Pillow installed. Adjust the game path to the matching installation.

```powershell
$game = 'D:\Games\Cuphead-3P'
.\scripts\Build.ps1 -GameDirectory $game
dotnet build .\CupheadOnline.csproj -c Release "-p:GameManaged=$game\Cuphead_Data\Managed"
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
dotnet run --project tests/Backups/BackupChecks.csproj -c Release
.\tests\HookCheck\VerifyFailure.ps1 -GameDirectory $game
python tests/RoseFrames/check.py
git diff --check
```

- Both plugin assemblies compiled. The SDK build finished with zero warnings and zero errors. The hook checker found 81 Harmony targets and 85 reflected members. It skipped 13 lookups resolved at runtime and rejected the deliberately missing test hook.
- The separate Roslyn audit covered all 56 online source files plus the GOG compatibility file. It reported 27 CA2211 warnings for public mutable fields. Their existing public interfaces were retained. A source inventory also covers the test programs, hook checker and scripts.
- All 13 protocol checks, 177 session assertions, the backup suite and the Mercy frame audit passed. The art audit checked 1,273 drawings and 1,268 aliases across 13 pages. The game reported 2,559 valid sprite bindings. These checks do not judge every animation visually.
- Both copy-paste archives passed integrity checks. Extracted ZIP and RAR contents matched byte for byte across 44 files. The online plugin matched all three test installations.

## File identity

| File | SHA-256 |
| --- | --- |
| Cuphead.exe | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Cuphead_Data/Managed/Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| CupheadOnline3P.dll | `896829f4e1fcfd279733ff92067e281164916b40a25b525c127cae9f7fd7a2a0` |
| CupheadGogCompat.dll | `1bbc55a5ea3359e7d0394a01c16ef84316aa1a4bc6966ad2e0873ea36fe026d7` |
| Cuphead-3P-0.8.8-Copy-Paste.zip | `27e64d6c9b7bd55aac03bd743e7edbd625b83d9b5529e3a5e611608ae9fc33fb` |
| Cuphead-3P-0.8.8-Copy-Paste.rar | `ceac004bf41a01d1788f70d11cdab7faa9078aa167828924560e88e3886cfa72` |

## Installation and remaining checks

Back up the existing game folder and saves. Close Cuphead and extract one copy-paste archive beside Cuphead.exe, merging folders. Launch Cuphead.exe, open F8, and host or join. Use the same version on every PC. Restore the backed-up installation to roll back.

The session tests used scripted inputs and controlled death and revive events. No separate-PC Radmin session, Steam relay, physical controller test, extended campaign, complete DLC sweep or natural boss clear was performed. For a live check, play on two PCs over Radmin, disconnect the guest for 15 seconds on the map, verify the host cannot take the guest's character, then finish a boss normally after automatic reconnect. F9 saves a local diagnostic report if the connection stalls.
