# PowerShell 7; Cuphead GOG 1.3.4 x64 / Unity 2017.4.9, negative hook-check fixture using local dependencies.
param([Parameter(Mandatory = $true)][string] $GameDirectory)
$ErrorActionPreference = 'Stop'
$project_root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$game_path = (Resolve-Path -LiteralPath $GameDirectory).Path
$managed_path = Join-Path $game_path 'Cuphead_Data/Managed'
$core_path = Join-Path $game_path 'BepInEx/core'
$sdk_entries = @(& dotnet --list-sdks)
if ($LASTEXITCODE -ne 0 -or $sdk_entries.Count -eq 0) { throw 'Install .NET SDK 8 or newer.' }
$sdk_match = [regex]::Match($sdk_entries[-1], '^(\S+)\s+\[(.+)\]$')
if (!$sdk_match.Success) { throw 'Could not resolve the installed .NET SDK.' }
$sdk_major = [int]($sdk_match.Groups[1].Value.Split('.')[0])
if ($sdk_major -lt 8) { throw 'Install .NET SDK 8 or newer.' }
$compiler_path = Join-Path $sdk_match.Groups[2].Value ($sdk_match.Groups[1].Value + '/Roslyn/bincore/csc.dll')
$framework = "net$sdk_major.0"
$output_path = Join-Path $PSScriptRoot 'obj'
New-Item -ItemType Directory -Path $output_path -Force | Out-Null
$fixture_path = Join-Path $output_path 'MissingHookFixture.dll'
$response_path = Join-Path $output_path 'fixture.rsp'
$references = @('mscorlib.dll', 'System.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll') | ForEach-Object { Join-Path $managed_path $_ }
$references += Join-Path $core_path '0Harmony.dll'
foreach ($path in $references) { if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Dependency not found: $path" } }
$arguments = @('/nologo', '/target:library', '/langversion:7.3', '/nostdlib+', ('/out:"' + $fixture_path + '"'))
$arguments += @($references | ForEach-Object { '/reference:"' + $_ + '"' })
$arguments += '"' + (Join-Path $PSScriptRoot 'MissingHookFixture.cs') + '"'
[System.IO.File]::WriteAllLines($response_path, $arguments)
& dotnet $compiler_path ("@" + $response_path)
if ($LASTEXITCODE -ne 0) { throw 'Could not compile the missing-hook fixture.' }
$checker_path = Join-Path $project_root 'tools/HookCheck/HookCheck.csproj'
& dotnet restore $checker_path ("-p:TargetFramework=" + $framework) --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw 'Could not restore the checker.' }
$lines = @(& dotnet run --project $checker_path --configuration Release --no-restore --framework $framework ("-p:TargetFramework=" + $framework) -- $fixture_path $managed_path 2>&1)
$checker_exit = $LASTEXITCODE
$lines | ForEach-Object { Write-Output $_ }
if ($checker_exit -ne 1 -or ($lines -join "`n") -notmatch '__CupheadProtocolChecks_DeliberatelyMissingMethod__') { throw 'The checker did not reject the deliberate missing hook as expected.' }
$errors_found = @($lines | Where-Object { "$_".Contains('error: ') })
if ($errors_found.Count -ne 3 -or ($lines -join "`n") -notmatch 'AccessTools\.DeclaredField.*InheritedField' -or
    ($lines -join "`n") -notmatch 'AccessTools\.PropertySetter.*GetterOnly') {
    throw 'Expected exactly three failures including a declared-only field and a missing property setter.'
}
Write-Output 'PASS: HookCheck rejected all three broken targets and accepted both valid inherited lookups.'
exit 0
