# Cuphead 3P v0.8.1 verification

Release verification for Windows x64 GOG Cuphead 1.3.4 with The Delicious Last Course, Unity 2017.4.9f1 and BepInEx 5.

## What was built

- `scripts/Build.ps1` produced `dist/Cuphead-3P-0.8.1-Plugin-Update.zip` after HookCheck and ZIP validation.
- HookCheck found all 60 Harmony targets and 67 reflected game members. It skipped six runtime-typed lookups that cannot be confirmed statically. A deliberately missing Harmony target was rejected as expected.
- Both the repository project and portable project compiled against the game assemblies with zero warnings and zero errors.
- The exact plugin DLL extracted from the primary update ZIP, SHA-256 `C231FF6239B78FB7079282F90A7FF6B117942D4554FF74759F2082A9327776A7`, was installed into three disposable game copies for runtime checks. The user's installed game was not modified.

## Checks that passed

- Protocol 8 source-linked checks on .NET 10 x64: 100,016 float bit patterns, 13 text cases and 225 packet-message checks. Coverage includes generation IDs, stale ACK/data rejection, queues, retransmit ordering and reconnect handover.
- Session checks: 96 assertions for same-peer handover, sequence wrap, stale ACK/Welcome rejection, replay/invalid openers and P2/P3 isolation.
- UI/diagnostics deterministic checks: 67 assertions, including per-seat rates, exact P3 invite ports, redaction and export paths. Unity/BepInEx UI and logging were stubbed for these checks.
- UDP loopback source tests: 64 host and 64 guest peer-isolation rounds, malformed opener rejection and independent reply routes.
- Full game regression with the exact release DLL: three-seat limit and late map join; distinct character choices and Ready behavior; Escape/Back across map, equipment, shop and difficulty cards; Rose art/text; teammate and friendly-shot opacity/hiding; aim and projectile travel; plane play; and Glumstone-to-map-to-Chalice DLC transitions with seat choices retained. P2 reconnect was checked while P3 stayed connected.
- Local UDP proxy simulation: baseline P1/P2/P3 RTT p95 was 15.7/15.7/26.7 ms; at simulated 120 ms round-trip with jitter and 2% loss it was 121.9/116.4/123.0 ms; at 240 ms with jitter and 5% loss it was 242.1/254.0/234.6 ms. The two loss profiles passed with host reliable backlog no greater than one. After a 15-second P2 datagram blackout, P2 rejoined, P3 remained connected and all three unique character choices remained selected. The clean recovery phase returned to a reliable backlog of zero or one. These figures are from the local simulation only.
- Capture discovery matched Unity's prior global scans in membership/order and dynamic spawn, enable, reparent and destroy cases. Cached CanvasGroup alpha matched six nested-group cases per scene.

## Discovery-only timing samples

Actual game Mono, median milliseconds for four discovery iterations. These are not frame-time or FPS measurements.

| Scene | Prior global scans | Scene-scoped discovery |
| --- | ---: | ---: |
| `scene_map_world_2` | 9.764 | 0.593 |
| `scene_level_tutorial` | 13.283 | 0.382 |
| `scene_level_old_man` | 38.027 | 1.941 |

## Limits

- The lag tests used three local game processes and a local UDP proxy. A real friend session, different ISP, Wi-Fi, router/NAT path and public internet remain unverified.
- The local proxy simulation does not reproduce every loss burst, bufferbloat or route change that may cause a friend's spikes.
- Automated input exercised native game menus, but physical keyboard/gamepad behavior was not independently retested. Steam transport and every boss/screen were not covered.
- [GitHub Actions protocol/session CI passed](https://github.com/MoHazemZ/cuphead-three-player-online/actions/runs/48183219440). Six runtime-typed hook lookups are outside static HookCheck coverage.
- The timing comparison covers scene discovery only and does not establish whole-game FPS gains.

SHA-256 values for the published plugin-update ZIP and embedded DLL are listed in [SHA256SUMS-0.8.1.txt](SHA256SUMS-0.8.1.txt). The GitHub release includes the mod-only plugin update; the local full copy-paste archives contain Cuphead game files and are not uploaded.
