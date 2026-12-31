// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Normal
{
    /// <summary>
    /// **水蛭**（设计文档 §6「地图 2 · 水淹洞穴」专属怪，Hyberty 2026-11-08 定）。
    ///
    /// 初始生命 10，吸血上限 200，防御 0，打 5。
    ///
    /// 行为（每回合掷一次）：
    ///   · **70% 攻击**：造成 5 点伤害，然后**吸走玩家实际掉血量的 70%** 回补自己（困难模式 100%，难度系统未做）；
    ///   · **30% 不动**：这一回合什么都不做。
    ///
    /// 为什么吸血按「玩家实际掉的血」算，而不是按名义攻击力 5：
    ///   Hyberty 裁定口径是「吸取伤害的血量」。按名义值算的话，玩家叠了 DEF 和盾、
    ///   实际一滴血没掉，水蛭照样能回 3.5 —— 那就不叫吸血，叫凭空回血。
    ///   所以 <see cref="Player.TakeDamage"/> 现在会返回真实掉血量，这里直接用它的返回值：
    ///   被盾完全挡下时返回 0，水蛭就吸不到东西（会打一行提示，不让玩家以为是 bug）。
    ///
    /// 设计意图：它开局只有 10 血（一刀就能砍死），但只要放着不管，靠吸血能涨到 200。
    ///   所以玩家面对它的决策是「**赶紧先杀它**」，而不是先清别的怪 ——
    ///   这正是水淹洞穴那张图想要的节奏。
    /// </summary>
    public sealed class Leech : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            PlannedOption == 1 ? new(Damage) : default;

        /// <summary>档位：普通。</summary>
        public override MonsterRank Rank => MonsterRank.Normal;

        /// <summary>初始血量（Hyberty：10）。</summary>
        public const double BaseHp = 10;

        /// <summary>血量上限（Hyberty：200）—— 吸血最多回补到这里。</summary>
        public const double MaxHpCap = 200;

        public const double BaseDef = 0;
        public const double BaseDamage = 5;

        /// <summary>
        /// 吸血比例：吸走「玩家实际掉血量」的多少来回补自己（§6：普通 0.7 / 困难 1.0）。
        ///
        /// 原本是 const（0.7），困难档 1.0 的注释写着「待难度系统」，现在系统有了，
        /// 常量换成读 <see cref="DifficultyValues.LeechDrainRatio"/>。
        /// </summary>
        private static double DrainRatio => DifficultyValues.LeechDrainRatio;

        /// <summary>每回合发动攻击的概率（Hyberty：0.7 攻击 / 0.3 不动）。</summary>
        public const double AttackChance = 0.7;

        public Leech()
        {
            Type = MonsterType.Leech;
            Name = "水蛭";
            Hp = BaseHp;
            Damage = BaseDamage;
            Def = BaseDef;
            Shield = 0;
            SkipTurn = 0;
        }

        /// <summary>
        /// 按预告行动，攻击时按玩家实际掉血量吸血。
        ///
        /// 注意吸血是**回补自己**（`Hp` 上涨，上限 <see cref="MaxHpCap"/>），
        /// 不是给玩家挂 debuff —— 所以走的完全是怪物自己的血量，与 buff 系统无关。
        /// </summary>
        public override void Attack(Player p)
        {
            if (TakePlannedOption(2) == 0)
            {
                Console.WriteLine(Name + "蜷缩着，没有动弹。");
                return;
            }

            // 返回值 = 玩家实际掉的血（被盾全挡下时是 0）
            double hpLost = p.TakeDamage(Damage);
            double drain = hpLost * DrainRatio;

            if (drain <= 0)
            {
                Console.WriteLine(Name + "扑了个空，一滴血也没吸到。");
                return;
            }

            double before = Hp;
            Hp = Math.Min(MaxHpCap, Hp + drain);
            Console.WriteLine(Name + "吸走了你 " + drain.ToString("F1") + " 点血（自身 " +
                              before.ToString("F1") + " → " + Hp.ToString("F1") + "）");
        }

        public override void PlanIntent(Player p) => SetPlannedOption(RollIndex(2));
        public override string IntentText() => PlannedOption == 1 ? $"打 {Damage:F0}" : "0";
        public override void OnMonsterTurn(Player p)
        {
            Attack(p);
        }

        /// <summary>受到伤害：走基类骨架（恒等预处理 → DEF 减免 → 护盾）。水蛭没有特殊抗性。</summary>
        public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);

        /// <summary>护盾吃光整刀时的播报。</summary>
        protected override void LogShieldAbsorbed()
        {
            Console.WriteLine(Name + "的护盾挡下了伤害！（剩余护盾：" + Shield.ToString("F1") + "）");
        }

        /// <summary>实际扣血时的播报。</summary>
        protected override void LogDamageTaken(double hpLoss)
        {
            Console.WriteLine(Name + "受到 {0:F1} 点伤害。", hpLoss);
        }

        protected override int RollIndex(int count) => Random.Shared.NextDouble() < AttackChance ? 1 : 0;
    }
}
