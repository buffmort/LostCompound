namespace LostCompound.Tools
{
    /// <summary>
    /// **所有受难度影响的数值，唯一真相源。**
    ///
    /// ─────────────────────────────────────────────────────────────
    /// 【为什么是一张表，而不是散落在各处的 `if (困难)`】
    ///
    /// 设计文档里「（困难 X）」出现 30 多次，散在战斗、环境、道具、怪物四张表里。
    /// 如果每个调用点都自己写一句 `Difficulty.IsHard ? 困难值 : 普通值`：
    ///   · 想调平难度得翻遍全项目找这些 if；
    ///   · 一定会有一两处漏改（那正是「困难模式某一项没生效」这类 bug 的样子）；
    ///   · 也没法一眼回答「困难模式到底改了哪些东西」。
    ///
    /// 收在一张表里之后，「困难模式改了什么」= 读这个文件。
    ///
    /// 【纪律】
    ///   ① 表里每一行都要在注释里标出它是设计文档的哪一条（§ 章节号）；
    ///   ② 代码里**不要**再出现 `Difficulty.IsHard ? … : …`，一律调这里的方法；
    ///   ③ 加新行时两档的值都要填 —— 缺一档就说明这条规则还没想清楚。
    /// ─────────────────────────────────────────────────────────────
    /// </summary>
    public static class DifficultyValues
    {
        /// <summary>
        /// 伤害结算时的 DEF 减免系数（设计文档 §7.2：`RealDmg = Basic - 0.5（困难 1）× def`）。
        ///
        /// 为什么这条是困难模式里最狠的一条：普通 0.5 意味着 5 点 DEF 只挡 2.5 点伤害，
        /// 而困难 1.0 直接挡 5 点 —— 同一个 5 DEF 的玩家，敌人的 10 点攻击从「挨 7.5」
        /// 变成「挨 5」。注意「最低取 1」仍然生效，所以不会变成完全免伤。
        /// </summary>
        public static double DefCoefficient =>
            Difficulty.IsHard ? 1.0 : 0.5;

        /// <summary>
        /// 环境辐射的间隔倍率（设计文档 §5.6：「普通 20 秒 / 困难 10 秒」，
        /// 换算成倍率就是普通 ×1、困难 ×0.5）。
        ///
        /// 注意它乘的是**间隔**不是伤害：困难下一次扣血量不变，但来得更勤。
        /// 这与道具辐射（<see cref="NonEnvRadiationDamage"/>）正好相反，
        /// 文档 §7.4 专门强调过这一点，别把两者搞混。
        /// </summary>
        public static double RadiationIntervalMultiplier =>
            Difficulty.IsHard ? 0.5 : 1.0;

        /// <summary>
        /// 非环境辐射（背包里的放射矿 / 放射金属罐）**每次**扣的血量
        /// （设计文档 §7.4 表格：「普通每次 1 点，困难每次 2 点」）。
        ///
        /// 为什么这条乘的是伤害不是间隔：见 <see cref="RadiationIntervalMultiplier"/> 的注释。
        /// </summary>
        public static double NonEnvRadiationDamage =>
            Difficulty.IsHard ? 2.0 : 1.0;

        // ==================== 环境 · 沙漠（§5.3） ====================

        /// <summary>
        /// 沙漠一次采沙得到的沙子数（§5.3：「花费 1 回合获得 5（困难 3）沙子」）。
        ///
        /// 原本是 `Desert.SandPerDig` 这个 const，改成按难度取之后 const 就没有意义了
        /// （const 是编译期常量，放不进「按难度切换」里）。
        /// </summary>
        public static int SandPerDig =>
            Difficulty.IsHard ? 3 : 5;

        // ==================== 环境 · 水淹洞穴（§5.2） ====================

        /// <summary>每回合的水量下降（§5.2：「每回合降 5-10（困难 15-20）」）。</summary>
        public static int WaterDropMin =>
            Difficulty.IsHard ? 15 : 5;

        /// <inheritdoc cref="WaterDropMin"/>
        public static int WaterDropMax =>
            Difficulty.IsHard ? 20 : 10;

        /// <summary>
        /// 每回合水位**原地不动**的权重百分比（§5.2：普通 40%、困难 40%）。
        ///
        /// ⚠️ 这一档两档相同，**不是**普通 50 —— 原文是「50%（困难 40%）涨 1，
        /// 10%（困难 20%）涨 2，40% 不变」：涨 1 的份额从 50 让给了涨 2 的 10，
        /// 「不变」那一档始终是 40。（写成 50 的话三段会加起来 110%。）
        /// </summary>
        public const int WaterLevelSteadyPercent = 40;

        /// <summary>每回合水位 +1 的权重百分比。</summary>
        public static int WaterLevelPlusOnePercent =>
            Difficulty.IsHard ? 40 : 50;

        /// <summary>每回合水位 +2 的权重百分比。</summary>
        public static int WaterLevelPlusTwoPercent =>
            Difficulty.IsHard ? 20 : 10;

        /// <summary>热硫堵住出水口的回合数（§5.2：「堵出水口 3（困难 2）回合」）。</summary>
        public static int FusionSulphurPlugTurns =>
            Difficulty.IsHard ? 2 : 3;

        // ==================== 环境 · 放射性区域（§5.6 / §7.4） ====================

        /// <summary>最少几个房间有矿脉（§5.6：「最少 3 个（困难 2）」）。</summary>
        public static int MinOreVeins =>
            Difficulty.IsHard ? 2 : 3;

        /// <summary>挖一次的最少矿物数（§5.6：「挖 3-5（困难 1-3）个」）。</summary>
        public static int MineMinCount =>
            Difficulty.IsHard ? 1 : 3;

        /// <inheritdoc cref="MineMinCount"/>
        public static int MineMaxCount =>
            Difficulty.IsHard ? 3 : 5;

        // ==================== 通用 · 合成（§5.7） ====================

        /// <summary>
        /// 合成一次扣的血（§5.7：「普通 -1（困难 2）」，最后一层额外 -2（困难 3）且与困难叠加）。
        ///
        /// 这里是**基础那条**；最后一层的额外扣血另见 <see cref="LastLayerCraftCost"/>。
        /// </summary>
        public static int CraftHpCost =>
            Difficulty.IsHard ? 2 : 1;

        /// <summary>最后一层合成一次的额外扣血（§5.7：「每合成一次扣血 2（困难 3）」）。</summary>
        public static int LastLayerCraftCost =>
            Difficulty.IsHard ? 3 : 2;

        // ==================== 怪物 · 岩浆怪（§6） ====================

        /// <summary>岩浆怪免疫伤害的比例（§6：「免疫 30%（困难 50%）」）。</summary>
        public static double LavaSlimeImmunity =>
            Difficulty.IsHard ? 0.50 : 0.30;

        // ==================== 怪物 · 水蛭（§6） ====================

        /// <summary>水蛭吸走玩家掉血量的比例（§6：「吸走 70%（困难 100%）」）。</summary>
        public static double LeechDrainRatio =>
            Difficulty.IsHard ? 1.00 : 0.70;
    }
}
