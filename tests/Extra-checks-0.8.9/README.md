# Optional development checks for Cuphead 3P 0.8.9

Players only need one Copy-Paste archive. These optional tests run separately from the game.

Use Windows x64, Python 3.12 and the .NET 10 SDK. The checks were run with SDK 10.0.402. Run the commands below in PowerShell from the v0.8.9 repository root.

## UDP promotion and reconnect test

```powershell
python .\tests\Extra-checks-0.8.9\route89.py
```

No game files are needed for this test. It builds the repository's protocol, connection, session and UDP code in a temporary directory. Three isolated .NET contexts use real sockets bound only to localhost and simulated game callbacks. The test drops seat messages and welcomes, rotates the guest controllers twelve times and disconnects both peers twice. Allow about a minute. A passing run ends with `68 checks`. A nonzero exit indicates a failure.

## Dynamic field and method checks

Point `CUPHEAD_GAME_DIR` at the Windows GOG 1.3.4 installation containing the matching multiplayer assembly, the DLC and both 0.8.9 plugins. The script reads the game directory and writes two text logs in this folder. It does not launch Cuphead.

```powershell
$env:CUPHEAD_GAME_DIR = 'D:\path\to\Cuphead-3P'
dotnet build tools/HookCheck -c Release
python .\tests\Extra-checks-0.8.9\lookup89.py
```

The script reads the 13 call sites left for runtime resolution by the standard checker. It checks the expected targets in the game assembly metadata. The last two results should show `29/29` and `36/36 lookup checks passed`. A different game build or plugin can change these counts.

These checks supplement the [automated suites](../README.md). For separate PCs, follow the [multiplayer checklist](../../docs/RELEASE-0.8.9-CHECKS.md#checks-for-separate-pcs).
