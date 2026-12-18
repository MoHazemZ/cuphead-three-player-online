# Rose sprite checks

Use Python 3.10 or newer and Pillow. Run these commands from the repository root.

```powershell
python -m pip install Pillow
python tests/RoseFrames/check.py
```

The check reads the atlas images without changing them. It validates frame rectangles, opacity, aliases, revive and results poses, and the visible size of the eight jump frames.

# Standalone production protocol checks

Install a .NET 10 SDK, then run from the repository root:

```powershell
dotnet run --project tests/Protocol/ProtocolChecks.csproj --configuration Release
```

The console suite exits nonzero on failure and prints JSON describing its checks. Supply an optional output path after `--` to save that JSON. It links the actual `src/Net/Protocol.cs` and `src/Net/Connection.cs`; those production files are not copied into the test project. Only logging and the datagram transport interface are stubbed. There are no test-framework package dependencies or committed game binaries.

Coverage includes 100,016 float bit patterns (signed zero, negative values, subnormals, infinities and NaN payloads), UTF-8 strings including Arabic, emoji and malformed surrogates, length-prefix boundaries, primitive roundtrips, writer growth/reset, caller mutation after queuing, multi-datagram payloads, exact-MTU and one-byte-oversize boundaries, queue reuse, independent P2/P3 flush order, reliable ACK/retransmission ownership, duplicate/reordered reliable delivery, and disposal. A golden v8 header test checks its 13-byte layout, endian encoding and generation field. The reliable-Hello restart check verifies transport transfer, fresh sequence ownership, trailing-opener isolation and retired-owner send/disposal behavior. The client handshake check verifies stale ACK/data suppression until its callback accepts a Welcome, retention of unrelated queued requests, response-tail isolation, wrong-generation Welcome/ACK/high-sequence packet rejection and Reject delivery. These connection checks do not simulate the game's session manager or validate its nonce policy.

These are deterministic protocol correctness tests on modern .NET. They do not claim Unity Mono performance, game FPS, actual socket/Steam transport coverage, or session/gameplay correctness. Game integration and session scenarios require separate verification. No old implementation or timing threshold is used as a correctness oracle.

The separate session suite links actual `Session.cs`, `Protocol.cs` and `Connection.cs` with controlled game/transport collaborators:

```powershell
dotnet run --project tests/Session/SessionTests.csproj --configuration Release
```

It exercises the real session handshake/reconnect code, including first-Hello transfer, ACK/sequence wrap, stale handshake rejection, nonce replay and P2/P3 isolation. It does not launch Unity, use real sockets, or prove internet/gameplay behavior.

The public GitHub workflow builds and runs both game-free suites. It cannot compile the complete mod without the user's compatible game files. For a local full plugin build and packaging, use:

```powershell
./scripts/Build.ps1 -GameDirectory 'path/to/your/Cuphead'
```

That script compiles both plugins and runs `tools/HookCheck` against the newly compiled online plugin and the chosen local `Cuphead_Data/Managed` directory before creating a plugin-update archive. It builds the checker for the selected SDK's runtime (SDK 8 or newer) and restores its Mono.Cecil dependency from nuget.org, avoiding a requirement for a second installed runtime. The SDK-style mod project also supports `-p:GameDirectory=path/to/your/Cuphead`, `-p:GameManaged=path/to/Cuphead_Data/Managed`, or the `CUPHEAD_GAME_DIR` environment variable. Both build routes read BepInEx.dll and 0Harmony.dll from that installation's `BepInEx/core` directory; the SDK project accepts `-p:BepInExCore=path/to/BepInEx/core` if they are stored elsewhere. It reports a clear error if game/loader dependency locations are missing. No BepInEx package-feed restore is needed; the SDK's .NET 3.5 reference-assembly package and the checker dependency restore from nuget.org.

To verify that the checker rejects a missing Harmony target, run `./tests/HookCheck/VerifyFailure.ps1 -GameDirectory 'path/to/your/Cuphead'`. This compiles a deliberately invalid fixture into the ignored `tests/HookCheck/obj` directory and expects HookCheck to return failure. The script reports PASS only when the expected missing-target diagnostic is present. It reads the installed game dependencies without modifying the game.

CI uses the stable `actions/setup-dotnet@v5` action and the `10.0.x` SDK channel. See the [action's v5 documentation](https://github.com/actions/setup-dotnet/blob/v5/README.md) and [.NET 10 LTS information](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/overview). Hosted-runner execution remains separate from a successful local run.
