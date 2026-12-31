param([string]$Assembly = "$PSScriptRoot/LostCompound/bin/layout-check/LostCompound.dll")
$ErrorActionPreference = 'Stop'
Add-Type -Path $Assembly
$create = [LostCompound.Rooms.Types.BossRoom].GetMethod('CreateEncounter',[Reflection.BindingFlags]'Static,NonPublic')
$city = [LostCompound.MapEnvironment.EnvType]::FoggedCity
$ids = [LostCompound.Items.ItemIds]
$stdout = [Console]::Out
try {
    [Console]::SetOut([IO.TextWriter]::Null)
    foreach ($mode in 'Normal','Hard') {
        [LostCompound.Tools.Difficulty]::StartRun($mode)
        $hard = [int]($mode -eq 'Hard')
        if ([LostCompound.Monsters.Boss.Tidecaller]::SurgeWater -ne (2+$hard)) { throw 'surge' }
        $cave = [LostCompound.MapEnvironment.Environments.FloodedCavern]::new()
        $p = [LostCompound.Tools.Players.Player]::new()
        $stats = @(0,0,0,0,0,0)
        for ($i=0; $i -lt 5000; $i++) {
            $group = $create.Invoke($null,@($p,$city,$false))
            if ($group.Count -lt (1+$hard) -or $group.Count -gt 3 -or $group[0].Name -ne '崔主任') { throw 'group' }
            for ($j=1; $j -lt $group.Count; $j++) {
                if ($group[$j].Name -ne '做题蠕虫') { throw 'escort' }
            }
            $stats[$group.Count-1]++
            $p.Inventory.Clear()
            $cave.OnBattleWon($p)
            $metal = $p.CountItemById($ids::Metal)
            $sulphur = $p.CountItemById($ids::Sulphur)
            if (($metal -gt 0) -eq ($sulphur -gt 0)) { throw 'material' }
            if ($metal) { $stats[3]++; $metal-- }
            if (($metal+$sulphur) -notin ((1+$hard)..(3+$hard))) { throw 'amount' }
            $stats[4] += $p.CountItemById($ids::WhitePhosphorus)
            $stats[5] += $p.CountItemById($ids::Medicine)
        }
        $expected = if ($hard) {0,80,20,50,35,20} else {45,50,5,50,25,15}
        for ($i=0; $i -lt 6; $i++) {
            if ([math]::Abs($stats[$i]/50 - $expected[$i]) -gt 5) { throw "distribution $stats" }
        }
        foreach ($stock in 0,1,99) {
            $boss = [LostCompound.Monsters.Boss.SandBurial]::new()
            $boss.Hp = 20
            $p = [LostCompound.Tools.Players.Player]::new()
            $p.GrowBaseHp(500)
            for ($turn=1; $turn -le 20; $turn++) {
                $boss.PlanIntent($p)
                if ($turn%4) { $boss.OnMonsterTurn($p); continue }
                if ($boss.IntentText() -ne '吞噬') { throw 'intent' }
                if ($turn -eq 4 -and $stock) { $p.AddItem([LostCompound.Items.Materials.Sand]::new($stock)) }
                $before = $p.CountItemById($ids::Sand)
                $hp = $p.Hp
                $p.RecomputeStats()
                $def = $p.Def
                $boss.OnMonsterTurn($p)
                $used = $before - $p.CountItemById($ids::Sand)
                if ($before -gt 1) {
                    $min = 4+3*$hard
                    if ($used -notin ($min..($min+2)) -or $hp -ne $p.Hp -or $boss.Shield -ne 0) { throw 'full' }
                    if ($boss.Hp -ne (20+[math]::Min(20.0,($turn/4)*(5+3*$hard)))) { throw 'heal cap' }
                } else {
                    $damage = if ($before) {6+2*$hard} else {12+3*$hard}
                    $damage -= $def * [LostCompound.Tools.DifficultyValues]::DefCoefficient
                    if ($used -ne $before -or ($hp-$p.Hp) -ne $damage -or $boss.Hp -ne 20) { throw "damage $before $($hp-$p.Hp)" }
                }
                if ($p.TryConsumeSkipTurn() -ne ($before -eq 0)) { throw 'skip' }
            }
        }
        $stdout.WriteLine("PASS $mode (5000 samples, 0/1/2 worms, metal, phosphorus, medicine): $stats")
    }
} finally {
    [Console]::SetOut($stdout)
    [LostCompound.Tools.Difficulty]::Reset()
}
