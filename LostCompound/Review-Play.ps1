[CmdletBinding(DefaultParameterSetName = 'Number')]
param(
    [Parameter(Position = 0, ParameterSetName = 'Number')]
    [ValidateRange(1, 2147483647)][int]$Id,
    [Parameter(Mandatory, ParameterSetName = 'File')][string]$Path,
    [Parameter(Mandatory, ParameterSetName = 'List')][switch]$List,
    [ValidateRange(1, 2147483647)][int]$Fight
)

$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot 'LostCompound/bin/playtest-logs'
if (-not $Path) {
    $files = @(Get-ChildItem -LiteralPath $folder -Filter '*.jsonl' -File -ErrorAction SilentlyContinue |
        Where-Object { $_.BaseName -match '^\d+$' } | Sort-Object { [int]$_.BaseName })
    if ($List) {
        $files | ForEach-Object { '{0}  {1:yyyy-MM-dd HH:mm:ss}' -f $_.BaseName, $_.LastWriteTime }
        return
    }
    if ($Id) { $Path = Join-Path $folder ('{0:D3}.jsonl' -f $Id) }
    elseif ($files.Count) { $Path = $files[-1].FullName }
    else { throw '还没有编号记录。用 Play-Record.ps1 录制，或用 -Path 指定旧日志。' }
}

function Format-Time([long]$Milliseconds) {
    $span = [TimeSpan]::FromMilliseconds($Milliseconds)
    '{0:D2}:{1:D2}' -f [int][Math]::Floor($span.TotalMinutes), $span.Seconds
}

function Format-Uses($Items) {
    if (!$Items.Count) { return '—' }
    ($Items | Group-Object | ForEach-Object { "$($_.Name)×$($_.Count)" }) -join ' '
}

function New-Floor($Data, $Time) {
    [pscustomobject]@{
        Layer = $Data.layer; Start = $Time; End = $Time
        Battles = [Collections.Generic.List[object]]::new()
        Items = [Collections.Generic.List[string]]::new()
        Wait = 0L
    }
}

function Show-Review($Run, $Floors, $Result, $Version) {
    if (!$Floors.Count) { return }
    $battles = @($Floors | ForEach-Object { $_.Battles })
    $duration = $Floors[-1].End - $Floors[0].Start
    $rounds = ($battles | Measure-Object Rounds -Sum).Sum
    $combat = ($battles | Measure-Object Duration -Sum).Sum
    $wait = ($Floors | Measure-Object Wait -Sum).Sum
    $title = if ($Run) { "$($Run.difficulty)  种子 $($Run.seed)" } else { '独立战斗' }
    if ($Run.debug) { $title += '  调试' }
    if ($Run.resumed) { $title += '  续局' }
    ''
    "$title  $Result"
    '总计 {0}  等待输入 {1}  战斗 {2}  {3} 场 / {4} 回合' -f (Format-Time $duration), (Format-Time $wait), (Format-Time $combat), $battles.Count, [int]$rounds
    if ($Version -lt 2) { '旧记录只统计可识别的用药和道具，主动防御数据缺失。' }
    foreach ($floor in $Floors) {
        $turns = ($floor.Battles | Measure-Object Rounds -Sum).Sum
        $loss = ($floor.Battles | Measure-Object Loss -Sum).Sum
        '第 {0} 层  {1}  {2} 场 / {3} 回合  战斗净掉血 {4:F1}  使用 {5}' -f $floor.Layer, (Format-Time ($floor.End - $floor.Start)), $floor.Battles.Count, [int]$turns, [double]$loss, (Format-Uses $floor.Items)
    }
    if (!$battles.Count) { return }
    $selected = if ($Fight) { $battles | Where-Object Number -eq $Fight } else {
        $battles | Sort-Object Loss, Rounds -Descending | Select-Object -First 3
    }
    if (!$selected) { "本局没有第 $Fight 场战斗。"; return }
    if (!$Fight) { '按战斗净掉血排序（最多 3 场）' }
    foreach ($battle in $selected) {
        '  第 {0} 场  {1}  {2}  {3}  {4} 回合  HP {5:F1} → {6:F1}  最低记录 {7:F1}  使用 {8}' -f $battle.Number, $battle.Enemies, $battle.Result, (Format-Time $battle.Duration), $battle.Rounds, $battle.Initial, $battle.Hp, $battle.Minimum, (Format-Uses $battle.Items)
        if ($Version -ge 2) {
            '    防御 {0} 次  吸收 {1:F1}  到期 {2:F1}  战斗结束剩余 {3:F1}' -f $battle.Defenses, $battle.Absorbed, $battle.Expired, $battle.Left
        }
        if ($Fight) { $battle.Actions | ForEach-Object { "    $_" } }
    }
}

$run = $null
$floors = [Collections.Generic.List[object]]::new()
$floor = $null
$battle = $null
$version = 1
$waiting = $null
$hasPlay = $false
$outcomes = @{ death = '死亡'; clear = '通关'; saved_or_exited = '存档或退出' }
foreach ($line in [IO.File]::ReadLines((Resolve-Path -LiteralPath $Path).ProviderPath)) {
    if (!$line.Trim()) { continue }
    $event = $line | ConvertFrom-Json
    $data = $event.data
    $time = $event.ms
    $used = $null
    if ($floor) { $floor.End = $time }
    if ($battle) { $battle.Duration = $time - $battle.Start }
    switch ($event.type) {
        'SESSION_START' { $version = [int]$data.version }
        'RUN_START' {
            $hasPlay = $true
            Show-Review $run $floors '记录中断' $version
            $floors.Clear()
            $run = $data
            $floor = New-Floor $data $time
            $floors.Add($floor)
            $battle = $null
        }
        'LAYER_START' {
            $floor = New-Floor $data $time
            $floors.Add($floor)
        }
        'INPUT_WAIT' { $waiting = $time }
        'INPUT' {
            if ($floor -and $null -ne $waiting) { $floor.Wait += $time - $waiting }
            $waiting = $null
        }
        'BATTLE_START' {
            $hasPlay = $true
            if (!$floor) {
                $floor = New-Floor $data $time
                $floors.Add($floor)
            }
            $battle = [pscustomobject]@{
                Number = $data.fight; Enemies = $data.enemies.Name -join '、'; Result = '未结束'
                Start = $time; Duration = 0L; Rounds = 0
                Initial = $data.hp; Hp = $data.hp; Minimum = $data.hp; Loss = 0.0
                Defenses = 0; Absorbed = 0.0; Expired = 0.0; Left = 0.0
                Items = [Collections.Generic.List[string]]::new()
                Actions = [Collections.Generic.List[string]]::new()
            }
            $floor.Battles.Add($battle)
        }
        'ROUND' {
            $battle.Rounds = $data.round
            $battle.Hp = $data.hp
            $battle.Actions.Add(('第 {0} 回合  HP {1:F1}' -f $data.round, $data.hp))
        }
        'ATTACK' { $battle.Actions.Add('攻击') }
        'DEFEND' {
            $battle.Defenses++
            $battle.Actions.Add(('防御  主动盾 {0:F1}  总盾 {1:F1}' -f $data.remaining, $data.shield))
        }
        'DEFENSE_CHANGE' {
            $label = switch ($data.reason) {
                'absorbed' { $battle.Absorbed += $data.amount; '吸收' }
                'expired' { $battle.Expired += $data.amount; '到期' }
                'battle_end' { $battle.Left += $data.amount; '战斗结束剩余' }
            }
            $battle.Actions.Add(('{0} {1:F1}' -f $label, $data.amount))
        }
        'ITEM_USE' { $used = $data.Name }
        'LOG' {
            if ($version -lt 2) {
                if ($data -match '^=+你使用了(.+?)[!！]=+$') { $used = $Matches[1] }
                elseif ($data -match '^万能药让你恢复了') { $used = '万能药' }
            }
        }
        'BATTLE_END' {
            $battle.Rounds = $data.round
            $battle.Hp = $data.hp
            $battle.Result = if ($data.interrupted) { '中止' }
                elseif ($data.hp -le 0) { '战败' }
                elseif ($data.escaped) { '破窗' }
                elseif ($data.remaining -eq 0) { '胜利' }
                else { '结束' }
        }
        'RUN_END' {
            Show-Review $run $floors $outcomes[$data.result] $version
            $floors.Clear()
            $run = $null
            $floor = $null
            $battle = $null
        }
    }
    if ($used -and $floor) {
        $floor.Items.Add($used)
        if ($battle) {
            $battle.Items.Add($used)
            $battle.Actions.Add("使用 $used")
            if ($version -ge 2) { $battle.Hp = $data.hp }
        }
    }
    if ($battle) {
        $battle.Minimum = [Math]::Min([double]$battle.Minimum, [double]$battle.Hp)
        $battle.Loss = $battle.Initial - $battle.Hp
        if ($event.type -eq 'BATTLE_END') {
            $battle = $null
            if (!$run) {
                Show-Review $null $floors $floors[0].Battles[0].Result $version
                $floors.Clear()
                $floor = $null
            }
        }
    }
}
Show-Review $run $floors '记录未结束' $version
if (!$hasPlay) { '这份记录里没有对局或战斗。' }
