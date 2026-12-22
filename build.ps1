param(
    [string]$GameDir = 'D:\Steam\App\steamapps\common\Slay the Spire 2',
    [switch]$Test,
    [switch]$Pack
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$bin = Join-Path $GameDir 'data_sts2_windows_x86_64'
$release = Get-Content -Raw -LiteralPath (Join-Path $GameDir 'release_info.json') | ConvertFrom-Json
if ($release.version -ne 'v0.115.0') { throw "Unsupported game version $($release.version)" }
# Compile offline against the game's own .NET 9 runtime, including on SDK 8.
$sdk = dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 8 } | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install .NET SDK 8 or later.' }
$compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$stage = Join-Path $PSScriptRoot 'out\NodeRewind'
[IO.Directory]::CreateDirectory($stage) | Out-Null
$common = @('/nologo','/nostdlib+','/nullable:enable','/langversion:12','/deterministic+','/optimize+','/utf8output')
$refs = Get-ChildItem -LiteralPath $bin -File | Where-Object { $_.Name -match '^(System(\..*)?|mscorlib|netstandard|sts2|GodotSharp|0Harmony)\.dll$' -and $_.Name -notmatch '\.Native\.' } | ForEach-Object { "/reference:$($_.FullName)" }
$src = @((Get-ChildItem -LiteralPath .\src -Recurse -Filter '*.cs').FullName)
dotnet $compiler @common /define:OFFLINE /target:library "/out:$stage\NodeRewind.dll" @refs @src
if ($LASTEXITCODE) { throw 'Compilation failed' }
Copy-Item -LiteralPath .\NodeRewind.json -Destination $stage -Force
if ($Test) {
    $tests = (Get-ChildItem .\src\Core,.\tests -Filter '*.cs').FullName
    dotnet $compiler @common /target:exe /out:out\Tests.dll @refs @tests
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    dotnet exec --runtimeconfig "$bin\sts2.runtimeconfig.json" --depsfile "$bin\sts2.deps.json" out\Tests.dll "$stage\NodeRewind.dll"
    if ($LASTEXITCODE) { throw 'Test failure' }
}
if ($Pack) {
    $ship = @(Get-ChildItem -LiteralPath $stage -Force)
    if ($ship.Count -ne 2 -or ($ship | Where-Object { $_.Name -notin 'NodeRewind.dll','NodeRewind.json' })) {
        throw 'Unexpected files in package staging directory'
    }
    $version = (Get-Content -Raw -LiteralPath .\NodeRewind.json | ConvertFrom-Json).version
    Compress-Archive -LiteralPath $stage -DestinationPath ".\out\NodeRewind-$version.zip" -Force
}
Write-Host "Built $stage for $($release.version)"


