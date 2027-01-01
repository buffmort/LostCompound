// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Tools.Players;

// ⚠️ `Environment` 必须显式指到我们的环境基类：不写这一行会解析成 System.Environment，
//    于是 `Environment env = p.CurrentEnvironment;` 会报 CS0723（无法声明静态类型的变量）。
//    与 DebugMenu.cs 顶部同一处理。
using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment.Environments;   // FloodedCavern：潮涌要调它的 ForceSurge

namespace LostCompound.Monsters.Boss
{
    /// <summary>每两次实际行动发动潮涌。出水口被堵时改为攻击。</summary>
    public sealed class Tidecaller : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            Attacking ? new(Strike) : default;

        private bool Attacking => !IsSurgeTurn || BattleEnvironment?.IsWaterSourceBlocked == true;
        private double Strike => Damage + ((BattleEnvironment as FloodedCavern)?.WaterLevel ?? 0) / 5;

        /// <summary>
        /// 档位：**Boss**。占掉水淹洞穴 <c>BossRoom</c> 的位置（原先那层是龙），
        /// 与沙葬者占沙漠层完全对称。
        /// </summary>
        public override MonsterRank Rank => MonsterRank.Boss;

        // ==================== 数值（全部来自设计书） ====================

        /// <summary>
        /// 普通攻击力。
        /// 设计书：Basic = 2 + 3×√9 = 11，对 DEF 5 的玩家约 8~9 伤。
        /// </summary>
        public const int AttackDamage = 11;

        public static int SurgeWater => DifficultyValues.TidecallerSurgeWater;

        /// <summary>潮涌成功吸水时自身恢复的 HP。</summary>
        public const int SurgeHeal = 6;

        /// <summary>潮涌间隔：每 2 次**它自己出手**发动一次。</summary>
        public const int SurgeEvery = 2;

        /// <summary>
        /// 血量。设计书中「Boss 70 血」。
        ///
        /// 为什么是 70 而不是龙那种 80：它的收益全在回血上，
        /// 血再堆高会让「堵住之后的对轰」拖过水位的死亡线，反而更逼玩家赌。
        /// </summary>
        private const double BaseHp = 70;

        /// <summary>防御。设计书没写；沿用龙/沙葬者那一档的 5。</summary>
        private const double BaseDef = 5;

        /// <summary>掉落（环境可能整体压制，沙漠/水淹洞穴都有各自的掉落规则）。</summary>
        public const int MinLootSand = 0;
        public const int MaxLootSand = 0;

        /// <summary>它自己已经真出手过几次（被跳过的回合不算，见类注释）。</summary>
        private int _turnsTaken;

        public Tidecaller()
        {
            Type = MonsterType.Tidecaller;
            Name = "涨潮者";

            Hp = BaseHp;
            Damage = AttackDamage;
            Def = BaseDef;
            Shield = 0;
            SkipTurn = 0;
        }

        // ==================== 意图 ====================

        /// <summary>
        /// 本次出手是不是潮涌回合。
        ///
        /// 与沙葬者的 <c>IsDevourTurn</c> 同一算法：+1 是这一次的序号，
        /// 能被 2 整除就是潮涌 → 第 1 次普攻、第 2 次潮涌、第 3 次普攻……
        /// </summary>
        public bool IsSurgeTurn => (_turnsTaken + 1) % SurgeEvery == 0;

        /// <summary>
        /// 意图：潮涌要提前告诉玩家，否则玩家没法决定「这一回合要不要先堵水」。
        ///
        /// 潮涌回合统一显示「潮涌」，不区分出水口堵没堵 ——
        /// 玩家在**自己回合里**才可能用热硫，回合开始显示时的堵住状态到执行时早就变了。
        /// 与沙葬者「吞噬」同样只报技能名，不报会骗人的数值。
        /// </summary>
        public override string IntentText()
        {
            return Attacking ? $"打 {Strike:F0}" : "潮涌";
        }

        /// <summary>
        /// 意图完全由「第几次出手」决定，不摇骰子。
        /// 仍要显式 <see cref="Monster.SetPlannedOption"/>：不调的话基类留着 -1，
        /// <see cref="Monster.TakePlannedOption"/> 会在出手时自己摇一个 —— 这里没有可摇的东西。
        /// </summary>
        public override void PlanIntent(Player p) => SetPlannedOption(0);

        // ==================== 出手 ====================

        public override void Attack(Player p)
        {
            Console.WriteLine(Name + "甩出一道水鞭，狠狠抽了过来！");
            p.TakeDamage(Strike);
        }

        public override void OnMonsterTurn(Player p)
        {
            // 回合头（「XXX的回合」）与跳过检查都在 Tools.RunMonsterTurns 里统一处理，
            // 走到这里 = 这一回合它真的要出手，计数可以安心 +1。
            _turnsTaken++;
            TakePlannedOption(1);   // 用掉本回合选项，与其它怪保持同一状态机

            if (_turnsTaken % SurgeEvery == 0)
            {
                Surge(p);
            }
            else
            {
                Attack(p);
            }
        }

        /// <summary>
        /// 潮涌。
        ///
        /// 两条分支的分界只有一个：<b>此刻</b>出水口堵没堵
        /// （<see cref="Environment.IsWaterSourceBlocked"/>，问的是玩家当前环境）。
        /// 不看回合开始的快照 —— 玩家在自己回合里丢热硫就能当场断它的粮。
        ///
        /// 未堵：水位由环境固定涨 <see cref="SurgeWater"/>（取代本回合的随机涨水），并自回 6 血。
        /// 已堵：吸水失败，这一回合退化成普通攻击（设计书「出水口已堵：无法吸水，本次改为普通攻击」）。
        /// </summary>
        private void Surge(Player p)
        {
            // 用战斗真正推进的那个环境（BattleEnvironment），不是 p.CurrentEnvironment ——
            // 调试战斗里玩家脚下没有房间，后者是 null，潮涌会静默变成「只回血不涨水」。
            Environment env = BattleEnvironment;
            bool blocked = env?.IsWaterSourceBlocked == true;

            if (blocked)
            {
                Console.WriteLine(Name + "扑向出水口，却发现那里被你堵死了 —— 它吸不到水！");
                Console.WriteLine(Name + "恼羞成怒，改为直接撞向你！");
                p.TakeDamage(Strike);
                return;
            }

            Console.WriteLine(Name + "张口狂吸，整片水域都朝它涌去！");

            // 涨水的**规则**留在环境里：这里只说「这一回合涨 SurgeWater」，具体多少由常量决定。
            // 环境不在（理论上不会，BossRoom 一定带环境）时也不报错，只是没有涨水这一步。
            if (env is FloodedCavern flooded)
            {
                flooded.ForceSurge(SurgeWater);
            }

            Hp += SurgeHeal;
            Console.WriteLine(Name + "恢复了 " + SurgeHeal + " 点生命！");
        }

        // ==================== 受伤 ====================

        /// <summary>
        /// 挨打走基类的通用流程（先过防御、再过护盾、最后扣血）。
        ///
        /// 它**没有护盾**（设计书没给，与龙不同）：生存全靠潮涌回血。
        /// 所以不需要覆写 <see cref="Monster.ResetShieldForTurn"/>，
        /// 基类的空实现就够了 —— 它的 Shield 永远是 0。
        /// </summary>
        public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);

        /// <summary>
        /// 它不掉骰子（意图完全由「第几次出手」决定），
        /// 但 <see cref="Monster.RollIndex"/> 在基类是抽象成员，必须实现。
        /// 这里的实现只在基类兜底路径（PlanIntent 没被调用的异常情况）才会被用到。
        /// </summary>
        protected override int RollIndex(int count) => count <= 0 ? 0 : Random.Shared.Next(count);
    }
}
