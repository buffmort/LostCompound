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
    /// 还原：**先用种子把地重算出来**，再把进度点上去，最后把玩家塞进去。
    ///
    /// 原则：**遇到坏数据就降级，不崩**。
    ///   未知道具 ID → 跳过那一件并提示（其余照常读）；
    ///   越界的格子编号 → 跳过并提示；
    ///   算法版本不符 → 整档拒绝（同一个种子在新算法下是另一张图）。
    /// </summary>
    public static class SaveRestorer
    {
        /// <summary>
        /// 把存档灌进 <paramref name="player"/>，并重建地图与生成器。
        /// 返回 false 表示存档不可用（调用方负责提示）。
        /// </summary>
        /// <param name="tmg">重建出来的生成器 —— 主循环画地图要用它的 <c>ToDisplayString()</c></param>
        public static bool TryRestore(SaveData data, Player player, out Room[][] map, out IsaacMazeGenerator tmg)
        {
            map = null;
            tmg = null;

            if (data == null || data.Player == null)
            {
                Console.WriteLine("[存档] 存档内容不完整，无法读取。");
                return false;
            }

            // ---- 1. 算法版本必须先对 ----
            // 种子只有在「同一份建图算法」下才有意义。版本不符时算出来的是另一张图，
            // 静默读进来会让玩家站进墙里、或者让宝箱房凭空消失，而且全程不报错。
            if (data.GeneratorVersion != IsaacMazeGenerator.GeneratorVersion)
            {
                Console.WriteLine(
                    $"[存档] 地图生成算法已更新（存档 {data.GeneratorVersion} / 当前 {IsaacMazeGenerator.GeneratorVersion}），" +
                    "旧存档的地形无法还原，本次无法继续。");
                return false;
            }

            if (data.Rows <= 0 || data.Cols <= 0)
            {
                Console.WriteLine("[存档] 地图尺寸无效，无法读取。");
                return false;
            }

            if (!Enum.TryParse(data.EnvType, out EnvType envType))
            {
                envType = EnvType.None;   // 认不出来就当没有环境，而不是随便挑一个
            }

            // ---- 2. 用种子重建地形 ----
            // 注意：Generate() 必须和「新开局」走同一条路径，否则读档和开局会算出两张图。
            // 层数用存档里记的，并且**先写回 GameProgress 再建图** —— 顺序反了的话
            // 建出来的图会记着旧的层数（快照），之后刷怪就按错层算血量。
            // 总种子：旧档没有 RunSeed（0），退化成用这一层的种子 —— 至少读档当场是对的，
            // 继续往下的派生种子会与"原本该有的"不同，但那是旧档，允许。
            //
            // 总层数：旧档没有 LastLayer（0）→ 退化成 10（FinalLayer 时代的固定值），
            // 正好让老存档继续按「10 层通关」玩完，不会被重摇成 12 层。
            int lastLayer = data.LastLayer > 0 ? data.LastLayer : 10;
            GameProgress.Restore(data.Layer, lastLayer, data.RunSeed != 0 ? data.RunSeed : data.Seed);

            // 难度必须在建图之前恢复：环境（放射性区域的秒数、矿脉数）在建图时就会读它。
            // 旧档没有这个字段 → 空字符串 → 退回普通，也就是加难度系统之前的行为。
            if (!Enum.TryParse(data.Difficulty, out GameDifficulty difficulty))
            {
                difficulty = GameDifficulty.Normal;
            }
            Difficulty.Restore(difficulty);
            Difficulty.RestoreFatalStage(data.FatalSecondStage);
            tmg = new IsaacMazeGenerator(data.Rows, data.Cols, envType, data.Seed, GameProgress.Layer,
                magicEnabled: data.MagicEnabled);
            tmg.Generate();
            map = tmg.Grid;

            // 环境对象由建图过程内部创建（同一层所有房间共享一个），这里把状态灌回去
            Environment env = map[0][0].Environment;
            env?.LoadState(data.EnvState ?? []);

            // ---- 3. 点亮进度 ----
            ApplyProgress(data, map);

            // ---- 4. 玩家 ----
            if (!data.Player.UsesCompass35)
            {
                ItemData.MigrateCompass(data.Player.Inventory);
                ItemData.MigrateCompass(data.Player.Accessories);
                data.Player.UsesCompass35 = true;
            }
            List<Item> inventory = BuildItems(data.Player.Inventory, "背包");
            List<Item> accessories = BuildItems(data.Player.Accessories, "饰品栏");
            List<Buff> buffs = BuildBuffs(data.Player.Buffs);

            player.RestoreFromSave(
                data.Player.Name,
                data.Player.Hp,
                data.Player.Shield,
                data.Player.BaseHp,
                data.Player.BaseStr,
                data.Player.BaseAtk,
                data.Player.BaseDef,
                data.Player.InventoryCapacity,
                data.Player.AccessorySlots,
                data.Player.FightCount,
                data.Player.SkipTurn,
                data.Player.IsDead,
                inventory,
                accessories,
                buffs);

            // 镜子(45) 留下的朝向（只属于这一局）：名字要跟着复原成「左旋-张三」。
            var weapon = data.Player.Weapon == null ? null :
                BuildItems([data.Player.Weapon], "武器槽").FirstOrDefault() as Items.Equipment.Sword;
            player.RestoreWeapon(weapon, !data.Player.HasWeaponSlot);
            player.RestoreQuickSlots(data.Player.QuickSlots);
            player.RestoreMirrorSide(data.Player.MirrorSide);
            player.LastHybertyConversationLayer = data.Player.LastHybertyConversationLayer;
            player.PendingSupplyDebuff = data.Player.PendingSupplyDebuff;
            player.BossVictories = data.Player.BossVictories ?? Math.Max(0, GameProgress.Layer - 1);
            ImportDialogueHistory(data.Player);
            player.FloodedCavernSulphurReceived = data.Player.FloodedCavernSulphurReceived;
            player.HasDrunkCoffee = data.Player.HasDrunkCoffee;
            player.HighestLayer = Math.Max(data.Player.HighestLayer, data.Layer);
            player.UsedDebug = data.Player.UsedDebug;
            player.HasUsedGodPotion = data.Player.HasUsedGodPotion;
            player.CoffeeTurnsRemaining = data.Player.CoffeeTurnsRemaining;
            player.GoldenMedicineTurns = Math.Clamp(data.Player.GoldenMedicineTurns, 0, Items.Consumables.GoldenMedicine.Duration);
            player.ReverseMedicineTurns = data.Player.ReverseMedicineActive ? 3 : Math.Clamp(data.Player.ReverseMedicineTurns, 0, 3);
            player.MedicineRadiationBlocks = Math.Max(0, data.Player.MedicineRadiationBlocks);
            player.NuclearRescuePending = data.Player.NuclearRescuePending;
            player.NuclearImmunityTurns = data.Player.NuclearImmunityTurns;
            player.NuclearAftermathTurns = data.Player.NuclearAftermathTurns;
            player.NuclearRadiationTurns = data.Player.NuclearRadiationTurns;

            // ---- 5. 配方 ----
            // 配方表不可序列化（里面是 Func<Item>），只存了「解锁到第几档」，
            // 这里按档位重跑一次，与开局时的解锁顺序一致。
            player.AddDefaultRecipes();
            if (data.Player.Tier1RecipesUnlocked || Profile.Clears >= ProgressUnlocks.Tier1RecipesClears)
            {
                player.AddTier1Recipes();
            }
            if (data.Player.Tier2RecipesUnlocked || Profile.Clears >= ProgressUnlocks.Tier2RecipesClears)
                player.AddTier2Recipes();
            if (data.Player.Tier3RecipesUnlocked) player.AddTier3Recipes();
            player.LoopPumpActive = data.Player.LoopPumpActive;

            // 派生值（Str / Atk / Def）不属于存档：这里按「基础值 + 环境 + buff + 装备」重算一次。
            // 调用点刻意放在 RestoreFromSave 之后（装备 / buff 都已就位），
            // 这样绕开 Player.UI.ContinueGame 直接调 TryRestore 的路径也能得到正确数值。
            // 重算是幂等的（每次都从 BaseXxx 重新加起），ContinueGame 里那次可以保留，不会叠加。
            player.RecomputeStats();

            // ⚠️ 非环境辐射的账必须**读档后重建一次**（审计 2026-12-13 抓到的真 bug）。
            //    NonEnvRadioactive 的每条来源账（间隔 / 伤害 / 倒计时）只存在内存里，
            //    不在 BuffData 里 —— RestoreFromSave 只恢复了 Id/Stacks/Turns，
            //    于是 _sources 是空的 → IsExpired 为 true → 下一场战斗第一步就被删掉，
            //    玩家背包里明明还带着放射矿，却一滴血都不掉。
            //
            //    放在这里（而不是 SaveData 里加一个字典）的理由：
            //      账本来就能从背包**推导**出来，存一份反而多一个可能与背包不一致的状态源；
            //      重建的唯一代价是倒计时复位，而读档本身就是换了个进程，复位是合理的。
            //    顺序要求：必须在 RestoreFromSave 之后（那时背包/饰品栏才就位）。
            player.SyncRadiationBuff();

            return true;
        }

        private static void ImportDialogueHistory(PlayerData player)
        {
            if (player.LastHybertyConversationLayer <= 0) return;
            var seen = player.SeenHybertyConversations;
            if (seen == null)
            {
                seen = [];
                foreach (var (layer, id) in new[] { (2, 2), (4, 5), (5, 6), (6, 7), (7, 8), (8, 11), (9, 12) })
                    if (player.LastHybertyConversationLayer >= layer) seen.Add(id);
            }
            var profile = Profile.Current;
            int previous = profile.SeenHybertyConversations.Count;
            profile.SeenHybertyConversations.UnionWith(seen);
            int minimum = 1 + profile.SeenHybertyConversations.Count;
            if (previous == profile.SeenHybertyConversations.Count && profile.HybertyEncounterCount >= minimum) return;
            profile.HybertyEncounterCount = Math.Max(profile.HybertyEncounterCount, minimum);
            Profile.Save();
        }

        /// <summary>
        /// 把「走过 / 搜过 / 开局道具已发」点回地图上。
        ///
        /// 编号是压平的（`row * Cols + col`），越界说明存档坏了 —— 跳过并提示，
        /// 因为一格越界不该让整局读不进来。
        /// </summary>
        private static void ApplyProgress(SaveData data, Room[][] map)
        {
            int cols = map.Length > 0 ? map[0].Length : 0;
            int total = map.Length * cols;
            int skipped = 0;

            foreach (int index in data.Visited ?? [])
            {
                if (index < 0 || index >= total) { skipped++; continue; }
                map[index / cols][index % cols].IsVisited = true;
            }
            foreach (int index in data.Cleaned ?? [])
            {
                if (index < 0 || index >= total) { skipped++; continue; }
                map[index / cols][index % cols].IsCleaned = true;
            }

            foreach (var (index, lines) in data.RoomLogs ?? [])
            {
                if (index >= 0 && index < total && lines != null)
                    map[index / cols][index % cols].ExplorationLog.AddRange(lines);
            }

            foreach (int index in data.UsedPickaxeCaches ?? [])
            {
                if (index >= 0 && index < total &&
                    map[index / cols][index % cols] is LostCompound.Rooms.Types.BossRoom boss)
                    boss.PickaxeCacheUsed = true;
            }

            foreach (int index in data.ConsumedOreVeins ?? [])
            {
                if (index < 0 || index >= total) { skipped++; continue; }
                map[index / cols][index % cols].ConsumeOreVein();
            }

            // 起始房间的「开局道具已发放」：不恢复的话，读档后再回起点会再发一轮三选一
            if (data.StartItemsGiven)
            {
                foreach (Room[] row in map)
                {
                    foreach (Room room in row)
                    {
                        if (room is StartRoom start)
                        {
                            start.RestoreStartItemsGiven(true);
                        }
                    }
                }
            }

            if (skipped > 0)
            {
                Console.WriteLine($"[存档] 有 {skipped} 个格子编号超出地图范围，已忽略。");
            }
        }

        private static List<Item> BuildItems(List<ItemData> source, string where)
        {
            List<Item> result = [];
            foreach (ItemData d in source ?? [])
            {
                Item item = ItemFactory.Create(d.Id, d.Count);
                if (item == null)
                {
                    Console.WriteLine($"[存档] {where}里有未知道具 ID {d.Id}，已跳过。");
                    continue;
                }
                // 实例状态（耐久 / 已承伤次数 / 倒计时）—— 只有实现了 IItemState 的道具才有
                if (item is IItemState stateful && d.State != null)
                {
                    stateful.LoadState(d.State);
                }
                result.Add(item);
            }
            return result;
        }

        private static List<Buff> BuildBuffs(List<BuffData> source)
        {
            List<Buff> result = [];
            foreach (BuffData d in source ?? [])
            {
                Buff buff = BuffFactory.Create(d.Id, d.Stacks, d.Turns);
                if (buff == null)
                {
                    Console.WriteLine($"[存档] 未知 buff ID {d.Id}，已跳过。");
                    continue;
                }
                // 实例级标记：BuffFactory 只会传 Id/Stacks/Turns，这里把"是否跨战斗"补回去
                buff.RestoreSurvivesBattleEnd(d.SurvivesBattleEnd);

                // 总回合数（缺氧的衰减靠它算「已过几个回合」）。
                // 旧存档没有这个字段 → 反序列化成 0 = 不知道；此时**不灌**，
                // 让 TotalTurns 退回默认的「= 剩余回合」，行为与加字段前一致。
                if (d.TotalTurns != 0)
                {
                    buff.RestoreTotalTurns(d.TotalTurns);
                }
                result.Add(buff);
            }
            return result;
        }
    }
}
