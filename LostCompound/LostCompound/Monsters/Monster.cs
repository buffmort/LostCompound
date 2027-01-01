// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items;
using LostCompound.Tools;
using LostCompound.Buffs;

using LostCompound.Tools.Players;

namespace LostCompound.Monsters
{
    public abstract class Monster
    {
        public double Hp { get; set; }
        /// <summary>普通攻击的单次伤害，玩家防御和护盾在受击时结算。</summary>
        public double Damage { get; protected set; }

        /// <summary>
        /// 防御。**virtual**：少数怪物会在特定状态下改自己的防御
        /// （木乃伊中了磷灼烧时 <see cref="Normal.Mummy"/> 让它变成 0），
        /// 覆写成一个「按当前状态算」的计算属性比在 buff 里写散落的赋值/还原代码更稳 ——
        /// 状态结束时自动恢复，不需要任何还原逻辑（与玩家侧「重算制」同一思路）。
        /// </summary>
        public virtual double Def { get; set; }

        public string Name { get; set; }
        // Java 的 protected 同时允许同包访问；C# 的 protected 不允许通过其它子类实例访问，
        // 故此处用 protected internal（= 派生类 or 同一程序集），等价于 Java 语义。
        /// <summary>
        /// 护盾值（本次改动：整套替换掉原来的「格挡次数」）。
        ///
        /// 语义：护盾 = 「额外的血量」。受到伤害时**先扣盾，盾不够扣的部分才扣血**。
        /// 与旧的 Block（次数制）的本质区别：旧机制 1 点 Block 能完全免疫一次任意大的伤害
        /// （连 999 点也能全免），太超模；现在盾是按点数消耗的，5 点盾就是最多帮你扛 5 点伤害。
        ///
        /// 为什么是 double：与 Hp / Def / Damage 一致，方便将来做「按比例给盾」的装备。
        /// 为什么是 protected internal set 而不是 public set：与原来的 Block 保持同一可见性，
        /// 派生类（如 TwistedPairP2 给兄弟加盾）和同程序集调用点都能写，外部只能读。
        /// </summary>
        public double Shield { get; protected internal set; }

        /// <summary>同一轮获得多次护盾时只保留较高值。</summary>
        public void AddShield(double amount) => Shield = Math.Max(Shield, amount);

        public int SkipTurn { get; set; }

        private bool _bossMustActBeforeNextSkip;
        internal bool CanReact => IsAlive && SkipTurn == 0 && !_bossMustActBeforeNextSkip;

        public void AddSkipTurn(int count)
        {
            if (Rank != MonsterRank.Boss)
            {
                SkipTurn += count;
                return;
            }

            if (!_bossMustActBeforeNextSkip && count > 0) SkipTurn = 1;
        }

        internal void MarkTurnTaken() => _bossMustActBeforeNextSkip = false;

        // 从 Java 移植时枚举是引用类型，未赋值即为 null；C# 枚举是值类型，默认值是 0
        // （= Dragon），会改变掉落行为，所以这里用可空 MonsterType?。
        // 现在所有怪物子类都在构造时显式赋了 Type，实际不会为 null。
        public MonsterType? Type { get; set; }

        /// <summary>
        /// 本怪物的档位（普通 / 精英 / Boss）。来源：设计文档 §6 的「类型」列 + §6.1 的 Boss，
        /// 含义与设计理由见 <see cref="MonsterRank"/>。
        ///
        /// 为什么要给所有怪物引入这一个概念：「毒气弹(26) 10% 对非 Boss 敌人造成 int.MAX_VALUE 伤害」
        /// 需要一个「是不是 Boss」的判据，而在此之前代码里**没有任何表达**
        /// （<see cref="MonsterType"/> 只是种类、也没有 <c>IsBoss</c>、<c>RoomType.Boss</c> 只标房间
        /// 且道具的 <c>Use(Player, List&lt;Monster&gt;)</c> 拿不到房间）。Hyberty裁定：用 enum 表达。
        ///
        /// 为什么是 abstract 而不是「默认 Normal」：漏声明的后果不对称 —— 新怪忘了写档位，
        /// 默认 Normal 会让上面的秒杀效果对一只 Boss 生效（不报错、只是数值不对）。
        /// abstract 让漏声明变成**编译错误**。详见 <see cref="MonsterRank"/> 的注释。
        ///
        /// ⚠️ 注意：目前只加「档位」这一个概念，**不要**顺手给怪物加别的属性
        /// （Hyberty明确要求：用 enum 标记 Boss 时不要顺带给所有怪物加新属性）。
        /// </summary>
        public abstract MonsterRank Rank { get; }

        public virtual void ApplyStartingHealthMultiplier(double multiplier) => Hp *= multiplier;
        public virtual double EliteGrowthPerLayer => Difficulty.IsHard ? 0.08 : 0.05;

        public abstract void Attack(Player p);
        public abstract void TakeDamage(double dmg);

        private bool _ignoreHalfDefense;
        internal void TakeMeleeDamage(double damage, bool ignoreHalfDefense)
        {
            _ignoreHalfDefense = ignoreHalfDefense;
            try { TakeDamage(damage); }
            finally { _ignoreHalfDefense = false; }
        }
        public abstract void OnMonsterTurn(Player p);
        protected abstract int RollIndex(int count);

        // ==================== 意图（Hyberty 2026-11-21）====================

        /// <summary>
        /// 本回合的意图文本，显示在敌人框里名字后面。约定（Hyberty 定的）：
        ///
        ///   打 27          纯攻击
        ///   打 6 debuff    攻击 + 附加状态
        ///   盾 5           加盾（0 表示"什么也不干"）
        ///   升级           给自己上增益
        ///   ???            确定不是攻击，但具体是什么这回合不揭示
        ///
        /// 默认空串 = 不显示（还没有意图的怪）。
        /// </summary>
        public virtual string IntentText(Player p) => IntentText();
        // 预览只读取已选招式，绝不掷骰或消费意图。默认结构的 Hits 为 0。
        internal readonly record struct StrikePreview(double Damage, int Hits = 1, bool Pierce = false, bool Mechanic = false);
        internal virtual StrikePreview PreviewStrike(Player p) => default;

        /// <summary>无参重载：拿不到玩家上下文的场合（例如测试）用它。</summary>
        public virtual string IntentText() => "";

        /// <summary>
        /// 本回合摇出来的选项。**回合开始摇一次、执行时复用**。
        ///
        /// 为什么不能直接在 OnMonsterTurn 里 RollIndex：
        ///   那样意图（回合开始显示）和实际动作（怪物回合执行）是**两次独立的骰子**，
        ///   会出现「显示打 27、实际加盾 5」—— 意图系统存在的唯一理由就没了。
        ///
        /// -1 = 还没摇过（OnMonsterTurn 里遇到就当场摇，保证单独调用也不崩）。
        /// </summary>
        protected int PlannedOption { get; private set; } = -1;

        /// <summary>回合开始时调用：把本回合要用的选项摇出来（每只怪一次）。</summary>
        public virtual void PlanIntent(Player p)
        {
            // 默认摇 1 种（永远 0）：没有多选项的怪根本不在乎
            PlannedOption = RollIndex(1);
        }

        /// <summary>子类在覆写 PlanIntent 时用它写入自己摇出来的选项。</summary>
        protected void SetPlannedOption(int option) => PlannedOption = option;

        /// <summary>
        /// 取走本回合的选项。各怪在 OnMonsterTurn 里用它替换原来的 RollIndex(n)。
        /// 没摇过就当场摇（兜底，避免 -1 被当成合法下标）。
        /// </summary>
        protected int TakePlannedOption(int count)
        {
            if (PlannedOption < 0)
            {
                PlannedOption = RollIndex(count);
            }
            int option = PlannedOption;
            PlannedOption = -1;      // 用掉就清空，避免下一回合误用
            return option;
        }

        /// <summary>
        /// 本场战斗里的**全体怪物**（含自己），由 `Tools.RunBattle` 在开战时注入一次。
        ///
        /// 为什么需要它：有些怪的技能要作用在**队友**身上 —— 盾兵（给随机一只其它怪加盾）、
        /// 医生（给全部怪物回血）。而 `Attack(Player)` / `OnMonsterTurn(Player)` 的签名里
        /// 只有玩家，拿不到队友。
        ///
        /// 为什么不在构造函数里传：怪物是由 `MobSpawner` 逐个 `Create()` 出来的，
        /// 创建时整个列表还没生成完（第一只创建时后面的还不存在）。
        /// 所以只能在列表凑齐后补一句注入，等价于「开战前把队友介绍给它」。
        ///
        /// 默认空列表：不关心队友的怪（绝大多数）不用管它。
        /// </summary>
        public IReadOnlyList<Monster> BattleAllies { get; internal set; } = [];

        /// <summary>
        /// 本场战斗的环境对象，由 `Tools.ApplyEnvironmentMonsterTraits` 在开战时注入。
        ///
        /// 为什么不用 <c>p.CurrentEnvironment</c>：那读的是**玩家当前站的房间**的环境，
        /// 而战斗可能跑在一张调试用地图上（`RunDebugBattleOnScreen`），
        /// 那时玩家脚下根本没有房间 → `CurrentEnvironment` 是 null，
        /// 怪物的环境相关技能会静默失效（实测涨潮者的潮涌只回血、不涨水）。
        /// 战斗真正推进的环境是 `RunBattle(env)` 传进来那个，所以按那个注入。
        ///
        /// 默认 null：不关心环境的怪（绝大多数）不用管它。
        /// </summary>
        public MapEnvironment.Environment BattleEnvironment { get; internal set; }

        /// <summary>
        /// 怪物被生成时的钩子：拿到**本场战斗的层数**，用来做「随层数成长」的数值。
        ///
        /// 为什么需要它：盾兵的血量是 `10 × 当前层数`、给盾量是 `5 × 当前层数` ——
        /// 而 `MobSpawner` 的池子里存的是**无参工厂** `() => new ShieldSoldier()`，
        /// 构造函数拿不到层数。所以在 `Create()` 之后补调一次本方法。
        ///
        /// 默认什么也不做：只有随层数缩放的怪才覆写它。
        /// **不要**在构造函数里写死层数相关数值 —— 那会把「第 1 层」固化进去。
        /// </summary>
        public virtual void OnSpawn(int layer) { }

        /// <summary>
        /// 写入「环境赋予本怪物的伤害免疫比例」（0~1），战斗开始时由
        /// <see cref="Tools.ApplyEnvironmentMonsterTraits"/> 按当前环境调用一次。
        ///
        /// 默认什么也不做：只有具备免疫机制的怪物才需要这个槽位。
        /// 为什么把它做成基类上的虚方法、而不是让战斗循环去判断怪物类型：
        ///   原先循环里写的是 `if (m is LavaSlime slime) slime.SetHighTempImmunity(...)`，
        ///   以后每多一种「按环境改抗性」的怪，通用循环就要多一个 is。
        ///   现在循环只负责「把环境算出来的比例交给怪物」，怪物自己决定要不要收。
        /// </summary>
        public virtual void ApplyDamageImmunity(double ratio) { }

        /// <summary>
        /// 被泼水时的反应。返回 true = 这一瓶水用在这只身上了
        /// （保持原来「一瓶水只泼一只」的语义：第一个接下的怪用掉这瓶水）。
        /// 默认无反应（返回 false，水继续找下一只）。
        ///
        /// 为什么把「被泼水会怎样」放到怪物自己身上：
        ///   原先 <see cref="Items.WaterBottle"/> 里写的是 `if (mon is LavaSlime &amp;&amp; mon.IsAlive)`
        ///   并直接读 <c>LavaSlime.WaterBottleHpLossRatio</c> —— 每加一种「怕水的怪」
        ///   （水元素、火系怪……）都要回头改这个道具，而且道具还得认识每只怪的比例常量。
        ///   现在道具只问「你被泼水会怎样」，反应内容（扣多少、播报什么）由怪物自己声明，
        ///   与 <see cref="ApplyDamageImmunity"/>、「环境能力位」是同一套分工：
        ///   通用流程只提问，具体规则归拥有者。
        ///
        /// 实现注意：把自己身上的效果结算掉（含扣血、播报），返回 true 表示水被用掉了。
        /// 已经死掉的怪应该返回 false —— 它不该再吃一瓶水（原来由道具侧的 mon.IsAlive 负责）。
        /// </summary>
        public virtual bool OnWaterPoured() => false;

        /// <summary>
        /// **范围伤害**入口（AOE 道具走这条）。默认直接转发给 <see cref="TakeDamage"/>，
        /// 也就是「对绝大多数怪，AOE 和单体没有区别」。
        ///
        /// 为什么需要单独开一个口子：伤害目前只有一个 <c>TakeDamage(double)</c>，
        /// 怪物**无法区分**这一击是玩家单点砍的，还是毒气弹/热硫那种打全体的。
        /// 沙虫的「遁地时只能被 AOE 打中」正是需要这个区分 —— 不给通道的话，
        /// 要么沙虫的规则做不出来，要么得在怪物里塞一个「谁在打我」的全局状态（更糟）。
        ///
        /// ⚠️ 新增 AOE 类道具时必须走本方法，不能继续调 <c>TakeDamage</c>，
        /// 否则那只怪对沙虫无效（不报错、只是打不动它）。
        /// </summary>
        public virtual void TakeAoeDamage(double dmg) => TakeDamage(dmg);
        internal int PhosphorusStacks { get; set; }
        internal bool Irradiated { get; set; }
        protected double RadiationDamage(double damage) => Irradiated ? damage * 1.35 : damage;

        public void TakePenetratingDamage(double damage)
        {
            double loss = Math.Max(0, ProcessIncomingDamage(RadiationDamage(damage)));
            Hp -= loss;
            LogDamageTaken(loss);
        }

        /// <summary>
        /// 「玩家在战斗里采了一次沙」。默认什么也不做。
        ///
        /// 谁需要它：沙虫遁在沙里，采沙会把它翻出来（<see cref="Normal.Sandworm"/>）。
        /// 由战斗菜单的采沙分支在挖完之后统一通知全体怪物 —— 通用流程只负责喊一声，
        /// 具体反应（露出沙面、改伤害倍率）由怪物自己决定，与
        /// <see cref="OnWaterPoured"/>、<see cref="ApplyDamageImmunity"/> 同一套分工。
        /// </summary>
        public virtual void OnSandDug() { }

        /// <summary>
        /// 「被某一族的伤害打中了」。默认什么也不做。
        ///
        /// 谁需要它：木乃伊（<see cref="Normal.Mummy"/>）—— 被磷系 / 火系道具打中时
        /// 才会中「磷灼烧」（每回合 10 点、DEF 归零、3 回合）。
        /// 道具在造成伤害之后调一次，怪物自己决定要不要因此中招。
        ///
        /// 为什么单独开一条通道而不是给 TakeDamage 加参数：
        ///   加参数要改 <see cref="Monster"/> 的抽象成员和 7 个子类 + 所有调用点；
        ///   而「打中之后额外发生什么」本来就是**事件**语义，与
        ///   <see cref="OnWaterPoured"/>、<see cref="OnSandDug"/> 是同一套做法。
        /// </summary>
        public virtual void OnElementalHit(DamageElement element) { }

        /// <summary>
        /// 「玩家刚刚单点砍了我一刀」。默认什么也不做。
        ///
        /// 与 <see cref="TakeDamage"/> 的分工：TakeDamage 回答「我掉了多少血」，
        /// 本方法回答「这一刀之后我要对**玩家**做点什么」。需要后者的怪，
        /// 在 TakeDamage 里保存不了玩家对象（签名里没有 Player），只能靠这条通道。
        ///
        /// 谁需要它：
        ///   · 装甲（<see cref="Normal.ArmoredHulk"/>）—— 掉甲到底时反刺一刀；
        ///   · 活棱镜（<see cref="Normal.LivingPrism"/>）—— 按实际伤害反弹给玩家。
        ///
        /// ⚠️ 只在**玩家单点攻击**之后调用（<c>Player.Attack</c>），AOE 不调用 ——
        ///    AOE 一顿打几十下，反弹/拆甲按那种频率会失控，设计书也只写了「被攻击命中」。
        ///
        /// ⚠️ 传入的是**这一刀实际扣掉的 HP**（不是打过来的原始伤害）：护盾吃掉的部分
        ///    没打到身上，不该反弹、也不该算进「拆甲命中」以外的东西。
        /// </summary>
        public virtual void OnPlayerMeleeHit(Player player, double hpLoss) { }

        // 原 6 个子类各自重写的 isAlive() 实现完全相同（都是 hp > 0），
        // 故合并为基类上的一个计算属性，子类不再重写。
        public bool IsAlive => Hp > 0;

        /// <summary>
        /// 「先扣盾、再扣血」的统一结算（护盾值制）。
        ///
        /// 算法（Hyberty裁定：盾 = 额外血量）：
        ///   设 dmg 为**已过 DEF 减免/抗性**的最终伤害：
        ///     若 Shield >= dmg → Shield -= dmg，Hp 不变，返回 0
        ///     否则             → 剩余 = dmg - Shield; Shield = 0; Hp -= 剩余；返回 剩余
        /// 返回值 = 实际扣掉的血量，供调用方决定要不要打「今天没掉血」的提示。
        ///
        /// 抽到基类的理由（CONVENTIONS 2.5）：6 个子类的 TakeDamage 结构高度相似
        /// （先算 realDmg，再 Hp -= realDmg），扣盾扣血这段逻辑一字不差地要写 6 遍，
        /// 正是「同一段逻辑在 ≥2 个子类里各写一遍就该提基类」的典型。
        /// 各子类只保留「自己那份行文独有的控制台输出」，输出文案因此逐字不变。
        /// </summary>
        /// <param name="finalDmg">已经算完 DEF 减免（以及岩浆怪的高温抗性）的最终伤害</param>
        protected double AbsorbWithShield(double finalDmg)
        {
            if (Shield >= finalDmg)
            {
                // 盾足够厚：这刀完全被盾吃掉，血量一点不掉
                Shield -= finalDmg;
                return 0;
            }

            // 盾不够：先清空盾，剩下的才扣血
            double remaining = finalDmg - Shield;
            Shield = 0;
            Hp -= remaining;
            return remaining;
        }

        /// <summary>
        /// 子类 <c>TakeDamage</c> 的公共骨架：<b>预处理 → DEF 减免 → 吃盾 → 播报</b>。
        ///
        /// 抽到基类的理由（CONVENTIONS 2.5）：Dragon / Zombie / Dummy / LavaSlime
        /// 四个子类的这段逻辑逐字相同，只有**播报文案**和 LavaSlime 的**高温抗性预处理**不同。
        /// 各子类现在只需要声明三段文案（<see cref="LogShieldAbsorbed"/> /
        /// <see cref="LogDamageTaken"/>）与必要的预处理（<see cref="ProcessIncomingDamage"/>）。
        ///
        /// ⚠️ 判定顺序与返回值**逐字不变**：先 <see cref="ProcessIncomingDamage"/>（默认恒等，
        /// 只有岩浆怪覆写成高温免疫），再 <see cref="Calculator.ApplyDefense"/>，
        /// 最后 <see cref="AbsorbWithShield"/>；<c>hpLoss &lt;= 0</c> 走「被盾挡下」那条、
        /// 且那里**不**再播报受伤。任何顺序调换都会改变数值，属于 bug。
        /// </summary>
        /// <param name="incomingDamage">玩家打过来的原始伤害（还没过任何减免）</param>
        protected void TakeDamageWithDefaultLog(double incomingDamage)
        {
            TakeDamageWithDefaultLog(incomingDamage, out _);
        }

        /// <summary>
        /// 带「这次实际扣了多少 HP」输出的版本 —— 给需要拿实际伤害做后续结算的怪用
        /// （活棱镜按 30% 反弹、装甲按「命中」拆甲都要这个数）。
        ///
        /// 为什么用 out 而不是改成返回值：返回值那条已经有一堆子类写好了
        /// <c>TakeDamage</c> 是 void、调用点也都当 void 用，改签名要动一大片；
        /// out 只加一个重载，旧调用点一个字不用改。
        /// </summary>
        protected void TakeDamageWithDefaultLog(double incomingDamage, out double hpLoss)
        {
            double realDmg = BeforeShield(incomingDamage, _ignoreHalfDefense);

            // 3. 先扣盾、盾不够再扣血；hpLoss = 实际扣掉的血量
            hpLoss = AbsorbWithShield(realDmg);

            // 4. 播报：伤害全被盾吃下时血量没掉，口径也必须跟着换，
            //    否则玩家会看到「受到 X 点伤害」但血条纹丝不动。
            if (hpLoss <= 0)
            {
                LogShieldAbsorbed();
                return;
            }

            LogDamageTaken(hpLoss);
        }

        /// <summary>
        /// 伤害进入「DEF 减免」之前的一次预处理。默认恒等（原样返回）。
        /// 目前只有岩浆怪覆写它，用来先削掉高温免疫的那 30%（设计文档六）。
        /// </summary>
        protected virtual double ProcessIncomingDamage(double incomingDamage) => incomingDamage;

        protected virtual double BeforeShield(double damage, bool halfDefense) =>
            Calculator.ApplyDefense(halfDefense && Def > 0 ? Def * 0.5 : Def,
                ProcessIncomingDamage(RadiationDamage(damage)));

        internal virtual double PreviewMeleeLoss(double damage, bool halfDefense) =>
            Math.Max(0, BeforeShield(damage, halfDefense) - Shield);

        /// <summary>
        /// 伤害**全部被护盾吸收**（血量没掉）时的播报。
        /// 只负责打印。
        /// 文案由各子类原样提供，必须与重构前逐字一致。
        ///
        /// 为什么是 virtual 而不是 abstract：不是所有怪物都走这条带播报的骨架。
        /// 作孽双子（TwistedPairP1 / TwistedPairP2）的 TakeDamage 是**故意短一截**的
        /// —— 原实现就是「不过 DEF、也不播报」，只 <see cref="AbsorbWithShield"/>（见那两个类的注释）。
        /// 它们若不覆写本方法，就自动继承「什么都不打印」的默认行为，正好与原实现一致；
        /// 若写成 abstract，就会被迫在两个「本来就没有播报」的类里写空实现，
        /// 那反而像是「这里本该播报、只是懒得写」。
        /// </summary>
        protected virtual void LogShieldAbsorbed() { }

        /// <summary>
        /// 实际扣血时的播报，<paramref name="hpLoss"/> = 真正扣掉的血量。
        /// 同样只负责打印。文案必须与重构前逐字一致
        /// （注意各怪的写法本来就不同：龙是 "{0}受到 {1:F1} 点伤害！"，
        /// 其余三只是 Name + "受到{0:F1}点伤害!"，不要「顺手统一」）。
        /// virtual 而非 abstract 的理由同 <see cref="LogShieldAbsorbed"/>。
        /// </summary>
        protected virtual void LogDamageTaken(double hpLoss) { }

        public override string ToString() => $"{Name}({Math.Max(Hp, 0):F1}) ";

        private bool _lootDropped;

        protected virtual string DeathMessage => Name + " 死了。";

        public List<Item> Die(Player player)
        {
            if (IsAlive || _lootDropped)
            {
                return [];
            }
            _lootDropped = true;

            Console.WriteLine(DeathMessage);

            // 环境可以「压掉怪物掉落」（DESIGN §5.3 沙漠第 2 条：怪物不掉落物品）。
            // 判定问的是环境能力位（Environment.SuppressMonsterLoot），不是 `env is Desert` ——
            // 将来再有贫瘠环境，改环境一行即可，怪物这边不用动。
            // 注意：**掉落表都不摇**（不摇骰子也就不会打印「掉了几件」），而不是摇完再丢。
            if (player.CurrentEnvironment?.SuppressMonsterLoot == true)
            {
                return [];
            }

            List<Item> loots = MonsterLootTable.Drop(Type);
            foreach (Item item in loots)
            {
                // 掉落播报已统一由 Player.AddItem 负责，这里不再重复打印
                player.AddItem(item);
            }
            return loots;
        }

        // DOT 递减（原 setDOTdur 是 += 累加，不能当递减用）与 ClearDot 已随 DOT 机制整体删除。
        // 周期性伤害与「剩余回合 -1」现在都由 buff（BleedBuff）自己负责。

        // ==================== 状态效果（buff，如流血） ====================
        // 注意：DotDamage / DotDuration 字段已按你的要求删除（DOT 改为流血 buff）。
        /// <summary>挂在怪物身上的状态效果。结算时机见 Tools.ApplyBuffs（大回合开场）。</summary>
        public List<Buff> Buffs { get; } = [];

        /// <summary>
        /// 给怪物挂一个状态效果。同类 buff 叠加到已有对象上（与 Player.AddBuff 同一口径），
        /// 避免同一只怪身上出现两个「流血」互相独立结算。
        /// 叠加规则（伤害取 min、剩余回合相加）写在 Buff.MergeFrom 里，玩家/怪物共用一份。
        ///
        /// ⚠️ 怪物**不吃** buff 的 <see cref="Buff.StrBonus"/> / <see cref="Buff.AtkBonus"/> /
        /// <see cref="Buff.DefBonus"/>（Hyberty裁定，取「明确写死」而不是给怪物加一套重算）。
        /// 也就是说：一个覆写了那三个属性的 buff 挂在怪物身上时，**只有结算部分（如每回合扣血）生效，
        /// 属性修正会被静默忽略**。之所以要在这里写死，是因为这属于「不报错、不崩溃、只是数值不对」
        /// 的那类坑 —— 与当年 `Metal` 里 `p.Def += 1` 被下次 RecomputeStats 冲掉同型。
        ///
        /// 为什么不给 Monster 也加一套 RecomputeStats（方案 a）：
        ///   1. 没有基础值可回退。怪物的 Damage/Def 是在各子类构造器里**直接赋**的
        ///      （Zombie / Dragon / Dummy / LavaSlime 各写各的），Monster 上没有
        ///      对应 Player 的 BaseAtk/BaseDef/BaseStr，也没有 GrowBaseXxx。
        ///      「从基础值重算」第一步就无处取基础值，只能再加一组 BaseXxx 字段并回头改每个子类构造器。
        ///   2. 重算的触发点比玩家侧多一倍。玩家只有「加 buff / 移 buff」两个入口；
        ///      怪物的 Damage/Def 还会在自己的 OnMonsterTurn 里被直接改，
        ///      任何一次这样的赋值都会被下一次重算冲掉 —— 静默失效比现在「根本不读」更难查。
        ///   3. 现状收益为零：目前挂在怪物身上的 buff 只有一例 —— BleedBuff（每回合扣血），
        ///      它不覆写那三个属性；唯一覆写了 StrBonus 的 SuperMaleBuff 只可能挂在玩家身上。
        ///      为 0 个使用者引入 4 个子类的基础值字段与重算通路，风险大于收益。
        ///   → 因此按 (b)：明确写死「怪物不吃属性修正」，并在三处（Buff 的三个属性、
        ///     本方法、Tools.ClearBuffs 里「怪物只清列表、不重算」那一行）说明，
        ///     后来者不必再踩一遍。
        /// </summary>
        public void AddBuff(Buff b)
        {
            if (b == null) return;
            foreach (Buff exist in Buffs)
            {
                if (exist.GetType() == b.GetType())
                {
                    exist.MergeFrom(b);
                    return;
                }
            }
            Buffs.Add(b);
        }

        /// <summary>
        /// 上一轮生成的护盾在本轮玩家行动结束后失效。
        /// </summary>
        internal void ResetShieldForTurn() => Shield = 0;

        // 跳过回合：返回"这次是否被跳过"，顺手扣一次计数
        public bool TryConsumeSkipTurn()
        {
            if (SkipTurn <= 0) return false;
            SkipTurn--;
            if (Rank == MonsterRank.Boss) _bossMustActBeforeNextSkip = true;
            Console.WriteLine(Name + "这回合无法行动。");
            return true;
        }
    }
}
