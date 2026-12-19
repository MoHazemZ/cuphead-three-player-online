# PowerShell 7, Cuphead GOG 1.3.4 x64 / Unity 2017.4.9f1, compile both mod plugins from local dependencies.
param(
    [Parameter(Mandatory = $true)]
    [string] $GameDirectory
)
$ErrorActionPreference = 'Stop'
$project_root = Split-Path -Parent $PSScriptRoot
$game_path = (Resolve-Path -LiteralPath $GameDirectory).Path
$managed_path = Join-Path $game_path 'Cuphead_Data\Managed'
$core_path = Join-Path $game_path 'BepInEx\core'
$sdk_entries = @(& dotnet --list-sdks)
if ($LASTEXITCODE -ne 0 -or $sdk_entries.Count -eq 0) { throw 'Install a .NET SDK to build the plugins.' }
$sdk_match = [regex]::Match($sdk_entries[-1], '^(\S+)\s+\[(.+)\]$')
if (!$sdk_match.Success) { throw 'Could not determine the installed .NET SDK directory.' }
$compiler_path = Join-Path $sdk_match.Groups[2].Value ($sdk_match.Groups[1].Value + '\Roslyn\bincore\csc.dll')
if (!(Test-Path -LiteralPath $compiler_path)) { throw "C# compiler was not found at $compiler_path" }

$framework_names = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Xml.dll')
$game_names = @('Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', 'Rewired_Core.dll', 'UnityEngine.dll')
$unity_names = @(
    'CoreModule', 'AudioModule', 'IMGUIModule', 'UI', 'UIModule', 'TextRenderingModule',
    'AnimationModule', 'ParticleSystemModule', 'SpriteMaskModule', 'ScreenCaptureModule',
    'UnityWebRequestModule', 'Physics2DModule', 'ImageConversionModule', 'AssetBundleModule'
)
$reference_paths = @($framework_names + $game_names | ForEach-Object { Join-Path $managed_path $_ })
$reference_paths += @($unity_names | ForEach-Object { Join-Path $managed_path ("UnityEngine.$_.dll") })
$reference_paths += Join-Path $core_path 'BepInEx.dll'
$reference_paths += Join-Path $core_path '0Harmony.dll'
$compat_reference_paths = @($reference_paths) + (Join-Path $managed_path 'GalaxyCSharp.dll')
foreach ($path in $compat_reference_paths) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required local dependency was not found at $path" }
}
$dist_path = Join-Path $project_root 'dist'
$build_path = Join-Path $dist_path ('build-' + [guid]::NewGuid().ToString('N'))
$plugins_path = Join-Path $build_path 'BepInEx\plugins'
New-Item -ItemType Directory -Path $plugins_path -Force | Out-Null

function Build-Plugin {
    param([string] $AssemblyName, [string[]] $Sources, [string[]] $References)
    $output_path = Join-Path $plugins_path ($AssemblyName + '.dll')
    $response_path = Join-Path $build_path ($AssemblyName + '.rsp')
    $arguments = @('/nologo', '/target:library', '/optimize+', '/langversion:7.3', '/nostdlib+')
    $arguments += '/out:"' + $output_path + '"'
    $arguments += @($References | ForEach-Object { '/reference:"' + $_ + '"' })
    $arguments += @($Sources | ForEach-Object { '"' + $_ + '"' })
    [System.IO.File]::WriteAllLines($response_path, $arguments)
    & dotnet $compiler_path ("@" + $response_path)
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed for $AssemblyName" }
}

$sources = @(Get-ChildItem -LiteralPath (Join-Path $project_root 'src') -Recurse -Filter '*.cs' -File | ForEach-Object FullName)
Build-Plugin -AssemblyName 'CupheadOnline3P' -Sources $sources -References $reference_paths
Build-Plugin -AssemblyName 'CupheadGogCompat' -Sources @((Join-Path $project_root 'compat\CupheadGogCompat.cs')) -References $compat_reference_paths

# Check both compiled plugins before copying assets or opening the release archive.
$hookcheck_project = Join-Path $project_root 'tools\HookCheck\HookCheck.csproj'
if (!(Test-Path -LiteralPath $hookcheck_project -PathType Leaf)) { throw "Hook checker project was not found at $hookcheck_project" }
$sdk_major = [int]($sdk_match.Groups[1].Value.Split('.')[0])
if ($sdk_major -lt 8) { throw 'Install .NET SDK 8 or newer to run the game hook checker.' }
$hookcheck_framework = "net$sdk_major.0"
Write-Output 'Checking compiled Harmony targets and reflected game members...'
& dotnet restore $hookcheck_project ("-p:TargetFramework=" + $hookcheck_framework) --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw 'Could not restore the hook checker dependency; the plugin-update archive was not created.' }
foreach ($plugin_name in @('CupheadOnline3P.dll', 'CupheadGogCompat.dll')) {
    $plugin_path = Join-Path $plugins_path $plugin_name
    Write-Output "Checking $plugin_name"
    & dotnet run --project $hookcheck_project --configuration Release --no-restore --framework $hookcheck_framework ("-p:TargetFramework=" + $hookcheck_framework) -- $plugin_path $managed_path
    if ($LASTEXITCODE -ne 0) { throw "Game hook validation failed for $plugin_name. The plugin-update archive was not created. Check the missing members above and use the compatible game build." }
}

Copy-Item -LiteralPath (Join-Path $project_root 'assets\CupheadOnline3P') -Destination $plugins_path -Recurse
foreach ($name in @('USER-GUIDE.txt', 'LICENSE', 'THIRD_PARTY_NOTICES.md')) {
    Copy-Item -LiteralPath (Join-Path $project_root $name) -Destination $build_path
}
Copy-Item -LiteralPath (Join-Path $project_root 'licenses') -Destination $build_path -Recurse
$version_text = Get-Content -LiteralPath (Join-Path $project_root 'src\Plugin.cs') -Raw
$version_match = [regex]::Match($version_text, 'public const string Version = "([^"]+)"')
if (!$version_match.Success) { throw 'Plugin version was not found.' }
$archive_path = Join-Path $dist_path ("Cuphead-3P-" + $version_match.Groups[1].Value + '-Plugin-Update.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
$package_path = Join-Path $build_path 'package.zip'
$package_entries = @(Get-ChildItem -LiteralPath $build_path | Where-Object { $_.Name -notlike '*.rsp' })
$archive = [System.IO.Compression.ZipFile]::Open($package_path, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($entry in $package_entries) {
        $files = @($entry)
        if ($entry.PSIsContainer) { $files = @(Get-ChildItem -LiteralPath $entry.FullName -Recurse -File) }
        foreach ($file in $files) {
            $relative_path = $file.FullName.Substring($build_path.Length + 1).Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $relative_path) | Out-Null
        }
    }
}
finally { $archive.Dispose() }
Move-Item -LiteralPath $package_path -Destination $archive_path -Force
Write-Output "Built $archive_path"
