# 0.8.6 party and boss checks

The base commit is `0b67568`. Tests ran in isolated copies of GOG Cuphead 1.3.4 with The Delicious Last Course on Windows x64, Unity 2017.4.9f1 and BepInEx 5. The game uses the compatible multiplayer Assembly-CSharp. All players need protocol 10. The full copy-paste archive contains the mod and its installation dependencies. The original game is still required.

## Build identity

| File | SHA-256 |
| --- | --- |
| Cuphead.exe | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| CupheadOnline3P.dll | `0ffd4ef6f48bfb425eeb9cde8295a6ec701d7bd7e976f9e6fca3eee136f881e9` |

## How scaling works

The installed game computes PlayerManager.DamageMultiplier as the reciprocal of Cuphead8Mod.CurrentEnemyMultiplier. PlayerManager.Count counts living characters and includes those being revived. The default effective HP factors for one, two and three living players are 1, 2 and 2.8.

The host switch uses the larger of the existing three-player factor and the two-player factor plus the increase from one to two. That gives 3 on the default preset. The optional death and revival switch returns control to the native calculation when fewer than three are alive. Only a host with all three players present in a supported boss level takes this path. The game applies the factor to attacks when it creates them, including attacks that can hit other enemies in a boss arena. The mod preserves accumulated timeline damage and phase thresholds.

The HUD shows effective HP. It divides the remaining and total timeline health by the current damage multiplier. The phase line measures percentage points until the next lower recorded threshold. Scripted phase transitions may differ. Guests use host readings tagged with the scene serial and frame. Expired or out-of-order readings are ignored. The display is local even when the host hides theirs.

## Verification

- Both plugins built. HookCheck found 77 Harmony targets and 85 reflected members. It skipped 13 lookups resolved at runtime. A deliberate missing target failed as expected.
- Protocol checks passed for 229 packet messages, 100,016 float cases and 13 string cases. Session tests passed 122 assertions including stale confirmations, consecutive promotions, guest restrictions and keeping a two-player room open after removal.
- Rose checks passed for 1,273 drawings, 1,268 aliases and 13 pages. The optional static analysis reported 27 CA2211 warnings about publicly writable static fields.
- Scripted local runs used one host and two separate clients over loopback UDP. Each online Controls screen showed only its own profile. Selecting another input profile was rejected. Host removal left the other guest connected. A replacement joined the newly opened P3 position.
- The Root Pack had 1,235 base HP. Two scripted deaths and two ghost parries moved the maximum through 3,705, 2,470, 1,235, 2,470 and 3,705 on all screens. With easing off, a third-player KO held the factor at 3. On a separate test, 149 timeline damage gave 3,258 / 3,705, then 2,172 / 2,470 and 1,086 / 1,235 without losing progress.
- On the DLC Old Man boss, the base was 1,500 and the three-player bar showed 4,500. After removing guests, all three combinations of the two host switches gave the original factors of 2 for two and 1 for solo.
- The final packaged DLL was launched on all three copies. P3 had Controls open during P2 removal and the label changed from P3 Mugman to P2 Mugman. The guest's inventory stayed the same. A new P3 joined and all three entered the Root Pack fight. After both deaths and both revives, real projectile damage gave the same 3,477 / 3,705 reading on all three screens. Removing the replacement P3 kept the promoted player online at the ordinary two-player factor.
- ZIP and RAR were tested and extracted. All 44 files matched across formats, including the tested plugin and updated player guide. No extra HP plugin, test harness or save is included.

These runs cover the release development builds on one computer. Real internet and Radmin sessions, physical controller remapping and every boss phase remain unverified.

## Reproduce

From the repository root, use a compatible GOG installation and a .NET SDK with the C# compiler.

```powershell
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
.\tests\HookCheck\VerifyFailure.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
python tests/RoseFrames/check.py
```

To check on separate PCs, install the same copy-paste archive on each, host three players and enable the two boss switches in F8. Enable the health bar in F11 on each PC. On Regular Root Pack, let two players get knocked out and parry both ghosts. Compare each maximum above and check that progress is preserved. On the map, remove P2 while P3 has Controls open, then check that P3 sees P2 and can keep playing. Invite another guest to P3 and remove that replacement separately.
