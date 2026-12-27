param([string]$SaveDirectory)

$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }

$game = Join-Path $PSScriptRoot 'LostCompound/bin/Debug/net10.0/LostCompound.dll'
if (-not (Test-Path -LiteralPath $game)) { throw 'Build LostCompound before launching terminal play.' }

if (-not $SaveDirectory) {
    . (Join-Path $PSScriptRoot 'Play-Number.ps1')
    $SaveDirectory = New-PlayNumber -Folder (Join-Path $PSScriptRoot 'LostCompound/bin/terminal-saves')
}
if ($SaveDirectory -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Use a save name with letters, digits, hyphens or underscores.' }
$savePath = Join-Path $PSScriptRoot "LostCompound/bin/terminal-saves/$SaveDirectory"
$previousSave = $env:LOSTCOMPOUND_TERMINAL_SAVE
try {
    $env:LOSTCOMPOUND_TERMINAL_SAVE = $savePath
    Write-Output "[SAVE] $SaveDirectory"
    & $dotnet $game
    exit $LASTEXITCODE
}
finally {
    $env:LOSTCOMPOUND_TERMINAL_SAVE = $previousSave
}
