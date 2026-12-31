# Run in a fresh PowerShell 7 process after building LostCompound.
param([string]$Assembly = "$PSScriptRoot/LostCompound/bin/layout-check/LostCompound.dll")
$ErrorActionPreference = 'Stop'
function Test-Enchantment {
Add-Type -Path $Assembly
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Assert-Close($value, $expected, $label) {
    if ([math]::Abs($value - $expected) -gt 0.00001) { throw "$label expected $expected, got $value" }
}
try {
    foreach ($case in @(
        @{ mode='Normal'; shield=14; fifth=1.03; tenth=1.18; elite=0.05; worm=0.10; boss=1.70 }
        @{ mode='Hard'; shield=23; fifth=1.05; tenth=1.30; elite=0.08; worm=0.05; boss=2.00 }
    )) {
        [LostCompound.Tools.Difficulty]::StartRun($case.mode)
        $values = [LostCompound.Tools.DifficultyValues]
        Assert-Close ($values::DefenseShield(0)) 5 'base shield'
        Assert-Close ($values::DefenseShield(18)) $case.shield 'defense shield'
        Assert-Close ($values::NormalHealthMultiplier(4)) 1 'floor 4'
        Assert-Close ($values::NormalHealthMultiplier(5)) $case.fifth 'floor 5'
        Assert-Close ($values::NormalHealthMultiplier(10)) $case.tenth 'floor 10'
        Assert-Close ($values::BossHealthMultiplier(10)) $case.boss 'boss'
        Assert-Close ([LostCompound.Monsters.Elite.Mummy]::new().EliteGrowthPerLayer) $case.elite 'elite'
        Assert-Close ([LostCompound.Monsters.Elite.ExamWorm]::new().EliteGrowthPerLayer) $case.worm 'exam worm'
        Write-Host "PASS balance $($case.mode)"
    }
} finally { [LostCompound.Tools.Difficulty]::Reset() }
function Invoke-MagicMenu($player, $choice) {
    $inputStream = [Console]::In
    try {
        [Console]::SetIn([IO.StringReader]::new("1`n$choice`n"))
        $player.GetType().GetMethod('EnchantSword',$flags).Invoke($player,$null)
    } finally { [Console]::SetIn($inputStream) }
}
function Set-TestWeapon($player, $index) {
    $old = [Console]::In
    try {
        [Console]::SetIn([IO.StringReader]::new("$index`n"))
        return $player.GetType().GetMethod('ChooseMainWeapon',$flags).Invoke($player,$null)
    } finally { [Console]::SetIn($old) }
}
function New-TargetList {
    $list = [Collections.Generic.List[LostCompound.Monsters.Monster]]::new()
    $list.Add([LostCompound.Monsters.Normal.Dummy]::new())
    return ,$list
}
$baseHit = 2 + 3 * [math]::Sqrt(27)
$unarmed = 2 + 3 * [math]::Sqrt(20)
$materials = 2,5,6,9,11
$costs = @(@(0,3,0,0,0),@(0,0,0,0,1),@(5,0,0,3,0),@(0,0,0,2,0),@(0,1,3,0,0))
foreach ($n in 1..5) {
    $p = [LostCompound.Tools.Players.Player]::new()
    $s = [LostCompound.Items.Equipment.IronSword]::new(1)
    $p.Inventory.Add($s)
    foreach ($id in $materials) { $p.Inventory.Add([LostCompound.Items.ItemFactory]::Create($id,6)) }
    $p.RecomputeStats()
    Invoke-MagicMenu $p $n
    if (!(Set-TestWeapon $p 1)) { throw 'equip enchanted' }
    Assert-Close ([int]$s.Enchantment) $n "menu $n"
    foreach ($i in 0..4) {
        Assert-Close (6 - $p.CountItemById($materials[$i])) $costs[$n-1][$i] "material $n/$i"
    }
    $copy = [LostCompound.Items.Equipment.IronSword]::new(1)
    $copy.LoadState($s.SaveState())
    Assert-Close ([int]$copy.Enchantment) $n 'state'
    $targets = New-TargetList
    $m = $targets[0]
    $hp = $m.Hp
    $preview = $p.GetType().GetMethod('PreviewAttack',$flags)
    $expected = $preview.Invoke($p,@($m))
    Assert-Close ($preview.Invoke($p,@($m))) $expected "repeat preview $n"
    $p.Attack($targets)
    $first = $hp - $m.Hp
    Assert-Close $first $expected "first preview $n"
    $hp = $m.Hp
    $expected = $preview.Invoke($p,@($m))
    $p.Attack($targets)
    $second = $hp - $m.Hp
    Assert-Close $second $expected "second preview $n"
    $bonus = 2 * $baseHit - $unarmed
    Assert-Close $first @($baseHit,$baseHit,$baseHit,$bonus,($baseHit*10))[$n-1] "first $n"
    Assert-Close $second @($baseHit,($baseHit*1.35),($baseHit*1.1),$bonus,$unarmed)[$n-1] "second $n"
    if ($n -eq 1) {
        $hp = $m.Hp
        [LostCompound.Tools.Tools].GetMethod('ApplyBuffs',40).Invoke($null,@($p,$targets,$null))
        Assert-Close ($hp - $m.Hp) 2 'burn'
    }
    if ($n -eq 2) {
        $b = [LostCompound.Buffs.NonEnvRadioactive]::new(1,1)
        $b.Sync($p)
        $hp = $p.Hp
        1..5 | ForEach-Object { $b.OnTurnTick($p) }
        Assert-Close $p.Hp $hp 'ore'
    }
    if ($n -eq 3) {
        $end = $p.GetType().GetMethod('FinishTempoRound',$flags)
        $end.Invoke($p,$null)
        $end.Invoke($p,$null)
        $hp = $m.Hp
        $p.Attack($targets)
        Assert-Close ($hp - $m.Hp) $baseHit 'tempo reset'
    }
    "PASS $n $first $second"
    if ($n -eq 4) {
        $p.AddBuff([LostCompound.Buffs.Types.SuperMaleBuff]::new(1,-1,$true))
        $loss = $preview.Invoke($p,@($m))
        if (![double]::IsFinite($loss) -or $loss -lt $m.Hp) { throw 'debug attack overflow' }
        'PASS debug attack with vulnerability'
    }
}
$g = [LostCompound.Maps.IsaacMazeGenerator]::new(9,9,3,23,4,$null,$true)
$g.Generate()
$p.Inventory.Add($copy)
if (!(Set-TestWeapon $p 1)) { throw 'equip for save' }
$slots = $p.GetType().GetProperty('QuickSlots',$flags)
$slots.GetValue($p)[0] = 20
$data = [LostCompound.Save.SaveCollector]::Capture($p,$g.Grid,$g)
$q = [LostCompound.Tools.Players.Player]::new()
$map = $null
$gen = $null
if (![LostCompound.Save.SaveRestorer]::TryRestore($data,$q,[ref]$map,[ref]$gen) -or
    !$gen.MagicEnabled -or $q.MainWeapon.Name -ne $copy.Name) { throw 'restore' }
'PASS save'
if ($slots.GetValue($q)[0] -ne 20) { throw 'quick slot save' }
$quick = $q.GetType().GetMethod('QuickIndex',$flags)
if ($quick.Invoke($q,@(0)) -ne -1) { throw 'empty slot' }
$q.Inventory.Add([LostCompound.Items.Consumables.Medicine]::new(1))
if ($quick.Invoke($q,@(0)) -ne $q.Inventory.Count-1) { throw 'slot refill' }
'PASS quick slot save and refill'
$worm = [LostCompound.Monsters.Normal.Sandworm]::new()
Assert-Close ($preview.Invoke($q,@($worm))) 0 'burrow'
$worm.OnSandDug()
$worm.AddShield(5)
$targets = New-TargetList
$targets[0] = $worm
$expected = $preview.Invoke($q,@($worm))
$hp = $worm.Hp
$q.Attack($targets)
Assert-Close ($hp - $worm.Hp) $expected 'shield and exposed worm'
'PASS preview burrow and shield'
$probe = [LostCompound.Tools.Players.Player]::new()
$enemies = New-TargetList
$use = $probe.GetType().GetMethod('UseBattleItem',$flags)
$old = [Console]::In
try {
    foreach ($id in 1,8,10,12,47,38,39) {
        $item = [LostCompound.Items.ItemFactory]::Create($id,1)
        $probe.Inventory.Add($item)
        [Console]::SetIn([IO.StringReader]::new("-1`n"))
        if ($use.Invoke($probe,@($item,$enemies)) -or $item.Count -ne 1) { throw "failed use $id" }
    }
    'PASS failed and cancelled uses'
    $probe.Buffs.Add([LostCompound.Buffs.Types.MuddyWater]::new(1,1))
    [Console]::SetIn([IO.StringReader]::new("7`n1001`n2`n"))
    $probe.OnPlayerTurn($enemies,0)
    if ($probe.Shield -le 0 -or $probe.Buffs.Count -ne 1) { throw 'invalid action or empty shortcut' }
    'PASS invalid command and empty shortcut'
    $boss = [LostCompound.Monsters.Boss.Hyberty]::new($probe,$true,$true)
    $enemies[0] = $boss
    $pick = [LostCompound.Items.Equipment.Pickaxe]::new(1)
    $round = $boss.GetType().GetMethod('BeginWindowRound',$flags)
    $round.Invoke($boss,@(1))
    if (!$pick.Use($probe,$enemies) -or $pick.Use($probe,$enemies)) { throw 'window repeat' }
    $round.Invoke($boss,@(2))
    if (!$pick.Use($probe,$enemies) -or $pick.Durability -ne 19) { throw 'window escape' }
    'PASS window action cost'
} finally { [Console]::SetIn($old) }
foreach ($equip in $false,$true) {
    $p = [LostCompound.Tools.Players.Player]::new()
    $p.Inventory.Add($copy)
    $p.RecomputeStats()
    if (!$equip -and !(Set-TestWeapon $p 1)) { throw 'equip before pump' }
    $p.GetType().GetProperty('LoopPumpActive',$flags).SetValue($p,$true)
    $p.GetType().GetMethod('BeginLoopPumpBattle',$flags).Invoke($p,$null)
    if ($equip -and !(Set-TestWeapon $p 1)) { throw 'equip' }
    $p.Attack((New-TargetList))
    $p.GetType().GetMethod('FinishLoopPumpBattle',$flags).Invoke($p,@($true))
    Assert-Close $p.Inventory.Count 0 "shattered sword, equip=$equip"
    "PASS pump equip=$equip"
}
# Two identical swords must remain distinguishable after swapping and shattering.
foreach ($shatter in $false,$true) {
    $p = [LostCompound.Tools.Players.Player]::new()
    $plain = [LostCompound.Items.Equipment.IronSword]::new(1)
    $p.Inventory.Add($plain)
    $p.Inventory.Add($copy)
    $p.GetType().GetProperty('LoopPumpActive',$flags).SetValue($p,$true)
    $p.GetType().GetMethod('BeginLoopPumpBattle',$flags).Invoke($p,$null)
    if (!(Set-TestWeapon $p 2)) { throw 'swap' }
    if ($shatter) { $p.Attack((New-TargetList)) }
    $p.GetType().GetMethod('FinishLoopPumpBattle',$flags).Invoke($p,@($true))
    Assert-Close $p.Inventory.Count 1 'duplicate'
    Assert-Close ([int]$p.Inventory[0].Enchantment) 0 'wrong sword'
    Assert-Close ([int]($null -ne $p.MainWeapon)) ([int](!$shatter)) 'slot'
    "PASS same type shatter=$shatter"
}
$p = [LostCompound.Tools.Players.Player]::new()
$p.Inventory.Add($plain)
$p.Inventory.Add([LostCompound.Items.ItemFactory]::Create(6,3))
Invoke-MagicMenu $p 5
Assert-Close ($p.CountItemById(6)) 3 'partial payment'
Assert-Close ([int]$plain.Enchantment) 0 'insufficient'
$p.Inventory.Add([LostCompound.Items.ItemFactory]::Create(5,1))
Invoke-MagicMenu $p 0
Assert-Close ($p.CountItemById(5)) 1 'cancel'
Assert-Close ([int]$plain.Enchantment) 0 'cancel'
'PASS insufficient and cancel'
$p = [LostCompound.Tools.Players.Player]::new()
$rad = [LostCompound.Items.Equipment.RadiationSword]::new(1)
$rad.LoadState($copy.SaveState())
$p.Inventory.Add($rad)
$p.RecomputeStats()
$targets = New-TargetList
$hp = $targets[0].Hp
$p.Attack($targets)
Assert-Close ($hp - $targets[0].Hp) $unarmed 'inactive radiation sword'
if (!(Set-TestWeapon $p 1)) { throw 'equip rad' }
$hp = $targets[0].Hp
$p.Attack($targets)
Assert-Close ($hp - $targets[0].Hp) (10 * (2 + 6 * [math]::Sqrt(40))) 'active radiation sword'
Assert-Close $p.Str 3 'STR after shatter'
'PASS radiation sword'
# Weapon swaps must not consume an accessory slot or stack sword passives.
$p = [LostCompound.Tools.Players.Player]::new()
$p.Inventory.Add($plain)
$p.Inventory.Add($copy)
$phos = [LostCompound.Items.Equipment.PhosphorusSword]::new(1)
$p.Inventory.Add($phos)
$p.RecomputeStats()
Assert-Close $p.Atk 20 'backpack swords'
if (!(Set-TestWeapon $p 1) -or $p.MainWeapon -ne $plain) { throw 'manual plain' }
if (Set-TestWeapon $p 0) { throw 'cancel used action' }
Assert-Close $p.Atk 27 'only iron'
$targets = New-TargetList
$p.Attack($targets)
Assert-Close $targets[0].Buffs.Count 0 'inactive phosphorus'
if (!(Set-TestWeapon $p 2)) { throw 'swap phosphorus' }
Assert-Close $p.Atk 35 'only phosphorus'
$p.Attack($targets)
Assert-Close $targets[0].Buffs.Count 1 'active phosphorus'
if (!(Set-TestWeapon $p -1)) { throw 'unequip' }
Assert-Close $p.Atk 20 'unarmed'
Assert-Close $p.Accessories.Count 0 'accessories'
$data = [LostCompound.Save.SaveCollector]::Capture($p,$g.Grid,$g)
$q = [LostCompound.Tools.Players.Player]::new()
if (![LostCompound.Save.SaveRestorer]::TryRestore($data,$q,[ref]$map,[ref]$gen) -or
    $null -ne $q.MainWeapon) { throw 'restore unarmed' }
$data.Player.HasWeaponSlot = $false
$data.Player.Inventory[1].State['mainWeapon'] = 1
$data.Player.Accessories.Add($data.Player.Inventory[0])
$data.Player.Inventory.RemoveAt(0)
$q = [LostCompound.Tools.Players.Player]::new()
if (![LostCompound.Save.SaveRestorer]::TryRestore($data,$q,[ref]$map,[ref]$gen) -or
    $q.MainWeapon.Name -ne $plain.Name -or $q.Accessories.Count -or $q.Inventory.Count -ne 2) { throw 'legacy migration' }
'PASS weapon slot and migration'
$p = [LostCompound.Tools.Players.Player]::new()
$p.RecomputeStats()
$enemies = New-TargetList
$enemies.Clear()
$enemies.Add([LostCompound.Monsters.Normal.Sandworm]::new())
$enemies.Add([LostCompound.Monsters.Boss.Dragon]::new())
$enemies.Add([LostCompound.Monsters.Normal.Sandworm]::new())
$enemies[2].AddSkipTurn(1)
$intents = [LostCompound.Tools.MonsterIntents]::new($enemies)
$intents.BeginRound($p)
[LostCompound.Monsters.Monster].GetMethod('SetPlannedOption',$flags).Invoke($enemies[1],@(2))
$p.Shield = 12
$lines = $intents.FormatLines($p,3)
Assert-Close $p.Shield 12 'preview shield mutation'
if ($lines[2] -notmatch '跳过') { throw 'skip' }
foreach ($index in 0,1) {
    $hp = $p.Hp
    $enemies[$index].OnMonsterTurn($p)
    $loss = ($hp - $p.Hp).ToString('0.#')
    if (!$lines[$index].Contains("预计掉血 $loss")) { throw "preview $loss $($lines[$index])" }
    "PASS $($lines[$index])"
}
$g.Grid[4][4].IsHot = $true
$p.JoinMap($g.Grid,4,4)
$enemies.Clear()
$enemies.Add([LostCompound.Monsters.Normal.SulphurMonster]::new())
$p.Shield = 50
$hp = $p.Hp
$line = $intents.FormatLines($p,1)[0]
$enemies[0].Attack($p)
$loss = ($hp - $p.Hp).ToString('0.#')
if (!$line.Contains("预计掉血 $loss")) { throw "pierce $line" }
Assert-Close $p.Shield 50 'pierce'
"PASS $line"
$p = [LostCompound.Tools.Players.Player]::new()
$p.Inventory.Add($plain)
$p.Inventory.Add($phos)
$old = [Console]::In
try {
    [Console]::SetIn([IO.StringReader]::new("12`n0`n12`n1`n1`n"))
    $targets = New-TargetList
    $hp = $targets[0].Hp
    $p.OnPlayerTurn($targets,0)
    if ($p.MainWeapon -ne $plain -or $targets[0].Hp -ne $hp) { throw 'combat action' }
} finally { [Console]::SetIn($old) }
while ($p.Inventory.Count -lt $p.InventoryCapacity) {
    $p.Inventory.Add([LostCompound.Items.Equipment.IronSword]::new(1))
}
if ((Set-TestWeapon $p -1) -or !(Set-TestWeapon $p 1) -or $p.MainWeapon -ne $phos) { throw 'full swap' }
Assert-Close $p.Inventory.Count $p.InventoryCapacity 'full swap count'
'PASS combat and full inventory'
foreach ($clears in 0,1,2,3,4,5,7,8) {
    [LostCompound.Save.Profile]::Current.Clears = $clears
    $p = [LostCompound.Tools.Players.Player]::new()
    [LostCompound.Tools.ProgressUnlocks]::ApplyToNewRun($p)
    $p.AddDefaultRecipes()
    $q = [LostCompound.Tools.Players.Player]::new()
    if (![LostCompound.Save.SaveRestorer]::TryRestore($data,$q,[ref]$map,[ref]$gen)) { throw 'legacy save' }
    foreach ($player in $p,$q) {
        if ($player.Tier2RecipesUnlocked -ne ($clears -ge 5) -or
            $player.Tier1RecipesUnlocked -ne ($clears -ge 2) -or $player.Tier3RecipesUnlocked) { throw "tier $clears" }
        Assert-Close $player.Recipes.Count (@($player.Recipes.Name | Sort-Object -Unique).Count) 'duplicate recipes'
    }
    "PASS recipes $clears"
}
}

$oldSave = $env:LOSTCOMPOUND_TERMINAL_SAVE
try {
    $env:LOSTCOMPOUND_TERMINAL_SAVE = Join-Path (Split-Path $Assembly) ("test-" + [guid]::NewGuid())
    Test-Enchantment
} finally {
    $env:LOSTCOMPOUND_TERMINAL_SAVE = $oldSave
}
