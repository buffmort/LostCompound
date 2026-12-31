// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Elite
{
    /// <summary>
    /// 穿模骆驼（DESIGN §6「地图 3 沙漠」，**精英**）。
    ///
    /// 文档原文：「50 血；20%（困难 30%）穿模（跳过玩家回合）；Hard 前两回合必跳过；打 5」。
    ///
    /// 三条落地口径：
    ///   ① **打 5 是固定伤害**，不走 `Calculator.CalculateAttack`（文档给的就是一个数；
    ///      按固定伤害结算）。走 <see cref="Player.TakeDamage"/>，
    ///      照常过 DEF 与护盾 —— 与食人鱼同一口径。
    ///   ② **穿模 = 让玩家跳过下一回合**：`p.AddSkipTurn(1)`，由战斗循环的
    ///      `TryConsumeSkipTurn` 消费（与热硫/压缩沙瓶跳过怪物是同一套机制）。
    ///      穿模的这一回合**不攻击**（它把玩家卡住了，不是顺便再踹一脚）。
    ///   ③ **困难模式的 30% 与「Hard 前两回合必跳过」还没做**（难度系统未做）。
    /// </summary>
    public sealed class Camel : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            PlannedOption == 1 ? new(Damage) : default;

        /// <summary>血量（文档：50）。</summary>
        public const double MaxHp = 50;

        /// <summary>穿模概率（文档：20%，困难 30%）。</summary>
        public static double PhaseThroughChance => DifficultyValues.CamelPhaseThroughChance;

        /// <summary>每次造成的固定伤害（文档：打 5）。</summary>
        public const double BiteDamage = 5;

        public Camel()
        {
            Type = MonsterType.Camel;
            Name = "穿模骆驼";
            Hp = MaxHp;
            Damage = BiteDamage;
            Def = 0;
            Shield = 0;
            SkipTurn = 0;
        }

        public override MonsterRank Rank => MonsterRank.Elite;

        public override void Attack(Player p)
        {
            Console.WriteLine("穿模骆驼踢了你一脚！");
            p.TakeDamage(Damage);
        }

        public override void TakeDamage(double dmg)
        {
            TakeDamageWithDefaultLog(dmg);
        }

        protected override int RollIndex(int count) => Random.Shared.Next(count);

        /// <summary>回合开始摇：0 = 穿模（玩家这回合动不了），1 = 踢人。</summary>
        public override void PlanIntent(Player p)
        {
            SetPlannedOption(Random.Shared.NextDouble() < PhaseThroughChance ? 0 : 1);
        }

        /// <summary>意图：穿模会让玩家动不了，比攻击更该让玩家提前知道。</summary>
        public override string IntentText()
        {
            return PlannedOption == 0 ? "穿模" : "打 " + Damage.ToString("F0");
        }

        public override void OnMonsterTurn(Player p)
        {
            // 跳过检查**不在这里做**：战斗循环（Tools.RunBattle）在调用 OnMonsterTurn 之前
            // 已经统一调过一次 m.TryConsumeSkipTurn() 并 continue 掉了。
            // 这里再调一次会把「跳过 1 回合」扣成 2 点库存 —— 热硫的 1 回合、压缩沙瓶的 2 回合
            // 都会因此缩水一半（探针 probe_skip 抓到过）。

            // 穿模：它从模型里穿过去，玩家这一回合没法动
            // 骰子已经在 PlanIntent 里摇好（TakePlannedOption），这里不再掷
            if (TakePlannedOption(2) == 0)
            {
                Console.WriteLine("穿模骆驼从你身上穿了过去。下回合无法行动！");
                p.AddSkipTurn(1);
                return;
            }

            Attack(p);
        }
    }
}
