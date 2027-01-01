# Run in a fresh PowerShell 7 process with output redirected to exercise line input.
param([string]$Assembly = "$PSScriptRoot/LostCompound/bin/layout-check/LostCompound.dll")
$ErrorActionPreference = 'Stop'
if (![Console]::IsOutputRedirected -and ![Console]::IsInputRedirected) {
    $result = & pwsh -NoProfile -File $PSCommandPath -Assembly $Assembly
    $result
    exit $LASTEXITCODE
}
Add-Type -Path $Assembly
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$oldOutput = [Console]::Out
$oldInput = [Console]::In
$writer = [IO.StringWriter]::new()
[Console]::SetOut($writer)
try {
    [LostCompound.Save.Profile]::Current.Settings.DamagePreview = $true
    foreach ($dim in @(@(152,34),@(100,25),@(80,20),@(80,15))) {
        $writer.GetStringBuilder().Clear() | Out-Null
        $p = [LostCompound.Tools.Players.Player]::new()
        $p.Inventory.Add([LostCompound.Items.Consumables.Medicine]::new(1))
        $screen = [LostCompound.UI.ConsoleScreen]::new(15,58,$dim[0],$dim[1])
        $p.GetType().GetField('_screen',$flags).SetValue($p,$screen)
        $m = [Collections.Generic.List[LostCompound.Monsters.Monster]]::new()
        $m.Add([LostCompound.Monsters.Normal.Skeleton]::new())
        $m.Add([LostCompound.Monsters.Normal.RustedGolem]::new())
        $screen.Install()
        $trim = $screen.GetType().GetMethod('KeepBattleRound',$flags)
        $capture = $screen.GetType().GetMethod('CaptureLog',$flags)
        $screen.AppendLog('第 9 回合')
        $screen.AppendLog('第 10 回合')
        $screen.AppendLog('盾 -3')
        $trim.Invoke($screen,@(10))
        $rows = $capture.Invoke($screen,@())
        if ($rows -contains '第 9 回合' -or $rows[-1] -ne '盾 -3') { throw "battle log trim $dim" }
        $trim.Invoke($screen,@(11))
        if (($capture.Invoke($screen,@()) -join '|') -ne ($rows -join '|')) { throw "missing header $dim" }
        $screen.ClearLog()
        $screen.DrawMap("+----+`n| *  |`n+----+")
        $normalMap = $screen.MapRows
        $screen.DrawBuffs('锈蚀 · DEF -3', [Nullable[bool][]]@($true))
        if ($screen.MapRows -ge $normalMap -or $screen.MapRows -lt 3) { throw "buff map $dim" }
        $screen.DrawBuffs('')
        if ($screen.MapRows -ne $normalMap -or $screen.EnemyRows -ne 0) { throw "empty sections $dim" }
        $p.SetInBattle($true)
        $screen.AppendLog('===== 第 1 回合 =====')
        [Console]::SetIn([IO.StringReader]::new("3`n-1`n1`n-1`n2`n"))
        $p.OnPlayerTurn($m,0)
        $rows = @{}
        foreach ($match in [regex]::Matches($writer.ToString(),"\x1b\[(\d+);1H([^\x1b]+)")) {
            $rows[[int]$match.Groups[1].Value] = $match.Groups[2].Value
        }
        $top = $screen.GetType().GetProperty('InputBoxTop',$flags)
        $move = $screen.GetType().GetMethod('MoveGrid',[Reflection.BindingFlags]'Static,NonPublic')
        if ($move.Invoke($null,@(0,[ConsoleKey]::DownArrow,7)) -ne 3 -or
            $move.Invoke($null,@(3,[ConsoleKey]::DownArrow,7)) -ne 6 -or
            $move.Invoke($null,@(2,[ConsoleKey]::RightArrow,7)) -ne 2 -or
            $move.Invoke($null,@(6,[ConsoleKey]::UpArrow,7)) -ne 3 -or
            $writer.ToString() -notmatch "敌方生命") { throw "battle grid $dim" }
        $oldOutput.WriteLine("PASS battle grid $dim")
        $action = $top.GetValue($screen)
        if ($screen.TotalRows -gt $dim[1] -or $rows[$action] -notmatch '行动' -or
            $rows[$dim[1]-1] -notmatch '>' -or $rows[2] -notmatch '骷髅.*普攻' -or
            $rows[3] -notmatch '锈铁傀儡.*锈蚀.*普攻' -or $p.Shield -le 0) { throw "layout $dim" }
        $log = $screen.GetType().GetMethod('CaptureLog',$flags).Invoke($screen,$null) -join ' '
        if ($log -match '选择攻击目标|选择道具|请选择操作' -or
            ($screen.LogRows -ge 2 -and $log -notmatch '第 1 回合')) { throw "history $dim $log" }
        $m.RemoveAt(1)
        [Console]::SetIn([IO.StringReader]::new("2`n"))
        $p.OnPlayerTurn($m,0)
        if ($top.GetValue($screen) -ne $action) { throw "action moved $dim" }
        $p.SetInBattle($false)
        if ($top.GetValue($screen) -ne $dim[1]-2) { throw "exploration $dim" }
        $screen.SetLogTitle("探索")
        $actions = $screen.GetType().GetMethod('SetBattleLayout',$flags)
        $actions.Invoke($screen,@(0,[string[]]@('[W] 上','[1] 背包   [2] 合成','[0] 退出')))
        $mapKey = $p.GetType().GetMethod('MapCommand',[Reflection.BindingFlags]'Static,NonPublic')
        $commands = foreach ($key in 'w','S','a','D','0','1','2','3','4','5','9','127','01','R','E') {
            $mapKey.Invoke($null,@($key))
        }
        if (($commands -join ',') -ne '0,1,2,3,4,5,6,7,8,,9,127,5,10,12') { throw "map keys $commands" }
        $width = $screen.GetType().GetMethod('DisplayWidth',[Reflection.BindingFlags]'Static,NonPublic')
        $screen.ClearLog()
        $screen.AppendLog("获得 玻璃罐 x2")
        [Console]::SetIn([IO.StringReader]::new("1`n"))
        $read = $p.GetType().GetMethod('ReadSupplyChoice',$flags)
        $options = [string[]]@("起点补给","1. 冶金  金属×4 木头×3 白磷×2  ·  下场战斗 易伤 ×3（整场）","2. 医疗  药×2 水瓶×2 红磷×2","3. 赌博  咖啡×1 变量 i×1","0. 放弃补给  本局 STR +0.3")
        if ($read.Invoke($p,(,$options)) -ne "1") { throw "choice $dim" }
        $screen.AppendLog("获得 木头 x1")
        $frame = @{}
        foreach ($write in [regex]::Matches($writer.ToString(),"\x1b\[(\d+);(\d+)H([^\x1b]+)")) {
            $row = [int]$write.Groups[1].Value
            $col = [int]$write.Groups[2].Value
            $content = $write.Groups[3].Value
            if ($row -gt $dim[1] -or ($col - 1 + $width.Invoke($null,@($content))) -gt $dim[0]) { throw "overflow $dim $row/$col" }
            $frame["$row/$col"] = $content
        }
        $right = $screen.LeftWidth + 2
        if ($frame['1/1'] -notmatch '探索' -or $frame["1/$right"] -notmatch '角色' -or
            $frame["3/$right"] -notmatch 'HP' -or $frame["7/$right"] -notmatch '地图' -or
            ($frame.Values -join '') -match '状态效果|[┌┐└┘│]' -or
            $frame["$($dim[1]-1)/1"] -notmatch '>') { throw "exploration frame $dim" }
        if ($frame["$($screen.LogRows + 1)/1"] -notmatch '获得 木头' -or
            $frame["$($screen.LogRows)/1"] -notmatch '获得 玻璃罐' -or
            ($frame.Values -join '') -match '起点补给|道具编号|1\. 木头') { throw "supply log $dim" }
        $oldOutput.WriteLine("PASS supply log $dim")
        $oldOutput.WriteLine("PASS map and status $dim")
        $screen.Uninstall()
        $oldOutput.WriteLine("PASS layout $dim")
    }
} finally {
    [Console]::SetIn($oldInput)
    [Console]::SetOut($oldOutput)
}
