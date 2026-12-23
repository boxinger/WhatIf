param(
    [string]$GameDir,
    [switch]$Test,
    [switch]$Pack
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GameDirectory.ps1')
$GameDir = Resolve-WhatIfGameDir -GameDir $GameDir
$srcDir = Join-Path $PSScriptRoot 'src'
$manifest = Join-Path $PSScriptRoot 'WhatIf.json'
$output = Join-Path $PSScriptRoot 'out'
$bin = Join-Path $GameDir 'data_sts2_windows_x86_64'
$release = Get-Content -Raw -LiteralPath (Join-Path $GameDir 'release_info.json') | ConvertFrom-Json
if ($release.version -ne 'v0.115.0') { throw "Unsupported game version $($release.version)" }
# Compile offline against the game's own .NET 9 runtime, including on SDK 8.
$sdk = dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 8 } | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install .NET SDK 8 or later.' }
$compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$stage = Join-Path $output 'WhatIf'
[IO.Directory]::CreateDirectory($stage) | Out-Null
$common = @('/nologo','/nostdlib+','/nullable:enable','/langversion:12','/deterministic+','/optimize+','/utf8output')
$refs = Get-ChildItem -LiteralPath $bin -File | Where-Object { $_.Name -match '^(System(\..*)?|mscorlib|netstandard|sts2|GodotSharp|0Harmony)\.dll$' -and $_.Name -notmatch '\.Native\.' } | ForEach-Object { "/reference:$($_.FullName)" }
$src = @((Get-ChildItem -LiteralPath $srcDir -Recurse -Filter '*.cs').FullName)
dotnet $compiler @common /define:OFFLINE /target:library "/out:$stage\WhatIf.dll" @refs @src
if ($LASTEXITCODE) { throw 'Compilation failed' }
Copy-Item -LiteralPath $manifest -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination $stage -Force
if ($Test) {
    & (Join-Path $PSScriptRoot 'tests\PathChecks.ps1')
    $testDirs = @((Join-Path $srcDir 'Core'), (Join-Path $PSScriptRoot 'tests'))
    $tests = (Get-ChildItem -LiteralPath $testDirs -Filter '*.cs').FullName
    $testAssembly = Join-Path $output 'Tests.dll'
    dotnet $compiler @common /target:exe "/out:$testAssembly" @refs @tests
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    dotnet exec --runtimeconfig "$bin\sts2.runtimeconfig.json" --depsfile "$bin\sts2.deps.json" $testAssembly "$stage\WhatIf.dll"
    if ($LASTEXITCODE) { throw 'Test failure' }
}
if ($Pack) {
    $packageFiles = 'WhatIf.dll','WhatIf.json','LICENSE'
    $ship = @(Get-ChildItem -LiteralPath $stage -Force)
    if ($ship.Count -ne $packageFiles.Count -or ($ship | Where-Object {
        $_.PSIsContainer -or $_.Name -cnotin $packageFiles -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
    })) {
        throw 'Unexpected files in package staging directory'
    }

    # Steam uploads the entire content folder. Never ship or delete unrelated files.
    $workshop = Join-Path $PSScriptRoot 'workshop'
    $content = Join-Path $workshop 'content'
    foreach ($dir in $workshop, $content) {
        $folder = [IO.Directory]::CreateDirectory($dir)
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Workshop directory must not be a link: $dir"
        }
    }
    foreach ($item in Get-ChildItem -LiteralPath $content -Force) {
        if ($item.PSIsContainer -or $item.Name -cnotin $packageFiles -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected Workshop content. Move it outside the upload folder: $($item.FullName)"
        }
    }
    $version = (Get-Content -Raw -Encoding UTF8 -LiteralPath $manifest | ConvertFrom-Json).version
    Compress-Archive -LiteralPath $stage -DestinationPath (Join-Path $output "WhatIf-$version.zip") -Force
    Copy-Item -LiteralPath $ship.FullName -Destination $content -Force
    Write-Host "Prepared Steam Workshop files in $content"
}
Write-Host "Built WhatIf for $($release.version) in $stage"


