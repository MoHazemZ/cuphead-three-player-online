# Supplemental v0.9.1 checks

The [UDP and game metadata tests](Extra-checks-0.8.9/README.md) cover promotion during packet loss and the runtime lookups omitted by the normal hook checker. The UDP test runs on localhost without game files.

# Mouse dash and controller packets

Run `python tests/Controller/check.py` from the repository root using Python 3.10+ and the .NET 10 SDK. The check compiles the actual `PadState`, `VirtualPad` and protocol source in a temporary directory. Small Unity clock, vector and rounding substitutes let the packet and button logic run without a game installation.

The checks cover every combination of cursor aim and cursor dash, all 27 actions, invalid and truncated packets, held buttons, short taps across rendered and physics frames, stale taps after pause, and seat reset. In-game movement checks are recorded in [0.9.1 verification](../docs/RELEASE-0.9.1-CHECKS.md).

# Music when guests join

The session suite also links the production `AudioSync.cs` and uses a small event recorder in place of Unity's audio output. It connects two test transports, queues a map cue before a scene loads and checks which connection receives it. It exercises the default track, alternate tracks 0 and 5, scene changes, stopped music, local sound suppression during mirroring and repeated pause and resume events. The separate game checks use the native audio engine.

# Mercy sprite checks

Use Python 3.10 or newer and Pillow. Run these commands from the repository root.

```powershell
python -m pip install Pillow
python tests/RoseFrames/check.py
```

The check reads the atlas images without changing them. It validates frame rectangles, opacity, aliases, revive and results poses, and the visible size of the eight jump frames. It also checks motion across loop boundaries, grounded foot drift, jump and aircraft wobble, and all 48 parry bindings on both underlying rigs. The four additional sheets must contain all 32 distinct Mercy frames with valid dimensions, transparency on the action sheets and a visible pink blade on each Whetstone frame.

# Standalone production protocol checks

Install a .NET 10 SDK, then run from the repository root:

```powershell
dotnet run --project tests/Protocol/ProtocolChecks.csproj --configuration Release
```

The console suite exits nonzero on failure and prints JSON describing its checks. Supply an optional output path after `--` to save that JSON. It links the actual `src/Net/Protocol.cs` and `src/Net/Connection.cs`; those production files are not copied into the test project. Only logging and the datagram transport interface are stubbed. There are no test-framework package dependencies or committed game binaries.

Coverage includes 100,016 float bit patterns (signed zero, negative values, subnormals, infinities and NaN payloads), UTF-8 strings including Arabic, emoji and malformed surrogates, length-prefix boundaries, primitive roundtrips, writer growth/reset, caller mutation after queuing, multi-datagram payloads, exact-MTU and one-byte-oversize boundaries, queue reuse, independent P2/P3 flush order, reliable ACK/retransmission ownership, duplicate/reordered reliable delivery, and disposal. A golden v11 header test checks its 13-byte layout, endian encoding and generation field. The reliable-Hello restart check verifies transport transfer, fresh sequence ownership, trailing-opener isolation and retired-owner send/disposal behavior. The client handshake check verifies stale ACK/data suppression until its callback accepts a Welcome, retention of unrelated queued requests, response-tail isolation, wrong-generation Welcome/ACK/high-sequence packet rejection and Reject delivery. These connection checks do not simulate the game's session manager or validate its nonce policy.

These are deterministic protocol correctness tests on modern .NET. They do not claim Unity Mono performance, game FPS, actual socket/Steam transport coverage, or session/gameplay correctness. Game integration and session scenarios require separate verification. No old implementation or timing threshold is used as a correctness oracle.

The separate session suite links the production networking, room access, countdown and connection history code with controlled game and transport substitutes. It also checks password prompts, guest approval, private reconnects, pause interrupts and separate guest rates.

```powershell
dotnet run --project tests/Session/SessionTests.csproj --configuration Release
```

It exercises the real session handshake/reconnect code, including first-Hello transfer, ACK/sequence wrap, stale handshake rejection, nonce replay and P2/P3 isolation. It does not launch Unity, use real sockets, or prove internet/gameplay behavior.

The session suite also checks reserved seats across a changed source port or name and delayed join messages after two promotions. Protocol checks cover unsent acknowledgements, the retransmission window, bounded readers and ordered reassembly of public menu data through 65,535 bytes.

Run the synthetic backup checks with .NET 10.

```powershell
dotnet run --project tests/Backups/BackupChecks.csproj --configuration Release
```

The backup suite uses temporary files. It covers rapid saves, unrelated folders, locked files, mixed-case extensions, empty saves and changes beyond the first buffer.

The GitHub workflow runs all three game-free suites. Complete plugin builds require the local game dependencies.

```powershell
./scripts/Build.ps1 -GameDirectory 'path/to/your/Cuphead'
```

That script compiles both plugins and runs `tools/HookCheck` against both newly compiled plugins and the chosen local `Cuphead_Data/Managed` directory before creating a plugin-update archive. It builds the checker for the selected SDK's runtime (SDK 8 or newer) and restores its Mono.Cecil dependency from nuget.org, avoiding a requirement for a second installed runtime. The SDK-style mod project also supports `-p:GameDirectory=path/to/your/Cuphead`, `-p:GameManaged=path/to/Cuphead_Data/Managed`, or the `CUPHEAD_GAME_DIR` environment variable. Both build routes read BepInEx.dll and 0Harmony.dll from that installation's `BepInEx/core` directory; the SDK project accepts `-p:BepInExCore=path/to/BepInEx/core` if they are stored elsewhere. It reports a clear error if game/loader dependency locations are missing. No BepInEx package-feed restore is needed; the SDK's .NET 3.5 reference-assembly package and the checker dependency restore from nuget.org.

To verify that the checker rejects a missing Harmony target, run `./tests/HookCheck/VerifyFailure.ps1 -GameDirectory 'path/to/your/Cuphead'`. This compiles a deliberately invalid fixture into the ignored `tests/HookCheck/obj` directory and expects HookCheck to return failure. The fixture contains a missing Harmony target, an inherited field requested as declared-only, a missing setter and two valid inherited lookups. All three errors and only those three must be reported. It reads the installed game dependencies without modifying the game.

CI uses the stable `actions/setup-dotnet@v5` action and the `10.0.x` SDK channel. See the [action's v5 documentation](https://github.com/actions/setup-dotnet/blob/v5/README.md) and [.NET 10 LTS information](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/overview). Hosted-runner execution remains separate from a successful local run.
