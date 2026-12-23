# Shared by build.ps1 and install.ps1. Registry and Steam metadata are read-only.
function Get-NodeRewindSteamRoots {
    $locations = @(
        @{ Hive = [Microsoft.Win32.Registry]::CurrentUser; Key = 'Software\Valve\Steam'; Value = 'SteamPath' }
        @{ Hive = [Microsoft.Win32.Registry]::LocalMachine; Key = 'SOFTWARE\WOW6432Node\Valve\Steam'; Value = 'InstallPath' }
        @{ Hive = [Microsoft.Win32.Registry]::LocalMachine; Key = 'SOFTWARE\Valve\Steam'; Value = 'InstallPath' }
    )
    foreach ($location in $locations) {
        $key = $null
        try {
            $key = $location.Hive.OpenSubKey($location.Key)
            if ($key) { $key.GetValue($location.Value) }
        } catch {
            Write-Verbose "Cannot read Steam registry settings: $_"
        } finally {
            if ($key) { $key.Dispose() }
        }
    }
}

function Get-NodeRewindLibraries([string[]]$SteamRoots) {
    foreach ($root in $SteamRoots) {
        if (![IO.Directory]::Exists($root)) { continue }
        $root
        $vdf = [IO.Path]::Combine($root, 'steamapps', 'libraryfolders.vdf')
        if (![IO.File]::Exists($vdf)) { continue }
        foreach ($line in [IO.File]::ReadAllLines($vdf)) {
            if ($line -match '^\s*"path"\s+"([^"]+)"') {
                $library = $Matches[1].Replace('\\', '\')
                # Steam may still list drives that are no longer mounted.
                if ([IO.Directory]::Exists($library)) { $library }
            }
        }
    }
}

function Test-NodeRewindGameFolder([string]$Folder) {
    return [IO.File]::Exists([IO.Path]::Combine($Folder, 'release_info.json')) -and
        [IO.File]::Exists([IO.Path]::Combine($Folder, 'data_sts2_windows_x86_64', 'sts2.dll'))
}

function Resolve-NodeRewindGameDir([string]$GameDir, [string[]]$SteamRoots) {
    if ([string]::IsNullOrWhiteSpace($GameDir)) { $GameDir = $env:STS2_GAME_DIR }
    if (![string]::IsNullOrWhiteSpace($GameDir)) {
        # Resolve relative overrides from the caller's working directory.
        $folder = (Resolve-Path -LiteralPath $GameDir -ErrorAction Stop).ProviderPath
        if (!(Test-NodeRewindGameFolder $folder)) {
            throw "Invalid game directory '$GameDir'. Expected release_info.json and data_sts2_windows_x86_64\sts2.dll."
        }
        return $folder
    }

    if (!$PSBoundParameters.ContainsKey('SteamRoots')) { $SteamRoots = @(Get-NodeRewindSteamRoots) }
    $found = foreach ($library in Get-NodeRewindLibraries $SteamRoots) {
        $apps = [IO.Path]::Combine($library, 'steamapps')
        $manifest = [IO.Path]::Combine($apps, 'appmanifest_2868840.acf')
        if (![IO.File]::Exists($manifest)) { continue }
        foreach ($line in [IO.File]::ReadAllLines($manifest)) {
            if ($line -match '^\s*"installdir"\s+"([^"\\/]+)"') {
                $name = $Matches[1]
                if ($name -in '.', '..' -or $name.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) { break }
                $folder = [IO.Path]::Combine($apps, 'common', $name)
                if (Test-NodeRewindGameFolder $folder) { [IO.Path]::GetFullPath($folder) }
                break
            }
        }
    }
    $choices = @($found | Sort-Object -Unique)
    if ($choices.Count -eq 1) { return $choices[0] }
    $hint = 'Pass -GameDir or set STS2_GAME_DIR to the game folder.'
    if ($choices.Count -eq 0) { throw "Slay the Spire 2 was not found in Steam. $hint" }
    throw "Multiple game installations found ($($choices -join ', ')). $hint"
}
