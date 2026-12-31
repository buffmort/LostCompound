// 作者：Hyberty
// 联系方式：3455714242@qq.com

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
        // DESIGN 3.1-3.2: Hyberty.
        public static int HybertyGrowthPeriod => Difficulty.IsHard ? 3 : 5;
        public static int HybertyBurnCount => Difficulty.IsHard ? 2 : 1;
        public static int HybertyBleedDamage => Difficulty.IsHard ? 2 : 1;
        public static double HybertyDuelHp => Difficulty.IsHard ? 512 : 256;
        public static double BossHealthMultiplier(int layer) => 1.0 + layer * (Difficulty.IsHard ? 0.10 : 0.07);
        public static double NormalHealthMultiplier(int layer) => 1.0 + Math.Max(0, layer - 4) * (Difficulty.IsHard ? 0.05 : 0.03);
        public static double DefenseShield(double defense) => 5 + defense * (Difficulty.IsHard ? 1.0 : 0.5);
        public static double FoggedCityDamageMultiplier => Difficulty.IsHard ? 1.2 : 1.1;
        public static double CityCoffeeChance => Difficulty.IsHard ? 0.5 : 0.7;
        public static int CoffeeTurns => Difficulty.IsHard ? 10 : 15;
        public static int CemeteryFearPerTurn => Difficulty.IsHard ? 5 : 2;
        public static int CemeteryFearPerAttack => Difficulty.IsHard ? 10 : 5;
        public static int CemeteryCalmPerTurn => Difficulty.IsHard ? 5 : 3;
        public static int HybertyDuelDamage => Difficulty.IsHard ? 30 : 22;
        public static double HybertyTripleHitDamage => Difficulty.IsHard ? 1.5 : 1;
        public static double HybertyDamageCapBypassRatio => Difficulty.IsHard ? 0.10 : 0.20;
        public static double HybertyLifeDrainRatio => Difficulty.IsHard ? 0.10 : 0.05;

        /// <summary>
        /// 玩家和怪物共用的 DEF 减伤系数（§7.2），不影响主动防御。
        /// </summary>
        public static double DefCoefficient =>
            Difficulty.IsHard ? 0.5 : 0.25;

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
            Difficulty.IsHard ? 15 : 3;

        /// <inheritdoc cref="WaterDropMin"/>
        public static int WaterDropMax =>
            Difficulty.IsHard ? 20 : 7;

        public static double LavaStrPenaltyPerWater => Difficulty.IsHard ? 0.01 : 0.006;

        public static int LavaEventWaterLoss => Difficulty.IsHard ? 40 : 25;

        public const int NormalCavernBattleStartWaterCap = 8;
        public const int NormalTidecallerStartWaterCap = 4;
        public static int TidecallerSurgeWater => Difficulty.IsHard ? 3 : 2;
        public static int DevourHeal => Difficulty.IsHard ? 8 : 5;
        public static int PartialDevourDamage => Difficulty.IsHard ? 8 : 6;
        public static int EmptyDevourDamage => Difficulty.IsHard ? 15 : 12;
        public const int NormalCavernVictoryWaterDrain = 3;

        /// <summary>
        /// 每回合水位**原地不动**的权重百分比（§5.2：普通 40%、困难 40%）。
        ///
        /// ⚠️ 这一档两档相同，**不是**普通 50 —— 原文是「固定 3 点涨 1，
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
        /// 合成一次的基础生命代价：普通 0、困难 2，最后一层另计额外代价。
        ///
        /// 这里是**基础那条**；最后一层的额外扣血另见 <see cref="LastLayerCraftCost"/>。
        /// </summary>
        public static int CraftHpCost =>
            Difficulty.IsHard ? 2 : 0;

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

        // ==================== 道具 · 白磷(5)（§11） ====================

        /// <summary>白磷 DOT 每回合伤害（§11：「DOT 4（困难 3）」）。</summary>
        public static int WhitePhosphorusDot =>
            Difficulty.IsHard ? 3 : 4;

        /// <summary>白磷 DOT 持续回合（§11：2 回合，两档相同）。</summary>
        public const int WhitePhosphorusDotTurns = 2;

        public static int WhitePhosphorusHit => Difficulty.IsHard ? 10 : 12;

        /// <summary>白磷对非主目标的溅射伤害（§11：「溅射 3（困难 2）」）。</summary>
        public static int WhitePhosphorusSplash =>
            Difficulty.IsHard ? 2 : 3;

        // ==================== 道具 · 毒气弹(26)（§11） ====================

        /// <summary>毒气弹 AOE 流血每回合伤害（§11：「两档均为 3」）。</summary>
        public static int GasBombBleedDamage =>
            3;

        public static int GasBombHit => Difficulty.IsHard ? 8 : 10;

        /// <summary>毒气弹 AOE 流血持续回合（§11：「两档均为 2 回合」）。</summary>
        public static int GasBombBleedTurns =>
            2;

        /// <summary>毒气弹使用后的自伤（§11：「自伤 2（困难 3）」）。</summary>
        public static double GasBombSelfDamage =>
            Difficulty.IsHard ? 3 : 2;

        // ==================== 道具 · 红磷(31)（§11） ====================

        /// <summary>红磷挂给全体怪物的每回合伤害（§11：「两档均为 3」）。</summary>
        public static int RedPhosphorusBleedDamage =>
            3;

        /// <summary>红磷烟雾持续回合（§11：2 回合，两档相同）。</summary>
        public const int RedPhosphorusBleedTurns = 2;

        /// <summary>红磷给玩家加盾的概率（§11：「50%（困难 40%）」）。</summary>
        public const int RedPhosphorusShield = 3;

        // ==================== buff · 流血（§4 技能 6） ====================

        /// <summary>
        /// 流血每回合伤害上限（§4：「上限 7（困难 10）层」）。
        ///
        /// ⚠️ 语义提醒：<see cref="Buffs.Types.BleedBuff"/> 的 `Stacks` 在这里是**每回合扣血数**、
        /// 不是「层数」—— 所以文档的「7 层 / 10 层」直接落成「每回合最多 7 伤 / 10 伤」。
        /// </summary>
        public static int BleedMaxDamagePerTurn =>
            Difficulty.IsHard ? 10 : 7;

        // ==================== 怪物 · 食人鱼（§6） ====================

        /// <summary>食人鱼每回合咬的伤害（§6：「每回合攻击 5（困难 10）」）。</summary>
        public static double PiranhaBiteDamage =>
            Difficulty.IsHard ? 10 : 5;

        // ==================== 怪物 · 洞潜僵尸（§6） ====================

        /// <summary>洞潜僵尸每回合上 debuff 的概率（§6：「50%（困难 70%）」）。</summary>
        public static double DiverZombieDebuffChance =>
            Difficulty.IsHard ? 0.70 : 0.50;

        // ==================== 怪物 · 穿模骆驼（§6） ====================

        /// <summary>穿模骆驼每回合穿模（跳过玩家回合）的概率（§6：「20%（困难 30%）」）。</summary>
        public static double CamelPhaseThroughChance =>
            Difficulty.IsHard ? 0.30 : 0.20;

        // ==================== 怪物 · 岩浆怪 水瓶（§6） ====================

        /// <summary>水瓶对岩浆怪扣当前血量的比例（§6：「水瓶可扣当前 70%（困难 50%）血量」）。</summary>
        public static double LavaSlimeWaterBottleRatio =>
            Difficulty.IsHard ? 0.50 : 0.70;

        // ==================== 环境 · 矿洞（§5.4，环境本身尚未实现） ====================

        /// <summary>
        /// 矿洞「花当前血量换镐子」的比例（§5.4：「花费 50%（困难 70%）当前血量换镐子」）。
        ///
        /// ⚠️ 目前没有调用方：`EnvType` 里还没有矿洞，这一条是给做矿洞时直接用的占位。
        /// 留在这里而不是留个 TODO 字符串，是因为它已经是**确定的数值**，
        /// 到时候只要新建环境读这一项即可，不用再翻文档。
        /// </summary>
        public static double MineEntryHpRatio =>
            Difficulty.IsHard ? 0.70 : 0.50;

        // ==================== 玩家 debuff（§7「水淹洞穴的四种负面」） ====================

        /// <summary>减压病的 ATK 减量（§7：「ATK -2（困难 5）」）。</summary>
        public static int DecompressionAtkPenalty =>
            Difficulty.IsHard ? 5 : 2;

        /// <summary>呼吸性碱中毒的每回合扣血（§7：「每回合 -2（困难 3）血」）。</summary>
        public static int AlkalosisDamage =>
            Difficulty.IsHard ? 3 : 2;

        /// <summary>搅乱泥沙封背包的回合数（§7：「1（困难 2）回合」）。</summary>
        public static int MuddyWaterTurns =>
            Difficulty.IsHard ? 2 : 1;
    }
}
