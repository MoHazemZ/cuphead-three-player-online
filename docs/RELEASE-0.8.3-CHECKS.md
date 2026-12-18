# Cuphead 3P v0.8.3 verification

## Setup

Three local Windows x64 game instances used separate copies of the game and saves, scripted inputs and a temporary diagnostic plugin. The two guests ran on the host PC. The diagnostic plugin and the game are excluded from the mod archives.

| Component | Tested build |
| --- | --- |
| Game | GOG 1.3.4 with The Delicious Last Course |
| Engine | Unity 2017.4.9f1, executable version 2017.4.9.7177439 |
| Loader | BepInEx 5.4.23.5 |
| Cuphead.exe SHA-256 | `C5FFFD221234EA520B9B5D545D9FFF65EBA497A0CE1B852334D293770D7EE02D` |
| Assembly-CSharp.dll SHA-256 | `F3C44B3C6A3A95FF787691DA04EED5B748737790BD5A07E7B98C92EC7E57EA9A` |
| CupheadOnline3P.dll SHA-256 | `F752AA1CA63BC1B8AFEF548C18138BEC2F5F8CE772769AF031307733F26BB77B` |

## Build and repeatable automated checks

From the project root in PowerShell, supply the compatible game directory with the mod dependencies installed.

```powershell
.\scripts\Build.ps1 -GameDirectory 'C:\path\to\your\compatible\game'
dotnet run --project tests/Protocol/ProtocolChecks.csproj -c Release
dotnet run --project tests/Session/SessionTests.csproj -c Release
```

- Compiled the plugin. The compatibility checks covered 60 Harmony targets and 71 reflected game members. Ten lookups depend on runtime types and were skipped by static inspection.
- Protocol and session tests passed. Checked discovery packet validation, available seats, 100,016 floating-point patterns, 13 string cases, 225 packet messages and 104 session assertions.
- Verified the ZIP and RAR archives by extracting them and comparing all 44 files. The plugin matched the build and the game copy used in the final check. All 1,273 frame IDs and alias references resolved.
- The game checks below used temporary local instrumentation. The two test projects above do not launch the game.

## Observed in game

Tests ran in stages during development. The simulated network, DLC, boss and general regression checks preceded the last shop graphics changes.

- **Shop** — P1 saw Spread, 4 coins, Eight Way and the description immediately. Selecting P. Sugar showed 3 coins and Automatic Parry on all three screens before P1 handed off. Each guest got a turn indicator and the active item's details.
- **Stock** — Before the last fix, each guest drew five extra items from a local save after the fade. The release build showed the same five selected and unselected items as the host on all three turns. No guest-local item renderers were visible. No purchases were required to run this comparison.
- **Equipment** — Tested the three choices in each of the three seats on all three screens. Each of the 27 views used the expected front art. P2 as Cuphead showed a red Cuphead card. Rose retained the custom art with the game's own item labels. Verified locks, cookie supers and that browsing left loadouts intact.
- **Selection and start** — Changed difficulty and backed out of Beppi cards opened by each player. Loaded Simple as the leader with Ready off and Regular with everyone ready. A missing pick kept the card usable and prevented launch. Guests resolved the level title artwork.
- **Pause and Back** — Tested separate menus and concurrent pauses on the map and in a level. The host's Retry waited for the guest to close their menu and then reloaded with all picks intact. P2 left through their menu, P3 stayed and the game resumed. Tested Back in equipment, the shop and mod settings.
- **Aim and visibility** — Tested eight stationary aim directions per seat. When P2 ran against the cursor, shots went forward both ways. The marker followed horizontal movement while holding the floor height through a jump. Plane shots retained their original direction, the reticle disappeared and the marker moved with the plane. Also checked teammate and shot opacity, shots crossing both allies, and revive visibility.
- **Scenes** — Checked a map join, ground and flying stages, Beppi, Glumstone and the Chalice tutorial. Selection survived scene transitions.
- **Room search** — A local host appeared in the guest room list on the Radmin adapter. The entry expired with listing disabled. Joined P2, then joined the remaining P3 seat on the second port.
- **Network simulation** — Tested jitter and loss at 120 ms round trip with 2% loss and 240 ms with 5% loss. During a simulated 15-second interruption P2's pause released, P3 stayed connected and P2 reconnected with the party's picks intact.

## What still needs a second computer

1. Install the same archive on both PCs and join the same Radmin network.
2. Host an IP game with listing enabled. On the second PC open **Online Co-op > Join Game > Find Sessions**. Match the code and join. If the broadcast is blocked, paste the host's Radmin IP manually.
3. Check P1's first shop item before pressing N and switch to another item. Compare the two screens, then pass to P2. Pick Cuphead as P2 and check the red 2P card.
4. Try a physical mouse and controller, open both menus, retry a boss and reconnect during play.

One diagnostic launch stalled during Unity input initialization. Staggered launches succeeded. An earlier test script also tried to enter a level immediately after deliberately clearing a pick. The selection gate prevented that launch. The retry test passed with all three picks set.

No live two-PC VPN or internet session, physical-input test, exhaustive language and resolution sweep, or complete playthrough was performed. The room code identifies a listing and grants no access protection. Use trusted networks.
