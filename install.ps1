[CmdletBinding(SupportsShouldProcess)]
param([string]$GameDir)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GameDirectory.ps1')
$game = Resolve-WhatIfGameDir -GameDir $GameDir
$info = Get-Content -Raw -LiteralPath (Join-Path $game 'release_info.json') | ConvertFrom-Json
if ($info.version -ne 'v0.115.0') { throw 'Only Slay the Spire 2 v0.115.0 is supported.' }
if (Get-Process -Name SlayTheSpire2 -ErrorAction SilentlyContinue) { throw 'Close the game first.' }
$source = Join-Path $PSScriptRoot 'out\WhatIf'
$files = 'WhatIf.json','WhatIf.dll','LICENSE'
foreach ($name in $files) {
    if (!(Test-Path -LiteralPath (Join-Path $source $name) -PathType Leaf)) { throw 'Run build.ps1 first.' }
}
$mods = Join-Path $game 'mods'
$dest = Join-Path $mods 'WhatIf'
if (Test-Path -LiteralPath $dest) {
    if ($WhatIfPreference) {
        Write-Warning "Existing installation at '$dest'. Move it outside mods before installing WhatIf."
        return
    }
    throw "Existing installation at '$dest'. Move it outside mods before installing WhatIf."
}
if ($PSCmdlet.ShouldProcess($dest,'Install WhatIf')) {
    [IO.Directory]::CreateDirectory($mods) | Out-Null
    $staging = Join-Path $mods ("WhatIf-" + [guid]::NewGuid().ToString("N"))
    [IO.Directory]::CreateDirectory($staging) | Out-Null
    foreach ($name in $files) {
        $src = Join-Path $source $name
        $copy = Join-Path $staging $name
        [IO.File]::Copy($src,$copy,$false)
        if ((Get-FileHash -LiteralPath $src).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) { throw "Copy failed: $name" }
    }
    [IO.Directory]::Move($staging,$dest)
    Write-Host "Installed WhatIf in $dest"
}
