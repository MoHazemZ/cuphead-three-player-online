# Cuphead 3P v0.8.2 verification

## Build and target

Tested three disposable Windows x64 copies of GOG Cuphead 1.3.4 with The Delicious Last Course, Unity 2017.4.9f1 and BepInEx 5.4.23.5. The harness used separate save directories. It is excluded from the release.

| File | SHA-256 |
| --- | --- |
| Cuphead.exe on the test system | `c5fffd221234ea520b9b5d545d9fff65eba497a0ce1b852334d293770d7ee02d` |
| Multiplayer Assembly-CSharp.dll | `f3c44b3c6a3a95ff787691da04eed5b748737790bd5a07e7b98c92ec7e57ea9a` |
| Multiplayer resources.assets | `c5d69102d062d3ea4bc5488ef2e09bb537d727ab942339062e02d24ea52073d2` |
| CupheadOnline3P.dll extracted from the build and used in game | `51fc3031ed92009687d00f56ee9027f5fef871cae37571813284943f34b7a9b1` |

The primary build compiled and checked 62 Harmony targets and 67 reflected game members. Six runtime-typed lookups were outside the static checker. The .NET 10 protocol tests passed 100,016 float patterns, 13 text cases and 225 message checks. The session suite passed 104 assertions.

## In-game checks

- Scripted cursor positions covered eight directions per seat. All 24 checks matched the expected facing and native pose, the shot angle within 2 degrees and a muzzle between the character and the target. The close horizontal test used a point 22 world units to the left, inside the normal 35-unit muzzle reach.
- In a separate running test P2 moved right while facing and firing left. Horizontal movement was +1, facing was −1 and the P2 peashot spawned to the left at 180.96 degrees.
- During active cursor aim, each seat reported a visible reticle, hidden OS pointer and active local marker. Gameplay screenshots showed a separate gold P1, P2 or P3 arrow on the corresponding screen. Pause and settings hid the aim reticle. The F10 and F11 pages showed the new size controls.
- Simulated Esc on each PC opened and closed Cuphead's own level pause menu. Both host and guest captures showed the original pause options. Private controls and display closed without opening a second menu. Map pause and Back passed for all three seats with custom bindings both on and off.
- Equipment browsing checked 90 inventory entries, including 69 locked entries. Browsing preserved the loadouts. Both guests saw Rose's power name and EX description. Esc advanced equipment turns and shop descriptions were present for each shopper.
- Each seat took a turn as Rose. All nine owner and viewer combinations reported the Rose illustration as the visible equipment sprite. Screenshots confirmed the plum card. Boss difficulty changes and Back worked across all three openers. Direct host start, optional Ready and a blocked start with a missing pick passed.
- P2 rejoined a running map with P3 still connected. The three-seat cap, unique picks, Ready gate, UI layout and capture checks, diagnostic export and redaction passed.
- Four P2 shots survived friendly contact. Visibility tests covered separate teammate and projectile settings, Lobber, enemy shots, death, revival and ghost visibility. Plane aim and visibility passed. Glumstone and the Chalice tutorial loaded with selections retained.

## Full package

The ZIP passed its CRC check. WinRAR tested the RAR and extracted an identical set of 44 files. The frame index includes 1,273 distinct entries and all aliases resolved. The [release checksums](SHA256SUMS-0.8.2.txt) cover both archives.

The host matched the archive. The initial guest fixtures used two older Rose animation pages. Both guests received the packaged `rose-00.png` and `rose-01.png` before the final pointer run. Byte comparisons matched all three test installations for the mod files, loader, multiplayer base and artwork. Replace the whole mod folder contents when updating, including the sprite sheets.

## Reproduction and scope

Run the source checks with the .NET 10 SDK. The build additionally requires the matching game folder with the multiplayer base and BepInEx installed.

```powershell
dotnet run --project tests/Protocol/ProtocolChecks.csproj --configuration Release
dotnet run --project tests/Session/SessionTests.csproj --configuration Release
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
```

To check the controls manually, enable **Aim weapons at cursor** and **Show aim cursor** in F10. Walk right while aiming left. Move the pointer close to the character and across both sides. Change the marker and crosshair sizes in F11. Close settings, press Esc again and verify the original game menu. Choose Rose, open equipment and check the illustration from a second PC.

These runs used local UDP, simulated focus and scripted inputs. Physical mouse flicker on different fullscreen setups, physical gamepads, real internet play, long sessions and every weapon, boss and animation remain unverified.
