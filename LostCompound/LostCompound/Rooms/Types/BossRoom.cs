// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment;
using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Monsters.Boss;
using LostCompound.Monsters.Elite;
using LostCompound.Rooms;

using LostCompound.Tools.Players;

namespace LostCompound.Rooms.Types
{
    public sealed class BossRoom : Room
    {
        public bool PickaxeCacheUsed { get; set; }

        public BossRoom(Environment environment) : base(RoomType.Boss, environment)
        {
        }

        public override void OnEnter(Player p)
        {
            if (!IsCleaned)
            {
                Console.WriteLine("首领现身了！");
                // 层数与 FightRoom 同一口径：读全局进度，本房间只读不写。
                List<Monster> monsters = CreateEncounter(p, EnvKind, p.IsDebugExploration);

                // 注意：类 Tools 与命名空间 LostCompound.Tools 同名，简单名 Tools 会被解析成
                // 命名空间，因此这里必须写全限定名 LostCompound.Tools.Tools。
                int initialCount = monsters.Count;
                BattleResult result = LostCompound.Tools.Tools.RunBattleWithResult(p, monsters, Environment);
                if (result is BattleResult.Victory or BattleResult.Escaped)
                {
                    IsCleaned = true;
                    // Boss 死了 = 这一层的威胁解除。设计文档 §7.4 要求「击杀 Boss 后
                    // 删除 EnvRadioactive」—— 这里就是那个回调点。
                    //
                    // 为什么放在「赢了」分支里而不是 RunBattle 里：
                    //   RunBattle 不认识「谁算 Boss」，它手上只有 List<Monster>；
                    //   而 Boss 之所以是 Boss，正是**这个房间**决定的（CreateBoss）。
                    //   判定权跟着决策权走，别让 Tools 反过来猜。
                    //
                    // 为什么环境要自己重写 OnBossDefeated 而不是这里直接清 buff：
                    //   只有放射性区域这一层有环境辐射 buff，别的环境什么都不做；
                    //   把「清哪个 buff」的知识留在环境里，BossRoom 不用认识未来的每一个环境状态。
                    if (result == BattleResult.Victory)
                    {
                        Environment?.OnBossDefeated(p);
                        p.GrantExtraMaterials(initialCount);
                        if (++p.BossVictories % 3 == 0) p.GrantAccessoryReward(choose: true);
                    }

                    if (GameProgress.Layer >= GameProgress.LastLayer)
                    {
                        // 本局最后一层 Boss = 通关（层数每局不一样，普通 10-12 / 困难 7-11）。
                        Console.WriteLine("恭喜通关！你走完了全部 " + GameProgress.LastLayer + " 层。");
                        if (result == BattleResult.Escaped) p.LandOutsideBossRoom();
                        p.MarkGameCleared(result == BattleResult.Escaped);
                    }
                    else
                    {
                        // 举牌而不是当场换图：地图/生成器/分栏界面都在 RunMainLoop 手里，
                        // 见 Player.NextLayerRequested 的注释。
                        //
                        // ⚠️ 这里**不再打印「通往下一层的阶梯出现了」**（Hyberty 2026-11-22）：
                        //   换层现在要玩家在主循环里输入 -1 才发生（B 方案），
                        //   那句话由主循环在真正等待输入时打 —— 打在这里会被主循环开头的
                        //   清屏擦掉（每屏都清），玩家根本看不到。
                        p.RequestNextLayer();
                    }
                }
            }
            else
            {
                Console.WriteLine("你回到了首领房间。");
            }
        }

        /// <summary>
        /// 这一层的 Boss 是谁。**按环境查表**（Hyberty 2026-11-22：沙葬者是沙漠层专属 Boss）。
        ///
        /// 为什么按 <see cref="Environment.Type"/> 而不是按层数：
        ///   层数与环境的对应不是死的（第 2 层起玩家可以自选环境，见 EnvironmentCatalog.ForLayer），
        ///   同一个层数在不同局里可能是不一样的图。按环境选才能保证「进沙漠 → 打沙葬者」。
        ///
        /// 为什么默认是龙：龙是第 1 层（熔岩瀑布）的 Boss，也是其余所有还没配专属 Boss 的环境的兜底。
        ///   将来每张图加专属 Boss，在这里加一条 case 即可，别的地方不用动。
        /// </summary>
        internal static List<Monster> CreateEncounter(Player player, EnvType envKind, bool debugEncounter)
        {
            Monster boss = CreateBoss(player, envKind, debugEncounter);
            if (boss is Hyberty) return [boss];
            if (boss is DirectorCui)
            {
                List<Monster> group = [boss];
                if (Difficulty.IsHard || Random.Shared.Next(2) == 0) group.Add(new ExamWorm());
                if (Random.Shared.Next(100) < (Difficulty.IsHard ? 20 : 10)) group.Add(new ExamWorm());
                return group;
            }
            if (boss is Dragon dragon && GameProgress.Layer > 3)
                return [dragon, new DragonKnight(dragon)];
            return [boss, .. MobSpawner.SpawnExtras(envKind, GameProgress.Layer)];
        }

        private static Monster CreateBoss(Player player, EnvType envKind, bool debugEncounter)
        {
            return envKind switch
            {
                EnvType.Desert => new SandBurial(),
                EnvType.FoggedCity => new DirectorCui(GameProgress.Layer),
                EnvType.FloodedCavern => new Tidecaller(),
                EnvType.RadioactiveArea when GameProgress.Layer == GameProgress.LastLayer =>
                    new Hyberty(player, !debugEncounter && Hyberty.CanUseWindowEnding, debugEncounter),
                _ => new Dragon(),
            };
        }

        public override void OnLeave(Player p)
        {
        }
    }
}
