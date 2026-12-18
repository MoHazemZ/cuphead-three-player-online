# Cuphead 3P v0.8.4 menu verification

## Setup

Three isolated copies of Windows x64 GOG Cuphead 1.3.4 with The Delicious Last Course ran on one PC. Each process had a separate copy of the save files. A temporary test plugin sent scripted input and captured screenshots and the host’s inventory. The mod archives exclude the test plugin, saves and game executable.

| Component | Tested build |
| --- | --- |
| Engine | Unity 2017.4.9f1, executable version 2017.4.9.7177439 |
| Loader | BepInEx 5.4.23.5 |
| Protocol | 9 |
| Cuphead.exe SHA-256 | `C5FFFD221234EA520B9B5D545D9FFF65EBA497A0CE1B852334D293770D7EE02D` |
| Assembly-CSharp.dll SHA-256 | `F3C44B3C6A3A95FF787691DA04EED5B748737790BD5A07E7B98C92EC7E57EA9A` |
| CupheadOnline3P.dll SHA-256 | `C23B0A8700696E5A1F076077C48AC069579782412767021E2667C099C7704C0B` |

## Build and repeatable checks

Use the mod’s compatible game folder with the multiplayer base, DLC, BepInEx and managed dependencies installed. Run from this repository in PowerShell.

```powershell
.\scripts\Build.ps1 -GameDirectory 'D:\Games\Cuphead-3P'
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
git diff --check
```

The build verified 69 Harmony targets and 83 reflected members. It skipped 12 dynamically typed lookups. Protocol tests passed 229 packet messages, 100,016 float bit patterns and 13 string cases. Session tests passed 104 assertions.

## In-game checks

1. Start a three-player session with P1 Rose, P2 Cuphead and P3 Mugman. Open just P2’s card, then open all three cards together. Check the front art and weapon title, read the Peashooter description and check the button prompts below the card. P3’s map sprite uses the original blue palette.
2. Switch between Shot A and Shot B, then open Super. Remove P1’s Super and confirm that P2 still has Super Art II. Switch P2 to the F10 keyboard profile and check the displayed Confirm, Back and Unequip keys. Open List and switch from island III to II and I.
3. Approach the store on the map and enter on all three PCs. P1 and P2 each start with five coins and buy Spread for four. P3 starts with three coins and cannot buy Chaser for four. Verify the new balances on the host and equip Spread on P2. Verify that P1 can walk while P2’s map input stays blocked during equipment selection.
4. Pause on P1, open P2’s personal pause menu and resume on P1. Verify the game stays paused until P2 resumes. Leave P1 on the map while P2 equips and P3 shops. Pause and resume and confirm the private screens return.
5. Change the order to Mugman, Rose and Cuphead. Verify each card follows its character. Load the DLC map, enter the store on all three PCs, select the second item on each PC and leave independently.

## Scope

The private shop uses the game’s scene, camera, characters, stock items and text. The map keeps running and retains its music. The network mod handles local controls, activity notices, purchase requests and equipment changes. The host checks and saves each change. Joining players must finish loading the current map before opening a private menu.

The tests used scripted input, loopback networking and a direct scene transition to the DLC map. Physical controller glyphs, real internet or Radmin connections, long sessions and every combination of inventory and language remain untested. Unity reported temporary allocator warnings during startup, also seen before the native menu changes.
