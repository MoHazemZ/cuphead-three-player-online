# Local 0.7.10 capture and UI update

The local 0.7.10 build replaces per-capture global sprite/mask/canvas/world-TMP scans with reusable active-scene root traversal lists. Discovery still runs every capture to preserve immediate spawn/enable/reparent/destruction behavior, including pooled bullets. Lists retain instance ordering. Ancestor CanvasGroup alpha and camera classification are reused within a capture; mutable transforms, corners and clipping remain current. Client layout skips unchanged geometry/clipping and groups dirty canvas members in one graphics pass. UDP receive reuses its endpoint placeholder, with an independently owned adopted peer address. Runtime socket internals can still allocate.

Verification and discovery-only timings are in `measurements/performance-0.7.10.json`. These are isolated operation samples in actual game Mono, not whole-frame benchmarks or a guaranteed FPS increase. Three simultaneous local game copies and warmed caches affect the measurements. The end-to-end gameplay, card and simulated-network evidence is listed in the accompanying local release checks. Real internet and the friend's PC remain untested.

## Earlier 0.7.9 measurements

# v0.7.9 performance measurements and test coverage

This update reduces temporary allocations and repeated metadata lookups. It retains protocol 7, send cadence, dynamic sprite/effect discovery, periodic recovery refreshes, three playable seats, custom artwork and GOG DLC compatibility. Reliable retransmit storage remains separate from each connection's reusable unreliable-message storage.

## Changes

- Float serialization reinterprets bits without a temporary byte array, preserving the existing wire format.
- UTF-8 strings encode directly into reusable writer storage.
- Each connection reuses its own queued snapshot bytes until Flush; caller mutation and separate P2/P3 flush order remain safe.
- Input/camera writers, visibility lists, arrow style and shop-label bookkeeping are reused.
- Fixed menu/projectile reflection metadata is cached; scene objects continue to be resolved through their existing lifecycle paths.

## Actual game Mono benchmarks

Frozen v0.7.8 and candidate implementations ran in the same host process, with warmups and alternating execution order over three repeats. The no-copy transport isolates queue/serialization work. These are batch-operation measurements, not FPS or socket throughput.

| Workload | Operations per repeat | v0.7.8 median | v0.7.9 median |
|---|---:|---:|---:|
| Float writes | 300,000 | 12.600 ms | 2.174 ms |
| UTF-8 writes | 50,000 | 5.689 ms | 3.484 ms |
| Queued unreliable messages and Flush | 160,000 | 36.523 ms | 11.619 ms |

The queue benchmark recorded median GC0 collection counts of 1 before and 0 after. Runtime identification: Mono 2.0 (Visual Studio built mono), from the supported Unity 2017.4.9f1 game.

Separate .NET 10 exact-source benchmarks measured warmed-loop allocated bytes of 9,600,000 -> 0 for the float workload, 3,200,000 -> 0 for strings and 42,240,000 -> 0 for queued messages. Setup and buffer growth are excluded. The .NET 10 string timing was slower (1.42 -> 3.77 ms); actual Mono string timing improved. Do not generalize one runtime's microbenchmark to the whole game.

## Whole-game frame measurements

Three local game processes sampled map and shooting workloads before/after in two 20-second windows each. Host GC0 counts were 2/3 -> 1/1 on the map and 5/5 -> 1/1 during shooting. Frame totals and background load varied; frame sample arrays cap at 8,192 entries. Candidate shooting frame percentiles were worse in both repeats. **Whole-game frame performance is inconclusive; no general FPS improvement is established.**

## Compatibility and regression coverage

- Independent exact-source tests checked 100,016 float patterns, 13 UTF-8 edge strings, writer growth/reset, caller mutation after enqueue, MTU/oversize handling, queue reuse/growth, no-peer storage, separate P2/P3 flush order, reliable ACK/retransmit/reorder/duplicate/disposal and 222 logical messages. Before/after wire digests matched; final candidate source hashes matched the tested sources.
- Actual Cuphead Mono checked 100,024 float patterns and 9 UTF-8 cases on each seat.
- Scripted title/address editing, guest save Back, late map joining, three-seat cap, unique picks/Ready, map/equipment/shop Escape and private overlay closure passed.
- Ground/plane aim, friendly-shot travel, independent viewer alpha/hiding, own/enemy exclusions, Lobber effects, real P2 death/parry/revival and DLC Glumstone/Chalice loads passed. Custom sprite inventory remained valid.
- Fresh protocol-7 UDP simulation exercised 2% and 5% loss with delay/jitter, duplicates/reordering, lower update frequency, a 15-second P2 blackout/reconnect while P3 remained connected, moving-field recovery and material recovery at send intervals 1/2/3.
- ZIP CRC, authentic RAR integrity/extraction, all 43 payload files, plugin/source hashes and absence of QA tools were verified. Only the online DLL and README differ from the v0.7.8 package; art and compatibility files are unchanged.

Tests used isolated game copies and disposable saves. Input coverage used scripted native actions/raw-key getter overrides. Early test-harness assumptions about menu initialization, duplicated simulated Back events and the Ready lobby were corrected; interrupted runs were not counted as complete passes. An independent read-only review found no unresolved blocking defect in the scoped update.

Real internet/ISP/Wi-Fi/NAT, a long soak, every physical input mapping and a full boss/weapon/DLC playthrough remain unverified. No bug-free or lag-elimination guarantee is made. Raw measurements are in [performance-0.7.9.json](measurements/performance-0.7.9.json); recorded local run paths there are provenance, not required runtime files or repository paths.
