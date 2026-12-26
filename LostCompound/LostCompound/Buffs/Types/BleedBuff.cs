// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Buffs;

using LostCompound.Tools.Players;

namespace LostCompound.Buffs.Types
{
    /// <summary>
    /// 流血（设计文档 3.2 技能 6）。DOT 机制已删除，全部周期性伤害改由本类承担。
    ///
    /// 数值语义（按你的口径，与旧 DOT 不同，务必看清）：
    ///   - Stacks = **每回合扣血数**（不是「层数 × 1 点」的层数概念）。
    ///     例：现在 7 点，再挂一个 5 点 → min(7 + 5, 10) = 10 点，而不是 12 层。
    ///   - Stacks 上限 10，由基类 AddStacks 按 MaxStacks 夹取。
    ///   - RemainingTurns = 剩余回合，每结算一次 -1，归零则该 buff 失效（由 Tools.ApplyBuffs 移除）。
    ///   - 同类叠加：伤害取 min(现有 + 新增, 10)，剩余回合取两者之和
    ///     （相加是为了保持旧 DOT 的 AddDotDuration 就是 += 累加的语义）。
    ///
    /// 例（你给的验收例子）：现在 7 点、剩 2 回合，再挂「5 点、3 回合」
    ///   → 伤害 min(7+5,10) = 10；剩余回合 2 + 3 = 5。
    ///
    /// 为什么伤害走玩家受伤管线（玩家侧 <c>TakeDotDamage</c> → <c>TakeDamage</c>）而不是直接 Hp -= X：
    /// 这是上一轮定下的口径，保持不变 —— 护盾吸收、防御减免、状态栏刷新都在 TakeDamage 里，
    /// 绕开它就会出现「同样是每回合扣血、行为却不一致」的静默偏差。
    /// （后来玩家侧多了一层 <c>TakeDotDamage</c>：它只是先问装备要不要吸收这一跳
    ///   —— 斗篷的「吸收 20 点 DOT 后破损」—— 剩下的残量照旧走 TakeDamage，口径不变。
    ///   之所以要分入口，是因为「这一跳是 DOT」的信息只有本类知道，见该方法注释。）
    ///
    /// 待确认项：困难模式的「每回合扣 2」需要难度系统，目前项目还没有难度概念，
    ///   所以这里只按存进来的伤害值结算，困难难度做出来后按难度对伤害乘 2。
    /// </summary>
    public sealed class BleedBuff(int damagePerTurn, int turns, bool survivesBattleEnd = false) : Buff(damagePerTurn, turns, survivesBattleEnd)
    {
        public override string Name => "流血";

        /// <summary>负面状态（硫磺的随机减益会抽到它）。</summary>
        public override bool IsDebuff => true;

        /// <summary>本 buff 的 ID（见 <see cref="BuffIds"/>）。</summary>
        public override int Id => BuffIds.Bleed;

        /// <summary>
        /// 流血的显示文案。**「伤害」这个词只能出现在这里** ——
        /// 它是流血的语义，不是所有 buff 的语义，所以由本子类自己声明，
        /// 而不是让显示层（Player.RefreshBuffBox）替所有 buff 写死。
        ///
        /// 时长段直接走 <see cref="Buff.RemainingTurnsText"/>（已含「剩余」前缀或「永久」），
        /// 不要再自己拼「剩余」。
        ///
        /// 文案刻意压短：Buff 框只有 2 行、宽度跟地图框，写长了会被 Clamp 截掉。
        /// 所以用「伤」而不是「伤害」，并用空格代替「 · 」分隔。
        /// </summary>
        public override string Describe() =>
            "每回合" + TickDamage + " 点伤害 · " + RemainingTurnsText;

        /// <summary>每回合伤害上限（设计文档 3.2 技能 6：「上限 7（困难 10）」）。</summary>
        public override int MaxStacks => DifficultyValues.BleedMaxDamagePerTurn;

        /// <summary>
        /// 每回合伤害上限的**普通档**参考值（文档里的 7）。
        ///
        /// ⚠️ 不要用它去夹伤害：真正夹取的是 <see cref="MaxStacks"/>（按难度取值）。
        /// 这里留一个常量只是因为别处的注释和播报要引用「文档写的那个数」。
        /// </summary>
        public const int MaxDamagePerTurnNormal = 7;

        /// <summary>
        /// 本次结算的扣血量 = 每回合伤害。
        /// 保留这个属性名是为了让调用处读起来仍是「这一跳扣多少」，而不是「效果量」。
        /// </summary>
        public int TickDamage => Stacks;

        /// <summary>
        /// 玩家身上的结算。走 TakeDotDamage 的原因见该方法注释（它需要知道「这一跳是 DOT」），
        /// 而 TakeDotDamage 内部最终仍然调 <see cref="Player.TakeDamage"/> ——
        /// 「护盾吸收、防御减免、状态栏刷新都走 TakeDamage」这条口径没有变，只是多了一层
        /// 「先问装备要不要吸收」的入口。顺序：先扣血、再走剩余回合 -1 ——
        /// 这样最后 1 回合也会真的结算一次。
        /// </summary>
        public override void OnTurnTick(Player owner)
        {
            if (IsExpired) return;
            Console.WriteLine(" 你受到 " + TickDamage + " 点流血伤害 流血 x" + Stacks);
            owner.TakeDotDamage(TickDamage);
            ConsumeTurn();
        }

        /// <summary>怪物身上的结算（白磷/红磷/磷化剑挂上去的就是这个）。</summary>
        public override void OnTurnTick(Monster owner)
        {
            if (IsExpired) return;
            Console.WriteLine(owner.Name + " 受到 " + TickDamage + " 点流血伤害 流血 x" + Stacks);
            owner.TakeDamage(TickDamage);
            ConsumeTurn();
        }
    }
}
