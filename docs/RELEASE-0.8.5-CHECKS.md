# 0.8.5 animation and regression checks

This is a local build based on `bab8cb1`. The tests used separate copies of GOG Cuphead 1.3.4 for Windows x64 with The Delicious Last Course, Unity 2017.4.9f1, BepInEx 5.4.23.5 and the compatible multiplayer assembly. Test saves were isolated from the live installation.

## What changed

The native animator still controls timing. The fix adjusts pivots and scale on 260 existing Rose frames and adds 87 names for alternate sequences. A few missing poses use the closest existing pose. The DLC closing portal uses 18 additional runtime entries. The original textures are unchanged.

The revive character and the expanding flash are separate. Frames 2 and 4 of the finale remain the game's flashes. Frames 3 and 5 now use Rose. The long super beam stays separate from the player casting it, even when both sprites share a name. The results screen uses the game's animation and blink tracks with a third character when needed.

## Sprite measurements

The check read the pixels and Unity metadata of all 1,273 drawings across 13 PNGs. All were nonempty, distinct and within bounds. There were no overlapping rectangles, duplicate names or dangling aliases. All three instances loaded 2,559 bindings, including 1,268 aliases.

These are the ranges from the smallest to the largest sampled value within each cycle. For jump size, the measurement is the square root of the pixel count above alpha 100 divided by pixels per unit. The other measurements track visible landmarks. Map distances are scaled by 100 for readability.

| Cycle | Measurement | 0.8.4 | 0.8.5 |
| --- | --- | ---: | ---: |
| Jump | Visible size | 21.13 | 3.44 |
| Run | Top edge, vertical | 23.11 | 14.58 |
| Run and shoot | Top edge, vertical | 25.95 | 19.34 |
| Map walk up | Foot line, vertical | 19.42 | 8.53 |
| Map walk down | Foot line, vertical | 15.53 | 7.55 |
| Plane EX | Center of rose-colored pixels, horizontal | 50.00 | 4.50 |

The measurements detect sudden shifts. They cannot judge how natural each pose looks in motion.

## Build and automated checks

- Both plugin assemblies compiled. The build resolved 72 Harmony targets and 83 reflected game members. The scanner skipped 12 runtime-typed lookups. The negative test rejected a deliberately missing game method.
- .NET SDK 10.0.402 analyzers ran over 48 runtime source files. The 27 remaining warnings are CA2211 for exposed mutable static fields. Their visibility was left intact for compatibility. The analysis covered usage, reliability, security and selected disposal rules.
- Protocol 9 checks passed, including 100,016 float cases, 13 string cases and 229 packet messages. The separate session suite passed 104 assertions.
- A direct check of the compiled UDP transport rejected 50 attempts to bind an occupied port, reopened it after disposal, ignored an invalid opening packet and returned the IPv4 guidance for an IPv6 literal.
- The ZIP and RAR passed archive tests. Both extracted to the same 44 files. The plugin and Rose data were compared with the files in the test installation. Test plugins, save files and logs are excluded.

## In-game observations

- The packaged build showed Rose with her name on the single-seat results board. An earlier two-player run with Rose as P2 showed Cuphead and Rose on both screens and exposed an extra guest prompt from the glow camera.
- With the new layout, the host and guest both showed P1 Rose on the left and P2 Cuphead on the right. Both opened their own equipment cards together and returned to the map with Esc. The DLC Old Man stage loaded with P1 using the Astral Cookie. The host recorded the Rose track through portal frame 0064 and the stock shatter from 0065. The guest finished loading too late to check the whole transformation.
- The final three-player run started with Rose as P1 on the map and switched her to P3. The test exercised the ground tutorial, running, jump, parry, plane movement in Flying Blimp, scripted join effects in both modes and the results board. The host and both guests showed Cuphead, Mugman and Rose without the extra prompt. All 13 Rose results and blink poses appeared in the host trace.
- The test cycled through all six assignments of the three heroes. For each assignment, the host and both guest snapshots contained exactly the three expected character sprites in player order. All 18 checks passed. Screenshots showed numbered names under the portraits. The final run logs contained no exception or crash.

| P1, far left | P2, beside P1 | P3, right of scorecard | Host and both guests |
| --- | --- | --- | --- |
| Rose | Cuphead | Mugman | Pass |
| Rose | Mugman | Cuphead | Pass |
| Cuphead | Rose | Mugman | Pass |
| Cuphead | Mugman | Rose | Pass |
| Mugman | Rose | Cuphead | Pass |
| Mugman | Cuphead | Rose | Pass |

One intermediate build crashed in Unity during a scripted load from the Old Man stage to the results scene. The native trace did not identify a managed cause. Portrait setup now waits until loading finishes. The same two-player scenario passed on the packaged build. Unity also emitted temporary allocation warnings during testing. The warnings appeared on successful runs as well.

The tests used scripted input and local connections. They loaded the results scene directly and spawned the join effect for inspection. Natural boss completion, every revive path, all charm combinations, every level and internet play remain unverified.

## Repeating the automated checks

Run from the repository root with .NET 10, Python 3.10 or newer with Pillow, and a compatible local installation. Adjust the installation path as needed.

```powershell
$game = 'D:\Games\Cuphead-3P'
.\scripts\Build.ps1 -GameDirectory $game
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
.\tests\HookCheck\VerifyFailure.ps1 -GameDirectory $game
python tests/RoseFrames/check.py
```

To check gameplay, use matching copies on all PCs. Choose Rose in turn as P1, P2 and P3. Watch a full map walk, a running jump, a parry and a co-op revive in a ground stage and a plane stage. Finish a boss normally and compare the characters, labels and contract prompt on each screen.

## SHA-256

| File | Digest |
| --- | --- |
| Cuphead.exe | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| CupheadOnline3P.dll | `186b2ebeb62ff0c7badb21d21b6597a0b1eb43b4bc424a4e786e0b21c0548db1` |
