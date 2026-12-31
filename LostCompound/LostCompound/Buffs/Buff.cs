// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Tools;

using LostCompound.Tools.Players;

namespace LostCompound.Buffs
{
    /// <summary>
    /// 状态效果基类。每个效果是一个对象，挂在 Player 或 Monster 身上，
    /// 由战斗回合管线统一处理（见 Tools.RunBattle）。
    ///
    /// 为什么用对象而不是散落的字段？
    ///   以前持续伤害是 Player/Monster 上的两个字段（DotDamage/DotDuration），只能存在一种，
    ///   想加第二种持续伤害就要再加两个字段。对象化之后，挂几个就是几个，
    ///   而且每个 buff 的结算规则互不干扰。
    ///   DOT 字段与结算已按你的要求整体删除 —— 周期性伤害现在只有 buff 这一条出口。
    ///
    /// 注意：本类只负责「结算自己」，不负责「什么时候结算」——
    /// 时机统一由 Tools.ApplyBuffs 决定（大回合开场，收尸之前）。
    /// </summary>
    public abstract class Buff
    {
        /// <summary>
        /// 初始效果量与初始剩余回合。子类构造函数传进来，避免每个子类自己写一遍字段初始化。
        /// 这里不能直接给 Stacks 赋值：MaxStacks 是虚属性，赋值必须走 AddStacks 才能保证不超过上限。
        ///
        /// turns 传 <see cref="Permanent"/> 表示永久。**⚠️ 这里必须先判永久再 Math.Max** ——
        /// 否则 Math.Max(-1, 0) 会把它夹成 0，也就是"已到期"，永久 buff 一挂上就消失。
        /// </summary>
        protected Buff(int stacks, int turns, bool survivesBattleEnd = false)
        {
            SurvivesBattleEnd = survivesBattleEnd;
            AddStacks(stacks);
            RemainingTurns = turns == Permanent ? Permanent : Math.Max(turns, 0);
        }

        /// <summary>
        /// **战斗结束时是否保留**。默认 <c>false</c> —— 战斗结束由
        /// <see cref="Tools.ClearBuffs"/> 统一清空 <c>Player.Buffs</c>。
        ///
        /// ⚠️ 默认值必须是 false，这不是随手定的：
        ///   流血是「不自然衰减、只在剩余回合归零时消失」的机制，而 Player 是跨战斗复用的
        ///   同一个对象。若它跟着跨战斗，玩家会在**之后每一场战斗里**继续掉血 ——
        ///   而且不掉错、不报错，只是"怎么一直在流血"。
        ///
        /// 什么时候该传 true：这个效果本来就是"常驻到本局结束"的（诅咒、寄生、长期增益）。
        /// 传了就要想清楚**它怎么被清除** —— 没有清除手段的常驻 debuff 会让游戏无法平衡。
        ///
        /// 为什么它是构造参数而不是可写属性：生命周期应当由"造它的人"决定，不该运行期乱改。
        /// 但它**是实例级的**（同一个类可以这一件跨战斗、下一件不跨），所以**必须写进存档** ——
        /// `BuffFactory` 只会传 stacks/turns，重建出来的实例默认是 false；
        /// 不存的话，一件跨战斗 buff 读档后会**悄悄变成战斗内临时 buff**，下一场战斗就消失。
        /// 存档侧的处理见 <see cref="RestoreSurvivesBattleEnd"/> 与 <c>SaveRestorer.BuildBuffs</c>。
        /// </summary>
        public bool SurvivesBattleEnd { get; private set; }

        /// <summary>
        /// 读档专用：把存档里的标记灌回来。
        /// 为什么需要它：标记现在是**实例参数**（`new Xxx(stacks, turns, true)`），
        /// 同一个类可能这一件跨战斗、下一件不跨，所以重建实例时构造函数给不出正确值
        /// （`BuffFactory` 只会传 stacks/turns）。因此必须由存档层补一句。
        /// 用 `internal` 是为了不让游戏逻辑随手改它 —— 生命周期只该由构造决定。
        /// </summary>
        internal void RestoreSurvivesBattleEnd(bool survives) => SurvivesBattleEnd = survives;

        /// <summary>
        /// 这个 buff 的**总回合数**（用于「已经过了几个回合」的结算，如缺氧的逐回合衰减）。
        /// 默认就是剩余回合 —— 对不区分「已经过多久」的 buff，这两个数本来就是一回事。
        ///
        /// 为什么需要单独一个属性：有些 buff 的效果按「已过回合数」计算（缺氧 = -0.1 × 已过回合），
        /// 它必须记住挂上时的总回合数。读档时 <see cref="BuffFactory"/> 只能按「剩余回合」重建实例，
        /// 若没有这个值，总回合会被误当成剩余回合 → 已累计的衰减归零（存读档成了免费洗点）。
        /// 需要区分两者的子类覆写它，并配合 <see cref="RestoreTotalTurns"/>。
        ///
        /// 永久 buff 返回 <see cref="Permanent"/>（哨兵），与剩余回合的表示保持一致。
        /// </summary>
        public virtual int TotalTurns => IsPermanent ? Permanent : RemainingTurns;

        /// <summary>
        /// 读档专用：把存档里的总回合数灌回去。默认什么都不做 —— 总回合 = 剩余回合的 buff
        /// 不需要额外状态。子类若覆写 <see cref="TotalTurns"/>，必须同时覆写本方法把值写进自己的字段，
        /// 否则读档后「已过回合数」仍会归零。
        ///
        /// 用 `internal` 的理由同 <see cref="RestoreSurvivesBattleEnd"/>：这是存档层的例外通道，
        /// 游戏逻辑不该随手改它。
        /// </summary>
        internal virtual void RestoreTotalTurns(int totalTurns)
        {
        }

        /// <summary>显示名（如「流血」）。</summary>
        public abstract string Name { get; }

        /// <summary>
        /// 本 buff 的 ID（见 <see cref="BuffIds"/>）。由子类声明 —— 与 <see cref="Items.Item.Id"/> 同一做法。
        ///
        /// 为什么是抽象成员而不是在基类里放一个可写字段：ID 是**类型固有的身份**，
        /// 一个 buff 类对应一个编号，不该由「谁 new 了谁」决定，也不该在运行期被改。
        /// 写成 abstract 还有个副作用（好事）：新加一个 buff 子类时编译器会立刻报错，
        /// 逼着人补上 ID 与 <see cref="BuffFactory"/> 的登记，不会静默漏掉。
        /// </summary>
        public abstract int Id { get; }

        /// <summary>
        /// 效果量。**它的语义由各 buff 子类自己定义**，基类不规定单位：
        ///   - 流血里 = 每回合扣血数（不是「层数」）；
        ///   - 超雄综合症里 = 强度（当前实现并不读它）。
        /// 所以基类任何地方都不得把它当成「伤害」来用或来解释 ——
        /// 曾经基类注释写的是「流血里它的语义是每回合扣血数」，
        /// 结果第二个 buff（SuperMaleBuff，不扣血）一进来，注释就和事实矛盾了。
        ///
        /// 为什么流血那边改成伤害而不是层数：口径是「上限 10 管的是每回合伤害」——
        /// 现有 7 点再加 5 点应该变成 10 点，而不是 12 层。
        /// 这是**流血自己**的约定，写在 <see cref="BleedBuff"/> 里。
        /// </summary>
        public int Stacks { get; protected set; }

        /// <summary>效果量上限。默认不限 —— 上限也是各 buff 自己的规则（流血是 10）。</summary>
        public virtual int MaxStacks => int.MaxValue;

        /// <summary>
        /// 剩余回合：每结算一次 -1（由各 buff 在自己的 OnTurnTick 里走 ConsumeTurn），
        /// 归零则该效果失效。
        /// 通用规则：`ConsumeTurn` / `AddTurns` 只管数量，**「什么时候算一个回合」
        /// 由各 buff 自己在 OnTurnTick 里决定**（例如流血每次结算都走一回合，
        /// 而超雄只在玩家回合走一回合）—— 基类不假定结算节奏。
        ///
        /// 为什么单独存一个字段而不是把剩余回合并进 Stacks：
        ///   上限只约束「效果量」，而持续时间可以是任意长（同类叠加时相加），
        ///   两者混在一个数里就无法既夹取效果量又保留时长。
        /// </summary>
        public int RemainingTurns { get; private set; }

        /// <summary>
        /// 「永久」的剩余回合哨兵：构造时传它进来，这个 buff 就永不因回合数到期
        /// （<see cref="ConsumeTurn"/> 不会再递减，<see cref="IsExpired"/> 也不看回合数）。
        ///
        /// 为什么用哨兵而不是 int.MaxValue：
        ///   ① int.MaxValue 终究会走到 0（约 21 亿回合），不是真正的"永久"，
        ///      而且同类叠加时 AddTurns 相加会溢出去撞上限，行为含糊；
        ///   ② 状态栏会显示「剩余 2147483647 回合」，很难看也没信息量。
        ///   哨兵让「永久」成为显式表达的意图，显示层也能写成「永久」。
        ///
        /// 注意用 -1 而不是 0：0 已经是「已到期」的含义，不能复用。
        /// </summary> 
        public const int Permanent = -1;

        /// <summary>本 buff 是否为永久（构造时传了 <see cref="Permanent"/>）。</summary>
        public bool IsPermanent => RemainingTurns == Permanent;

        /// <summary>
        /// 是否已失效（该移除了）：剩余回合归零，或效果量为 0。
        /// 效果量为 0 也算失效 —— 留着它每回合什么都不做，只会在状态栏里显示一条假状态。
        /// **永久 buff 不受回合数约束**，只看效果量。
        ///
        /// ⚠️ 这条默认规则本身就是「按流血这类周期性伤害 buff 写的」：它假定「效果量归零 = 没意义」。
        /// 对**效果量与持续时间无关**的 buff（如「开关型」buff、只靠 RemainingTurns 计时的 buff）
        /// 这个默认值是错的。所以它是 virtual：这类子类自己覆写即可
        /// （例如改成 `=> RemainingTurns <= 0`），不必去改基类。
        /// </summary>
        public virtual bool IsExpired => (!IsPermanent && RemainingTurns <= 0) || Stacks <= 0;

        /// <summary>
        /// 叠加效果量（不超过 MaxStacks）。
        ///
        /// ⚠️ 中间用 <c>long</c> 累加再夹取，**不是**为了改数值，而是防 int 静默溢出：
        ///   <c>Stacks + n</c> 是 int + int，两个都接近 <see cref="int.MaxValue"/> 时
        ///   结果会绕成负数（int.MaxValue + int.MaxValue = -2），
        ///   于是 <c>Math.Min(负数, MaxStacks)</c> 得到一个**负的 Stacks**，
        ///   再由 <see cref="IsExpired"/>（Stacks &lt;= 0）判定该 buff 立即失效并移除。
        ///   实际触发路径：调试开关 127 连按两次 —— 第一次挂 <c>SuperMaleBuff(1, Buff.Permanent, true)</c>，
        ///   第二次走 MergeFrom → AddStacks(1) 叠加；真正危险的是有人把它写成
        ///   <c>SuperMaleBuff(int.MaxValue, ...)</c> 那种极端值（溢出让 +1000 STR 凭空消失）。
        /// 正常范围的输入结果逐字不变（long 的加法在 int 范围内与 int 加法完全一致）。</summary>
        public void AddStacks(int n)
        {
            Stacks = (int)Math.Clamp((long)Stacks + n, int.MinValue, MaxStacks);
        }

        /// <summary>
        /// 累加剩余回合。同类叠加时用「两者之和」——
        /// 与旧 DOT 的 AddDotDuration 就是 += 累加的语义保持一致。
        ///
        /// ⚠️ 与 <see cref="AddStacks"/> 同因同治：中间用 <c>long</c> 累加再夹取，只为防 int 静默溢出。
        ///   这里溢出更直接：<c>RemainingTurns + n</c> 绕成负数后，<c>Math.Max(负数, 0)</c> 把它变成 0，
        ///   回合管线于是判定 buff 已过期并移除 —— 正是调试 127 连按两次会丢掉 +1000 STR 的那条路径。
        /// 正常范围内的结果逐字不变。
        ///
        /// 永久 buff 叠加后仍是永久（"永久 + 3 回合" 不该变成 3 回合）。
        /// </summary>
        public void AddTurns(int n)
        {
            if (IsPermanent) return;
            if (n == Permanent)
            {
                RemainingTurns = Permanent;      // 叠加进来一个永久的 → 整体变永久
                return;
            }
            RemainingTurns = (int)Math.Clamp((long)RemainingTurns + n, 0, int.MaxValue);
        }

        /// <summary>结算一次剩余回合（每回合调用一次）。归零后 IsExpired 为真，由回合管线移除。
        /// 永久 buff 不递减 —— 这正是「无限持续」的实现方式。</summary>
        public void ConsumeTurn()
        {
            if (IsPermanent) return;
            RemainingTurns = Math.Max(RemainingTurns - 1, 0);
        }

        /// <summary>
        /// 同类叠加的**默认**规则（Hyberty 2026-11-08 定，全局适用）：
        ///   · **效果量取最高** —— `Stacks = max(现有, 新增)`，不相加；
        ///   · **时间叠加** —— `剩余回合 = 现有 + 新增`。
        ///
        /// 为什么不再「效果量相加」：以流血为例，7 点再中 5 点会变成 10（夹到上限），
        /// 于是**多挨几下就顶格**，越叠越没有意义；而「取最高」的语感是
        /// 「挨了更重的一下，之前的轻伤被覆盖」—— 玩家能读懂，数值也不会一叠就爆。
        /// 时间仍然相加，所以「反复中招」付出的是**持续时间**的代价，而不是数值膨胀。
        ///
        /// ⚠️ 这条规则对所有 buff 生效（含玩家侧的流血 / 锐化 / 超雄，怪物侧的磷灼烧 / 易伤）。
        ///    少数 buff 若真的需要「刷新而不是相加」，仍可覆写本方法。
        /// </summary>
        public virtual void MergeFrom(Buff other)
        {
            // 取最高：直接写 Stacks 会绕过 MaxStacks 夹取，所以仍然走一次「归零后 AddStacks」。
            // 用 long 中转只为与 AddStacks 内部的防溢出口径一致（这里不会溢出，纯一致性）。
            int merged = (int)Math.Max((long)Stacks, (long)other.Stacks);
            AddStacks(merged - Stacks);      // 差值可能是负数（新增更小时），AddStacks 会夹回合法区间

            AddTurns(other.RemainingTurns);  // 时间叠加（永久 buff 由 AddTurns 自己处理）
        }

        /// <summary>
        /// 减少效果量（如设计文档里的「万能药减 4 层流血」）。
        /// 减到 0 即 IsExpired，由回合管线负责移除。万能药本身尚未实现，这里先把口子留好。
        /// </summary>
        public void RemoveStacks(int n)
        {
            Stacks = Math.Max(Stacks - n, 0);
        }

        /// <summary>
        /// 这个 buff 是否**禁止玩家打开背包**（目前只有「搅乱泥沙」）。
        ///
        /// 为什么做成基类的虚属性而不是让 UI 写 `is MuddyWater`：
        ///   与 Buff.StrBonus / Items 的能力位接口同一思路 —— 判定方（Player.OpenItems）
        ///   只问「有没有东西挡着」，不认识具体 buff 类；将来再加第二种禁背包的 debuff，
        ///   UI 一行都不用改。
        /// </summary>
        public virtual bool BlocksInventory => false;

        /// <summary>
        /// 这个 buff 是不是**负面**的（减益）。
        ///
        /// 为什么需要它：硫磺（道具 1）的使用效果是「随机一个**负面**状态的剩余回合 -2」
        /// （Hyberty 2026-11-01 裁定）。判定方（<see cref="Items.Materials.Sulphur.Use"/>）
        /// 只问「这个是坏状态吗」，不认识具体 buff 类 —— 与 <see cref="BlocksInventory"/> 同一做法，
        /// 以后再加一种 debuff，道具那边一行都不用改。
        ///
        /// 默认 false（不默认当成负面：把增益误判成减益会让硫磺白白削掉超雄/锐化）。
        /// 判定口径是「效果对玩家不利」，不是「名字难听」：
        ///   流血 / 减压病 / 缺氧 / 搅乱泥沙 / 呼吸性碱中毒 = true；
        ///   锐化、超雄综合症 = false。
        /// </summary>
        public virtual bool IsDebuff => false;

        /// <summary>
        /// 本 buff 对 STR 的修正量（正数加强、负数削弱），默认 0。
        ///
        /// 为什么是「暴露修正量」而不是在 OnTurnTick 里直接改 owner.Str：
        ///   直接改要么互相覆盖（环境和 buff 各写一次 Str），要么累加、
        ///   然后得在 buff 消失时再加回来 —— 而 buff 有三条移除路径
        ///   （到期 / ClearBuffs / 将来的驱散），漏一条就永久偏移。
        ///   做成修正量之后，Player.RecomputeStats 每次从基础值重算，
        ///   挂上自动生效、消失自动恢复，不需要任何「还原」代码。
        ///
        /// ⚠️ <b>只有 Player 会读这三个修正量，怪物不会</b>（见 <see cref="Monster.AddBuff"/> 的说明）。
        ///   给怪物挂一个覆写了本属性的 buff，三个修正量会被静默忽略 —— 不报错、不崩溃、
        ///   只是「+DEF buff 挂了但防御没变」。这是刻意选择（怪物侧没有 BaseXxx 重算通路，
        ///   加一套的风险大于收益），不是遗漏；要让怪物吃属性修正，得先按
        ///   <see cref="Player.RecomputeStats"/> 的样子给 Monster 建基础值 + 重算入口。
        /// </summary>
        public virtual double StrBonus => 0.0;

        /// <summary>
        /// 本 buff 对 ATK 的修正量（负数为削弱），默认 0。
        ///
        /// 与 <see cref="StrBonus"/> 是同一套做法：只暴露修正量，由
        /// <see cref="Player.RecomputeStats"/> 统一相加。这样 Atk / Def 也走得通
        /// 「基础值 + 环境 + buff + 装备」这条路，不再只有 STR 一种属性支持 buff。
        /// 目前没有 buff 覆写它（流血扣血、超雄加 STR），加它是为了让三条修正通道
        /// 对三个派生属性都成立 —— 否则将来做「+ATK 的药」时，写 buff 的人只能
        /// 回到「结算时直接改 owner.Atk」那种会被下次重算冲掉的写法。
        ///
        /// ⚠️ 与 <see cref="StrBonus"/> 相同：**怪物不读本属性**。
        /// </summary>
        public virtual double AtkBonus => 0.0;

        /// <summary>
        /// 本 buff 对 DEF 的修正量（正数加强、负数削弱），默认 0。见 <see cref="AtkBonus"/>。
        ///
        /// ⚠️ 与 <see cref="StrBonus"/> 相同：**怪物不读本属性**。
        /// </summary>
        public virtual double DefBonus => 0.0;
        public virtual double DefenseFactor => 1;
        public virtual double DamageFactor => 1;

        /// <summary>
        /// 给显示用的「剩余时长」文本：永久就是「永久」，否则「N 回合」。
        ///
        /// 为什么要有它：永久 buff 的 <see cref="RemainingTurns"/> 是哨兵 -1
        /// （见 <see cref="Permanent"/> 的注释），**哨兵是内部表示，不是给玩家看的数值** ——
        /// 显示层直接拼就会写出「剩余-1回合」。把「哨兵 → 人话」这一步收在这一个属性里，
        /// 各子类的 <see cref="Describe"/> 都走它，将来再加 buff 子类也不会有人漏判永久又写出 -1。
        ///
        /// ⚠️ 直接返回「剩余N」/「永久」，调用方**不要再自己加「剩余」前缀**
        ///    （永久时加前缀会写出「剩余永久」，那读起来是错的）。
        /// </summary>
        protected string RemainingTurnsText => IsPermanent ? "永久" : "剩余 " + RemainingTurns + " 回合";

        /// <summary>
        /// 状态栏「Buff 框」里显示的一行效果说明（不含显示名，名字由调用方拼在前面）。
        ///
        /// 为什么要有它：显示层（Player.RefreshBuffBox）原先自己拼
        ///   Name + ": " + Stacks + "伤害 · 剩余" + RemainingTurns + "回合"
        /// —— 那句里写死的「伤害」假设了**所有 buff 都是每回合造成伤害的**。
        /// 第二个 buff（超雄综合症，加 STR、不扣血）挂上去就显示成
        /// 「超雄综合症: 每回合2147483647伤害」，与事实完全不符。
        ///
        /// 根因是「UI 层知道了一个具体子类的语义」。修法是把这个语义下放给子类：
        /// 显示层只问「你怎么描述你自己」，不知道也不关心 Stacks 的单位是什么。
        /// 这正是 CONVENTIONS 里「通用逻辑集中、各子类只保留自己那套」的同一思路 ——
        /// 以后再加第 10 个 buff（回蓝、加速、反伤……），显示层一行都不用改。
        ///
        /// 默认实现刻意**只说通用事实**（剩余回合），不写任何单位 ——
        /// 基类不该猜子类的效果量是什么。子类若觉得不够显眼，覆写它即可。
        ///
        /// 时长段走 <see cref="RemainingTurnsText"/>（它已含「剩余」前缀 / 或「永久」），
        /// 所以这里**不要**再拼「剩余」。
        /// </summary>
        public virtual string Describe() => RemainingTurnsText;

        public virtual void OnBattleStart(Player owner) { }

        /// <summary>
        /// 每回合结算一次。由战斗回合管线（Tools.ApplyBuffs）调用。
        /// 各 buff 只负责**自己那套结算规则**，不负责收尸 —— 与原 DOT 结算的纪律一致：
        /// 死亡统一交给 Tools.RemoveDeadMonsters，否则 buff 击杀 + 技能补刀会双发掉落。
        ///
        /// 注意「每回合」是管线给的时机（每个大回合开场一次），不是「一定会扣血」：
        /// 扣血只是流血这一类的行为，加属性/回血的 buff 走同一个入口。
        /// </summary>
        public abstract void OnTurnTick(Player owner);

        /// <summary>怪物身上的版本（结算规则与玩家侧一致，由各 buff 自己决定要不要区分）。</summary>
        public abstract void OnTurnTick(Monster owner);

        /// <summary>
        /// **玩家每次行动结束后**的钩子（攻击 / 防御 / 用道具 / 采沙 / 合成……都算一次）。
        ///
        /// 什么时候调：由战斗循环（Tools.RunBattle）在 <c>Player.OnPlayerTurn</c> 返回后调用。
        /// 返回 true = **玩家还能再行动一次**（调用方会再调一次 OnPlayerTurn）。
        ///
        /// 为什么单开一个钩子，而不是塞进 OnTurnTick：
        ///   OnTurnTick 的时机是「大回合开场」，而「额外回合」要的是「玩家这一下打完之后」——
        ///   两者在时间轴上是两个完全不同的点。硬塞进 OnTurnTick 的话，
        ///   回合头就会要求额外行动，而玩家这个回合还什么都没做。
        ///
        /// 为什么是虚方法而不是让调用方自己找 buff：
        ///   这样「要不要再来一次」的判断留在各个 buff 内部（谁有这能力谁说话），
        ///   Tools 只负责「问一遍、照做」。以后再加「行动后触发」的效果
        ///   （反伤结算、连击、回血……）全部覆写这一个方法即可，Tools 一行都不用改。
        ///
        /// 默认什么都不做、也不给额外行动 —— 绝大多数 buff 用不上这个时机。
        /// </summary>
        public virtual bool OnPlayerActionEnd(Player owner) => false;
    }
}
