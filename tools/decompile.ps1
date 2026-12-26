# Decompile or inspect Wobbly Life managed assemblies into local/decompiled/ (gitignored).
#
# Examples:
#   pwsh tools/decompile.ps1 -Assembly Game.dll                       # full project into local/decompiled/Game/
#   pwsh tools/decompile.ps1 -Assembly Assembly-CSharp.dll            # full project into local/decompiled/Assembly-CSharp/
#   pwsh tools/decompile.ps1 -Assembly ModWobblyLife.dll              # inspect built-in modding API
#   pwsh tools/decompile.ps1 -Assembly Game.dll -ListTypes -Filter Job
#   pwsh tools/decompile.ps1 -Assembly Game.dll -Type PlayerCharacter
param(
    [string]$Assembly = 'Game.dll',
    [string]$Type,
    [switch]$ListTypes,
    [string]$Filter,
    [string]$GameDir = $(if ($env:WOBBLY_GAME_DIR) { $env:WOBBLY_GAME_DIR } else { 'D:\SteamLibrary\steamapps\common\Wobbly Life' }),
    [string]$IlspyPath = $(if ($env:ILSPYCMD_PATH) { $env:ILSPYCMD_PATH } else { 'C:\Users\gurva\Documents\GitHub\spamgg\tools\local\ilspycmd.exe' })
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$managedDir = Join-Path $GameDir 'Wobbly Life_Data\Managed'

if (!(Test-Path $IlspyPath)) {
    throw "ilspycmd not found at '$IlspyPath'. Set ILSPYCMD_PATH to your ilspycmd.exe."
}

$dll = Join-Path $managedDir $Assembly
if (!(Test-Path $dll)) {
    throw "Game assembly not found at '$dll'. Set WOBBLY_GAME_DIR to your Wobbly Life install folder."
}

if ($ListTypes) {
    $lines = & $IlspyPath --disable-updatecheck -l c,i,s,e -r $managedDir $dll
    if ($LASTEXITCODE) { throw "Listing types failed for $Assembly" }
    if ($Filter) {
        $lines | Where-Object { $_ -match $Filter }
    } else {
        $lines
    }
    return
}

$outRoot = Join-Path $repo 'local\decompiled'
New-Item -ItemType Directory -Force -Path $outRoot | Out-Null

if ($Type) {
    $typesDir = Join-Path $outRoot 'types'
    New-Item -ItemType Directory -Force -Path $typesDir | Out-Null
    $safeName = $Type -replace '[^A-Za-z0-9_.-]', '_'
    $dest = Join-Path $typesDir "$safeName.cs"
    & $IlspyPath --disable-updatecheck -r $managedDir -t $Type $dll | Set-Content -Encoding utf8 $dest
    if ($LASTEXITCODE) { throw "Decompilation failed for $Type in $Assembly" }
    Write-Host "Wrote $dest"
} else {
    $asmName = [IO.Path]::GetFileNameWithoutExtension($Assembly)
    $dest = Join-Path $outRoot $asmName
    & $IlspyPath --disable-updatecheck -r $managedDir -p -o $dest $dll
    if ($LASTEXITCODE) { throw "Decompilation failed for $Assembly" }
    Write-Host "Wrote project to $dest"
}
