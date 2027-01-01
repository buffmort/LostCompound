// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.Buffs;
using LostCompound.Items;
using LostCompound.Items.Capabilities;
using LostCompound.MapEnvironment;
using LostCompound.Maps;
using LostCompound.Rooms;
using LostCompound.Rooms.Types;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Save
{
    /// <summary>
    /// 采集：把**正在运行的**游戏对象拍成一份纯数据快照。
    ///
    /// 这一层只做「读」，不改任何游戏状态 —— 所以存档失败也不会影响正在玩的对局。
    /// 与它对称的是 <see cref="SaveRestorer"/>（只做「写」）。
    /// </summary>
    public static class SaveCollector
    {
        /// <summary>拍一张快照。</summary>
        /// <param name="p">玩家</param>
        /// <param name="map">当前地图（环境对象可从任意房间拿到，同一层共享一个实例）</param>
        /// <param name="tmg">生成器 —— 存档要它的种子，而不是地图本身</param>
        public static SaveData Capture(Player p, Room[][] map, IsaacMazeGenerator tmg)
        {
            // 环境对象：IsaacMazeGenerator 建图时创建一次、所有房间共享，
            // 所以取哪一格都一样。取 [0][0] 是因为它一定存在（起点房间）。
            Environment env = map[0][0].Environment;
            int cols = map.Length > 0 ? map[0].Length : 0;

            SaveData data = new()
            {
                // 层数取生成器里那份快照，而不是硬编码 —— 读档时它就是「玩家在第几层」。
                Layer = tmg.Layer,

                // 总种子要存：每层种子由「总种子 + 层数」派生（GameProgress.SeedForLayer），
                // 读档后玩家继续下到第 N+1 层时还得靠它算出那一层的种子。
                RunSeed = GameProgress.RunSeed,

                // 本局总层数与难度：两个都是「每局不同、读档不能重摇」的值。
                // 层数不存 → 读档时重摇，11 层的档可能变成 10 层当场通关；
                // 难度不存 → 困难局读档回来变成普通，所有数值默默变松。
                LastLayer = GameProgress.LastLayer,
                Difficulty = Difficulty.Current.ToString(),
                FatalSecondStage = Difficulty.FatalSecondStage,

                EnvType = (env?.Type ?? EnvType.None).ToString(),
                EnvState = env?.SaveState() ?? [],

                // 地图只存"能重建它"的参数：种子 + 尺寸 + 算法版本
                Seed = tmg.Seed,
                GeneratorVersion = IsaacMazeGenerator.GeneratorVersion,
                MagicEnabled = tmg.MagicEnabled,
                Rows = map.Length,
                Cols = cols,

                Player = CapturePlayer(p),
            };

            CaptureProgress(data, map, cols);
            return data;
        }

        /// <summary>
        /// 采集**进度**（哪些格子走过、哪些搜过、开局道具发过没）。
        ///
        /// 这些是玩家玩出来的状态，种子推不出来，必须存。
        /// 但只存「变了的那几格」的编号 —— 没有访问过的格子不占任何空间。
        /// </summary>
        private static void CaptureProgress(SaveData data, Room[][] map, int cols)
        {
            for (int r = 0; r < map.Length; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Room room = map[r][c];
                    int index = r * cols + c;   // 压平编号，与 SaveData.Visited 的约定一致

                    if (room.ExplorationLog.Count > 0)
                        data.RoomLogs[index] = [.. room.ExplorationLog];

                    if (room.IsVisited)
                    {
                        data.Visited.Add(index);
                    }
                    if (room is LostCompound.Rooms.Types.BossRoom { PickaxeCacheUsed: true })
                        data.UsedPickaxeCaches.Add(index);
                    if (room.IsCleaned)
                    {
                        data.Cleaned.Add(index);
                    }
                    if (room.OreVeinConsumed)
                    {
                        data.ConsumedOreVeins.Add(index);
                    }
                    // 全图只有一个 StartRoom，命中即记
                    if (room is StartRoom start && start.StartItemsGiven)
                    {
                        data.StartItemsGiven = true;
                    }
                }
            }
        }

        private static PlayerData CapturePlayer(Player p)
        {
            PlayerData d = new()
            {
                UsesCompass35 = true,
                Name = p.Name ?? "",
                MirrorSide = p.MirrorSide ?? "",
                Hp = p.Hp,
                Shield = p.Shield,
                BaseHp = p.BaseHp,
                BaseStr = p.BaseStr,
                BaseAtk = p.BaseAtk,
                BaseDef = p.BaseDef,
                InventoryCapacity = p.InventoryCapacity,
                QuickSlots = [.. p.QuickSlots],
                AccessorySlots = p.AccessorySlots,
                FightCount = p.FightCount,
                BossVictories = p.BossVictories,
                LastHybertyConversationLayer = p.LastHybertyConversationLayer,
                PendingSupplyDebuff = p.PendingSupplyDebuff,
                FloodedCavernSulphurReceived = p.FloodedCavernSulphurReceived,
                HasDrunkCoffee = p.HasDrunkCoffee,
                HighestLayer = Math.Max(p.HighestLayer, GameProgress.Layer),
                UsedDebug = p.UsedDebug || LostCompound.Tools.Debug.DebugState.Enabled,
                HasUsedGodPotion = p.HasUsedGodPotion,
                CoffeeTurnsRemaining = p.CoffeeTurnsRemaining,
                GoldenMedicineTurns = p.GoldenMedicineTurns,
                ReverseMedicineTurns = p.ReverseMedicineTurns,
                MedicineRadiationBlocks = p.MedicineRadiationBlocks,
                NuclearRescuePending = p.NuclearRescuePending,
                NuclearImmunityTurns = p.NuclearImmunityTurns,
                NuclearAftermathTurns = p.NuclearAftermathTurns,
                NuclearRadiationTurns = p.NuclearRadiationTurns,
                Tier2RecipesUnlocked = p.Tier2RecipesUnlocked,
                Tier3RecipesUnlocked = p.Tier3RecipesUnlocked,
                LoopPumpActive = p.LoopPumpActive,
                HasWeaponSlot = true,
                Weapon = p.MainWeapon == null ? null : CaptureItem(p.MainWeapon),
                SkipTurn = p.SkipTurn,
                IsDead = p.IsDead,
                Row = p.PlayerRow,
                Col = p.PlayerCol,
                Tier1RecipesUnlocked = p.Tier1RecipesUnlocked,
            };

            foreach (Item item in p.Inventory.Where(item => item.Count > 0)) d.Inventory.Add(CaptureItem(item));
            foreach (Item item in p.Accessories.Where(item => item.Count > 0)) d.Accessories.Add(CaptureItem(item));
            foreach (Buff buff in p.Buffs)
            {
                d.Buffs.Add(new BuffData
                {
                    Id = buff.Id,
                    Stacks = buff.Stacks,
                    Turns = buff.RemainingTurns,
                    SurvivesBattleEnd = buff.SurvivesBattleEnd,   // 实例级标记，必须存
                    TotalTurns = buff.TotalTurns,                 // 缺氧衰减靠它算已过回合数
                });
            }
            return d;
        }

        /// <summary>一件道具：ID + 数量 + 只有实现了 <see cref="IItemState"/> 的道具才有的实例状态。</summary>
        private static ItemData CaptureItem(Item item)
        {
            ItemData d = new() { Id = item.Id, Count = item.Count };
            if (item is IItemState stateful)
            {
                d.State = stateful.SaveState();
            }
            return d;
        }
    }
}
