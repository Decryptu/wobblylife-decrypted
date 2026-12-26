# Build and deploy WobblyLifeDecrypted BepInEx plugin (and optionally wobbly_life.apworld).
#
# Examples:
#   pwsh tools/deploy_mod.ps1
#   pwsh tools/deploy_mod.ps1 -DeployApworld
param(
    [string]$GameDir = $(if ($env:WOBBLY_GAME_DIR) { $env:WOBBLY_GAME_DIR } else { 'D:\SteamLibrary\steamapps\common\Wobbly Life' }),
    [string]$ArchipelagoDir = $(if ($env:ARCHIPELAGO_DIR) { $env:ARCHIPELAGO_DIR } else { 'C:\ProgramData\Archipelago' }),
    [switch]$DeployApworld
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$csproj = Join-Path $repo 'mod\WobblyLifeDecrypted.csproj'

dotnet build $csproj -c Release -p:GameDir="$GameDir"
if ($LASTEXITCODE) { throw "dotnet build failed." }

$buildOut = Join-Path $repo 'mod\bin\Release\netstandard2.1'
$pluginDir = Join-Path $GameDir 'BepInEx\plugins\WobblyLifeDecrypted'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null

$filesToCopy = @(
    'WobblyLifeDecrypted.dll',
    'Archipelago.MultiClient.Net.dll',
    'websocket-sharp.dll'
)

foreach ($f in $filesToCopy) {
    $src = Join-Path $buildOut $f
    if (Test-Path $src) {
        Copy-Item $src (Join-Path $pluginDir $f) -Force
        Write-Host "Deployed $f -> $pluginDir"
    }
}

if ($DeployApworld) {
    python (Join-Path $repo 'tools\build_apworld.py')
    if ($LASTEXITCODE) { throw "build_apworld.py failed." }
    $apworldSrc = Join-Path $repo 'dist\wobbly_life.apworld'
    $customWorlds = Join-Path $ArchipelagoDir 'custom_worlds'
    New-Item -ItemType Directory -Force -Path $customWorlds | Out-Null
    Copy-Item $apworldSrc (Join-Path $customWorlds 'wobbly_life.apworld') -Force
    Write-Host "Deployed wobbly_life.apworld -> $customWorlds"
}
