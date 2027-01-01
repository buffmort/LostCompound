# Run in a fresh PowerShell 7 process. Never write the player's real profile.
param([string]$Assembly = "$PSScriptRoot/LostCompound/bin/layout-check/LostCompound.dll")
$ErrorActionPreference = 'Stop'
$env:LOSTCOMPOUND_TERMINAL_SAVE = Join-Path $PSScriptRoot ("LostCompound/bin/check-" + [guid]::NewGuid())
Add-Type -Path $Assembly
$profile = [LostCompound.Save.Profile]
if ([LostCompound.Save.SaveFile]::DirectoryPath -ne $env:LOSTCOMPOUND_TERMINAL_SAVE) { throw 'save isolation' }
$monster = [LostCompound.Monsters.Monster]
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$recall = $monster.Assembly.GetType('LostCompound.Tools.HybertyDialogue').GetMethod('Recall',$static)
$writer = [Console]::Out
function Confirm-Rule($ok,$label) {
    if (!$ok) { throw $label }
    $writer.WriteLine("PASS $label")
}
function Set-Allies($actor,[LostCompound.Monsters.Monster[]]$team) {
    $monster.GetProperty('BattleAllies').SetValue($actor,$team)
}
try {
    $log = [IO.StringWriter]::new()
    [Console]::SetOut($log)
    [Console]::SetIn([IO.StringReader]::new("1`n" * 60))
    foreach ($case in @(
        @('Normal',1,0,1),@('Normal',2,2,1),@('Normal',3,4,1),
        @('Hard',1,5,1),@('Hard',2,5,1),@('Fatal',1,5,1),@('Fatal',4,5,1)
    )) {
        $mode,$layer,$clears,$expected = $case
        [LostCompound.Tools.Difficulty]::StartRun($mode)
        [LostCompound.Tools.GameProgress]::Restore($layer,10,1)
        $profile::Current.Clears = $clears
        $room = [LostCompound.Rooms.Types.StartRoom]::new([LostCompound.MapEnvironment.Environments.LavaWaterfall]::new())
        $p = [LostCompound.Tools.Players.Player]::new()
        $log.GetStringBuilder().Clear() | Out-Null
        $room.OnEnter($p)
        $room.OnEnter($p)
        Confirm-Rule (([regex]::Matches($log.ToString(),'选择补给')).Count -eq $expected -and $p.Inventory.Count -ge 2) "$mode floor $layer supplies $expected"
        $paid = $mode -eq 'Fatal' -or ($mode -eq 'Hard' -and $layer -gt 1)
        $offers = @([regex]::Matches($log.ToString(), '(?m)^[123]\. (?:高级)?(\S+)  ') | ForEach-Object { $_.Groups[1].Value })
        $size = 3
        if ($mode -eq 'Normal' -and $log.ToString().Contains('1. 高级')) { $paid = $true }
        Confirm-Rule ($offers.Count -eq $size * $expected) "$mode floor $layer offer count"
        for ($i = 0; $i -lt $offers.Count; $i += $size) {
            if (@($offers[$i..($i+$size-1)] | Sort-Object -Unique).Count -ne $size) { throw 'duplicate supply' }
        }
        Confirm-Rule ($log.ToString().Contains('补给代价') -eq $paid) "$mode floor $layer paid=$paid"
    }
    $dead = [LostCompound.Tools.Players.Player]::new()
    $dead.Hp = -11.7
    $status = $dead.GetType().GetMethod('FormatPlayerStatus',$instance).Invoke($dead,@('首领房',50))
    Confirm-Rule ($status.Contains('HP  0/') -and $dead.Hp -lt 0) 'lethal damage display'
    $bar = $dead.GetType().GetMethod('HealthBar',$instance)
    $dead.Hp = 50
    $dead.Shield = 7.5
    Confirm-Rule ($bar.Invoke($dead,@()) -eq '█▄▄▄▄─────') 'shield overlaps health'
    $dead.Shield = 120
    Confirm-Rule ($bar.Invoke($dead,@()) -eq '█████▀▀▀▀▀') 'shield exceeds health'
    $dead.Shield = 0
    Confirm-Rule ($bar.Invoke($dead,@()) -eq '▄▄▄▄▄─────') 'shield cleared'
    [LostCompound.Tools.Difficulty]::EnterFatalSecondStage()
    $p = [LostCompound.Tools.Players.Player]::new()
    $room = [LostCompound.Rooms.Types.StartRoom]::new([LostCompound.MapEnvironment.Environments.LavaWaterfall]::new())
    [Console]::SetIn([IO.StringReader]::new("0`n"))
    $log.GetStringBuilder().Clear() | Out-Null
    $room.OnEnter($p)
    $room.OnEnter($p)
    Confirm-Rule ($log.ToString().Contains('0. 放弃') -and !$p.Inventory.Count -and $p.Hp -eq 100 -and $p.BaseStr -eq 3.3) 'Fatal II skip'
    $history = $profile::Current.GetType().GetMethod('RecordPeak',$instance)
    foreach ($n in 9,8,8) { $history.Invoke($profile::Current,@($n)) }
    Confirm-Rule ($profile::Current.RecoveryGiftPending) 'two lower peaks'
    $history.Invoke($profile::Current,@(4))
    Confirm-Rule (!$profile::Current.RecoveryGiftPending) 'equal peak excluded'
    $history.Invoke($profile::Current,@(6))
    Confirm-Rule ($profile::Current.RecoveryGiftPending -and ($profile::Current.RecentPeaks -join ',') -eq '8,4,6') 'rolling peak window'
    [LostCompound.Tools.Difficulty]::StartRun('Normal')
    [LostCompound.Tools.GameProgress]::Restore(1,10,1)
    [Console]::SetIn([IO.StringReader]::new("0`n0`n"))
    foreach ($n in 1,2) {
        [LostCompound.Rooms.Types.StartRoom]::new([LostCompound.MapEnvironment.Environments.LavaWaterfall]::new()).OnEnter($p)
    }
    Confirm-Rule ($p.Inventory.Count -eq 1 -and !$profile::Current.RecoveryGiftPending) 'gift consumed once'
    [LostCompound.Tools.Difficulty]::StartRun('Hard')
    $costType = $monster.Assembly.GetType('LostCompound.Rooms.SupplyCost')
    $draw = $costType.GetMethod('Draw',$static)
    $exchange = $p.GetType().GetMethod('TryTakePack',$instance)
    $pending = $p.GetType().GetProperty('PendingSupplyDebuff',$instance)
    $apply = $p.GetType().GetMethod('ApplySupplyDebuff',$instance)
    $costs = $draw.Invoke($null,@($p))
    Confirm-Rule ($costs.Count -eq 6) 'six costs'
    foreach ($cost in $costs) {
        $p = [LostCompound.Tools.Players.Player]::new()
        $p.Hp = 70
        $item = [LostCompound.Items.Item[]]@([LostCompound.Items.ItemFactory]::Create(2,2),[LostCompound.Items.ItemFactory]::Create(9,4))
        if (!$exchange.Invoke($p,@($item,$cost))) { throw 'exchange failed' }
        Confirm-Rule ($p.Hp -eq (70-$cost.Hp) -and $p.BaseHp -eq (100-$cost.MaxHp) -and $p.Inventory.Count -eq 2) "supply $cost"
        if ($null -eq $cost.DebuffId) { continue }
        $gen = [LostCompound.Maps.IsaacMazeGenerator]::new(7,7,'LavaWaterfall',1,4,$null,$false)
        $gen.Generate()
        $p.JoinMap($gen.Grid)
        $coffee = $p.GetType().GetMethod('UpdateCoffeeEffect',$instance)
        $turns = $p.GetType().GetProperty('CoffeeTurnsRemaining',$instance)
        $p.GetType().GetMethod('DrinkCoffee',$instance).Invoke($p,$null)
        $coffee.Invoke($p,$null)
        $data = [LostCompound.Save.SaveCollector]::Capture($p,$gen.Grid,$gen)
        $restored = [LostCompound.Tools.Players.Player]::new()
        $map = $null
        $grid = $null
        if (![LostCompound.Save.SaveRestorer]::TryRestore($data,$restored,[ref]$map,[ref]$grid)) {throw 'restore'}
        Confirm-Rule ($pending.GetValue($restored) -eq $cost.DebuffId) 'pending cost persisted'
        Confirm-Rule ($restored.BaseStr -eq $p.BaseStr -and $turns.GetValue($restored) -eq 9) 'coffee saved mid-effect'
        foreach ($step in 1..9) {
            $before = $restored.BaseStr
            $coffee.Invoke($restored,$null)
            $ratio = $restored.BaseStr / $before
            if ($ratio -lt 0.8 -or $ratio -gt 1.5) { throw 'coffee multiplier' }
        }
        $final = $restored.BaseStr
        $coffee.Invoke($restored,$null)
        $restored.RecomputeStats()
        Confirm-Rule ($final -ne 3 -and $restored.BaseStr -eq $final -and $turns.GetValue($restored) -eq 0) 'coffee permanent after expiry'
        $apply.Invoke($restored,$null)
        $buff = $restored.Buffs | Where-Object Id -eq $cost.DebuffId
        Confirm-Rule ($buff.Stacks -eq 3 -and $buff.IsDebuff) "three stacks $($buff.Name)"
        $restored.ClearBattleBuffs()
        $apply.Invoke($restored,$null)
        Confirm-Rule (!$pending.GetValue($restored) -and !($restored.Buffs | Where-Object Id -eq $cost.DebuffId)) 'consumed once'
    }
    $p = [LostCompound.Tools.Players.Player]::new()
    $p.Hp = 5
    $hpCost = ($costs | Where-Object Hp -eq 5).PSObject.BaseObject
    Confirm-Rule (!$exchange.Invoke($p,@($item,$hpCost)) -and $p.Hp -eq 5 -and !$p.Inventory.Count) 'no lethal exchange'
    $p.Hp = 100
    for ($i=0; $i -lt $p.InventoryCapacity; $i++) { $p.Inventory.Add([LostCompound.Items.ItemFactory]::Create(19,1)) }
    Confirm-Rule (!$exchange.Invoke($p,@($item,$hpCost)) -and $p.Hp -eq 100) 'no charge when full'
    $p = [LostCompound.Tools.Players.Player]::new()
    $lava = [LostCompound.MapEnvironment.Environments.LavaWaterfall]::new()
    [Console]::SetIn([IO.StringReader]::new("0`n" * 2000))
    foreach ($mode in 'Hard','Fatal') {
        [LostCompound.Tools.Difficulty]::StartRun($mode)
        [LostCompound.Tools.GameProgress]::Restore(2,10,1)
        $rare = 0
        for ($i=0; $i -lt 1000; $i++) {
            $log.GetStringBuilder().Clear() | Out-Null
            [LostCompound.Rooms.Types.StartRoom]::new($lava).OnEnter($p)
            $menu = $log.ToString()
            $prices = [regex]::Matches($menu,' ·  ([^\r\n]+)')
            if ($prices.Count -ne 3) { throw 'missing prices' }
            if (($prices.Value | Sort-Object -Unique).Count -ne 3) { throw 'duplicate price' }
            if ($menu -match '高级') { $rare++ }
        }
        $ok = if ($mode -eq 'Hard') { $rare -gt 175 -and $rare -lt 325 } else { $rare -eq 0 }
        Confirm-Rule $ok "$mode upgrades $rare/1000"
    }
    [LostCompound.Tools.Difficulty]::StartRun('Normal')
    $p = [LostCompound.Tools.Players.Player]::new()
    $start = [LostCompound.Rooms.Types.StartRoom]::new($lava)
    $start.IsHot = $true
    $p.JoinMap([LostCompound.Rooms.Room[][]]@(,([LostCompound.Rooms.Room[]]@($start))))
    $p.Inventory.Add([LostCompound.Items.ItemFactory]::Create(1,2))
    $p.Inventory.Add([LostCompound.Items.ItemFactory]::Create(2,1))
    $tick = $p.GetType().GetMethod('HandleChangeableItems',$instance)
    $log.GetStringBuilder().Clear() | Out-Null
    $tick.Invoke($p,@([LostCompound.MapEnvironment.EnvType]::LavaWaterfall))
    Confirm-Rule ($log.ToString() -match '热硫 2  木炭 2') 'one heat countdown'
    $tick.Invoke($p,@([LostCompound.MapEnvironment.EnvType]::LavaWaterfall))
    $log.GetStringBuilder().Clear() | Out-Null
    $tick.Invoke($p,@([LostCompound.MapEnvironment.EnvType]::LavaWaterfall))
    Confirm-Rule ($log.ToString() -match '获得 热硫 x2' -and $log.ToString() -match '获得 木炭 x1') 'conversion results'
    $p.AddShield(10)
    $log.GetStringBuilder().Clear() | Out-Null
    $null = $p.TakeDamage(2)
    $null = $p.TakeDamage(30)
    Confirm-Rule ($log.ToString() -match '护盾挡下' -and $log.ToString() -match '你 -[\d.]+ HP  盾 -' -and $log.ToString() -notmatch '原伤害') 'short damage log'
    $profile::Current.Clears = 0
    $profile::AddDeath('SandBurial')
    Confirm-Rule ($recall.Invoke($null,@($profile::Current)) -join '' -match '见不到') 'first death'
    $profile::AddDeath('SandBurial')
    $profile::AddDeath('SandBurial')
    $null = $recall.Invoke($null,@($profile::Current))
    $null = $profile::Save()
    $profile.GetField('_current',$static).SetValue($null,$null)
    $memory = $profile::Current
    Confirm-Rule ($memory.SameKillerDeaths -eq 3 -and $memory.SeenHybertyConversations.Contains(18) -and !$recall.Invoke($null,@($memory))) 'saved memory and no repeat'
    $profile::AddDeath($null)
    Confirm-Rule ($memory.SameKillerDeaths -eq 0) 'environment resets streak'
    $profile::AddDeath('DirectorCui')
    $profile::AddDeath('DirectorCui')
    Confirm-Rule ($recall.Invoke($null,@($memory)) -join '' -match '老师好') 'Cui memory'
    $profile::AddClear()
    Confirm-Rule ($memory.SameKillerDeaths -eq 0 -and ($recall.Invoke($null,@($memory)) -join '') -match '多待') 'return after clear'
    $profile::AddDeath('Dragon')
    $profile::AddDeath('Dragon')
    Confirm-Rule (($recall.Invoke($null,@($memory)) -join '') -match '换条路') 'other repeated killer'
    $turns = [LostCompound.Tools.Tools].GetMethod('RunMonsterTurns',$static)
    $group = [Collections.Generic.List[LostCompound.Monsters.Monster]]::new()
    $group.Add([LostCompound.Monsters.Boss.SandBurial]::new())
    $p = [LostCompound.Tools.Players.Player]::new()
    $p.Hp = 1
    $null = $turns.Invoke($null,@($p,$group,$null))
    Confirm-Rule (!$p.IsAlive -and $p.GetType().GetProperty('FatalAttacker',$instance).GetValue($p) -eq 'SandBurial') 'actual killing blow'
    $p = [LostCompound.Tools.Players.Player]::new()
    $cui = [LostCompound.Monsters.Boss.DirectorCui]::new(2)
    $worm = [LostCompound.Monsters.Elite.ExamWorm]::new()
    Set-Allies $worm @($worm,$cui)
    $option = $monster.GetMethod('SetPlannedOption',$instance)
    $option.Invoke($worm,@(3))
    $worm.OnMonsterTurn($p)
    Confirm-Rule ($worm.Hp -eq 25 -and $worm.Buffs.Count -eq 1) 'worm wakes and studies'
    $cui.AddSkipTurn(1)
    $null = $cui.TryConsumeSkipTurn()
    $option.Invoke($worm,@(3))
    $worm.OnMonsterTurn($p)
    Confirm-Rule ($worm.Hp -eq 25) 'stunned Cui'
    $guard = [LostCompound.Monsters.Normal.ShieldSoldier]::new()
    Set-Allies $guard @($guard,$cui,$worm)
    $guard.Attack($p)
    Confirm-Rule ($worm.Shield -eq 4 -and $cui.Shield -eq 0) 'lowest HP ally'
    foreach ($kill in $false,$true) {
        $boss = [LostCompound.Monsters.Boss.SandBurial]::new()
        $worm = [LostCompound.Monsters.Elite.ExamWorm]::new()
        $p = [LostCompound.Tools.Players.Player]::new()
        Set-Allies $boss @($boss,$worm)
        1..3 | ForEach-Object { $boss.OnMonsterTurn($p) }
        $boss.PlanIntent($p)
        $foes = [LostCompound.Monsters.Monster[]]@($boss,$worm)
        $lines = [LostCompound.Tools.MonsterIntents]::new($foes).FormatLines($p,4,60) -join ''
        Confirm-Rule ($lines -match '将被吞噬' -and $lines -notmatch '→扣') 'devour preview'
        $before = $p.Hp
        if ($kill) { $worm.Hp = 0 }
        $boss.OnMonsterTurn($p)
        Confirm-Rule (!$worm.IsAlive -and $p.Hp -eq $before -and $boss.Damage -eq (14-2*[int]$kill)) "devour target killed early=$kill"
    }
    $cave = [LostCompound.MapEnvironment.Environments.FloodedCavern]::new()
    $cave.GetType().GetProperty('WaterLevel').SetValue($cave,10)
    $tide = [LostCompound.Monsters.Boss.Tidecaller]::new()
    $monster.GetProperty('BattleEnvironment').SetValue($tide,$cave)
    Confirm-Rule ($tide.IntentText() -eq '打 13') 'high water'
    $dragon = [LostCompound.Monsters.Boss.Dragon]::new()
    $knight = [LostCompound.Monsters.Boss.DragonKnight]::new($dragon)
    $knight.PlanIntent($p)
    $dragon.Hp = 0
    Confirm-Rule ($knight.IntentText() -eq '打 2.5') 'no surprise second hit'
    $knight.GetType().GetField('_hits',$instance).SetValue($knight,2)
    $preview = $knight.GetType().GetMethod('PreviewStrike',$instance).Invoke($knight,@($p))
    Confirm-Rule ($preview.Hits -eq 2 -and $preview.Damage -eq 2.5 -and $knight.IntentText() -match '×2') 'double strike preview'
    $before = $p.Hp
    $shield = [double]0
    $argsForPreview = @($preview,$shield)
    $loss = $p.GetType().GetMethod('PreviewHpLoss',$instance).Invoke($p,$argsForPreview)
    $knight.OnMonsterTurn($p)
    Confirm-Rule ([Math]::Abs($before - $p.Hp - $loss) -lt 0.0001) 'double strike damage'
} finally { [Console]::SetOut($writer) }
