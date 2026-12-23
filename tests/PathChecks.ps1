# Exercise path resolution without installing anything or changing the user's registry.
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
. (Join-Path $project 'GameDirectory.ps1')

function Assert-NodeRewindPathError([scriptblock]$Action, [string]$Expected) {
    try { & $Action | Out-Null }
    catch {
        if ($_.Exception.Message -like $Expected) { return }
        throw
    }
    throw "Expected path resolution failure: $Expected"
}

function New-NodeRewindTestGame([string]$Library) {
    $apps = Join-Path $Library 'steamapps'
    $folder = Join-Path $apps 'common\Test Game [1]'
    $bin = Join-Path $folder 'data_sts2_windows_x86_64'
    [void][IO.Directory]::CreateDirectory($bin)
    [IO.File]::WriteAllText((Join-Path $apps 'appmanifest_2868840.acf'), '"installdir"  "Test Game [1]"')
    [IO.File]::WriteAllText((Join-Path $folder 'release_info.json'), '{"version":"v0.115.0"}')
    [IO.File]::WriteAllText((Join-Path $bin 'sts2.dll'), '')
    return $folder
}

$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$root = Join-Path $temp ('NodeRewind-paths-' + [guid]::NewGuid().ToString('N'))
$original = $env:STS2_GAME_DIR
[void][IO.Directory]::CreateDirectory($root)
Push-Location -LiteralPath $root
try {
    $env:STS2_GAME_DIR = $null
    $steam = Join-Path $root 'Test Steam'
    $apps = Join-Path $steam 'steamapps'
    [void][IO.Directory]::CreateDirectory($apps)
    $library = Join-Path $root ('Other library ' + [char]0x6E38 + [char]0x620F)
    $offline = Join-Path $root 'Unmounted'
    $paths = foreach ($item in $offline, $steam, $library) {
        '"path"  "' + $item.Replace('\','\\') + '"'
    }
    [IO.File]::WriteAllLines((Join-Path $apps 'libraryfolders.vdf'),[string[]]$paths)
    Assert-NodeRewindPathError { Resolve-NodeRewindGameDir -SteamRoots @($steam) } '*not found*'
    $other = New-NodeRewindTestGame $library
    if ((Resolve-NodeRewindGameDir -SteamRoots @($steam,$steam)) -ne $other) { throw 'Secondary library resolution' }
    $primary = New-NodeRewindTestGame $steam
    Assert-NodeRewindPathError { Resolve-NodeRewindGameDir -SteamRoots @($steam) } '*Multiple game installations*'
    $env:STS2_GAME_DIR = $other
    if ((Resolve-NodeRewindGameDir -SteamRoots @($steam)) -ne $other) { throw 'Environment override' }
    if ((Resolve-NodeRewindGameDir -GameDir '.\Test Steam\steamapps\common\Test Game [1]') -ne $primary) {
        throw 'Explicit relative override'
    }
    Assert-NodeRewindPathError { Resolve-NodeRewindGameDir -GameDir $apps } '*Invalid game directory*'
    Write-Output 'PASS game directory discovery and overrides'
}
finally {
    $env:STS2_GAME_DIR = $original
    Pop-Location
    $actual = (Resolve-Path -LiteralPath $root).ProviderPath
    if ($actual -eq $root -and (Split-Path -Leaf $actual) -match '^NodeRewind-paths-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
