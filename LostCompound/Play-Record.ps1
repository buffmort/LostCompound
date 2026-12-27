param()

$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }
$project = Join-Path $PSScriptRoot 'LostCompound/LostCompound.csproj'
& $dotnet build $project
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$game = Join-Path $PSScriptRoot 'LostCompound/bin/Debug/net10.0/LostCompound.dll'
$folder = Join-Path $PSScriptRoot 'LostCompound/bin/playtest-logs'
. (Join-Path $PSScriptRoot 'Play-Number.ps1')
$log = New-PlayNumber -Folder $folder -Extension '.jsonl'
$previousLog = $env:LOSTCOMPOUND_PLAYTEST_LOG
try {
    $env:LOSTCOMPOUND_PLAYTEST_LOG = $log
    try {
        if ([Console]::WindowWidth -lt 140) { [Console]::SetWindowSize(140, 45) }
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    } catch { }
    Write-Host "Recording to: $log"
    & $dotnet $game
    if ($LASTEXITCODE -ne 0) { throw "Game exited with code $LASTEXITCODE." }
}
finally {
    $env:LOSTCOMPOUND_PLAYTEST_LOG = $previousLog
    Write-Host "Playtest log: $log"
}
