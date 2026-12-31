// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Buffs;
using LostCompound.Buffs.Types;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Elite
{
    /// <summary>
    /// 洞潜僵尸（DESIGN §6「地图 2 水淹洞穴」，**精英**）。
    ///
    /// 数值（文档 + Hyberty补全）：**75 血**、打 10、def 2。
    /// 机制（文档原文）：「每回合 10% 自动死亡；50%（困难 70%）上 4 种 debuff 之一」。
    ///
    /// 每回合只做一件事，按顺序判定：
    ///   ① **10% 自动死亡** —— 自己归零（体力耗尽），由 RemoveDeadMonsters 统一收尸；
    ///   ② 否则 **50%** 给玩家挂 4 种 debuff 里的**随机一种**；
    ///   ③ 都没有发生 → 普通攻击。
    ///
    /// 4 种 debuff 与持续回合（Hyberty裁定：减压病 3 回合、碱中毒 5 回合；
    /// 缺氧文档写 5、搅乱泥沙文档写 1）：
    ///   · 减压病 <see cref="DecompressionSickness"/>：-1 STR / -2 ATK
    ///   · 呼吸性碱中毒 <see cref="RespiratoryAlkalosis"/>：每回合 -2 血
    ///   · 搅乱泥沙 <see cref="MuddyWater"/>：这一回合打不开背包
    ///   · 缺氧 <see cref="Hypoxia"/>：每回合 -0.1 STR，5 回合后恢复
    ///
    /// ⚠️ 困难模式（概率 70%）还没做 —— 难度系统落地时把 <see cref="DebuffChance"/> 改成按难度取值即可。
    /// </summary>
    public sealed class DiverZombie : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            PlannedOption == 2 ? new(Damage) : default;

        /// <summary>每回合自己猝死的概率（文档：10%）。</summary>
        public const double SelfDeathChance = 0.1;

        /// <summary>每回合挂 debuff 的概率（文档：50%，困难 70%）。</summary>
        public static double DebuffChance => DifficultyValues.DiverZombieDebuffChance;

        /// <summary>各 debuff 的持续回合（Hyberty裁定 / 文档）。</summary>
        public const int DecompressionTurns = 3;
        public const int AlkalosisTurns = 5;
        public static int MuddyWaterTurns => DifficultyValues.MuddyWaterTurns;
        public const int HypoxiaTurns = 5;

        public DiverZombie()
        {
            Type = MonsterType.DiverZombie;
            Name = "洞潜僵尸";
            Hp = 75;
            Damage = 10;
            Def = 2;
            Shield = 0;
            SkipTurn = 0;
        }

        public override MonsterRank Rank => MonsterRank.Elite;

        public override void Attack(Player p)
        {
            Console.WriteLine("洞潜僵尸拽住了你！");
            p.TakeDamage(Damage);
        }

        public override void TakeDamage(double dmg)
        {
            TakeDamageWithDefaultLog(dmg);
        }

        protected override int RollIndex(int count) => Random.Shared.Next(count);

        /// <summary>
        /// 回合开始摇三件事（原来在 OnMonsterTurn 里连摇三次）：
        ///   0 = 自己猝死（它这回合什么都不做）
        ///   1 = 挂 debuff
        ///   2 = 普通攻击
        /// 一次摇完存起来，执行时复用 —— 否则「显示打 N」和「实际挂 debuff」对不上。
        /// </summary>
        public override void PlanIntent(Player p)
        {
            if (Random.Shared.NextDouble() < SelfDeathChance) { SetPlannedOption(0); return; }
            if (Random.Shared.NextDouble() < DebuffChance) { SetPlannedOption(1); return; }
            SetPlannedOption(2);
        }

        /// <summary>
        /// 意图：`0` 表示它这回合自己就没了 / `???` 表示要挂 debuff（确定不是攻击但不揭示是哪种）/
        /// 否则是普通攻击。
        /// </summary>
        public override string IntentText()
        {
            return PlannedOption switch
            {
                0 => "0",
                1 => "???",
                _ => "打 " + Damage.ToString("F0"),
            };
        }

        public override void OnMonsterTurn(Player p)
        {
            // 跳过检查**不在这里做**：战斗循环（Tools.RunBattle）在调用 OnMonsterTurn 之前
            // 已经统一调过一次 m.TryConsumeSkipTurn() 并 continue 掉了。
            // 这里再调一次会把「跳过 1 回合」扣成 2 点库存 —— 热硫的 1 回合、压缩沙瓶的 2 回合
            // 都会因此缩水一半（探针 probe_skip 抓到过）。

            switch (TakePlannedOption(3))
            {
                case 0:
                    // ① 10% 自己猝死
                    Console.WriteLine(Name + "的体力耗尽了，沉了下去。");
                    Hp = 0;
                    return;
                case 1:
                    // ② 50% 挂一种 debuff
                    ApplyRandomDebuff(p);
                    return;
                default:
                    // ③ 否则普通攻击
                    Attack(p);
                    return;
            }
        }

        /// <summary>从 4 种 debuff 里随机挂一种（同类叠加由 Player.AddBuff 的 MergeFrom 处理）。</summary>
        private void ApplyRandomDebuff(Player p)
        {
            int roll = Random.Shared.Next(4);
            switch (roll)
            {
                case 0:
                    p.AddBuff(new DecompressionSickness(1, DecompressionTurns));
                    Console.WriteLine($"减压病：STR -{DecompressionSickness.StrLossPerStack}，ATK -{DecompressionSickness.AtkLossPerStack}，持续 {DecompressionTurns} 回合。");
                    break;
                case 1:
                    p.AddBuff(new RespiratoryAlkalosis(1, AlkalosisTurns));
                    Console.WriteLine($"呼吸性碱中毒：每回合 {RespiratoryAlkalosis.DamagePerStack} 点伤害，持续 {AlkalosisTurns} 回合。");
                    break;
                case 2:
                    p.AddBuff(new MuddyWater(1, MuddyWaterTurns));
                    Console.WriteLine($"泥沙堵住了背包，接下来 {MuddyWaterTurns} 回合无法打开。");
                    break;
                default:
                    p.AddBuff(new Hypoxia(1, HypoxiaTurns));
                    Console.WriteLine("你缺氧了！每回合 -0.1 STR（" + HypoxiaTurns + " 回合）");
                    break;
            }
        }
    }
}
