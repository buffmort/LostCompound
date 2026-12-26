// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Items
{
    /// <summary>
    /// 道具 ID 的唯一来源。
    ///
    /// 为什么要有这个文件？
    ///   以前 ID 是硬编码在两个地方：道具类里写 Item(1, ...)，配方里写 [5, 1]。
    ///   同一个 ID 出现多次，改一处忘一处，编译器还不报错。
    ///   现在只在这里定义一次，其它地方一律引用常量。
    ///
    /// const 是什么？
    ///   相当于 Java 的 static final。
    ///   它是「编译期常量」—— 值必须在写代码时就能确定（数字、字符串），
    ///   编译器会把它内联到使用处。所以它天然是 static，不用再写 static。
    ///
    /// ID 分段（对应设计文档的配方层级）：
    ///   1-9   基础材料 + 配方 0
    ///   10-20 配方 1
    ///   21-29 配方 2
    ///   30-40 特殊 / fatal
    /// </summary>
    public static class ItemIds
    {
        // ---- 配方 0：基础材料与消耗品 ----

        /// <summary>硫磺</summary>
        public const int Sulphur = 1;

        /// <summary>木头</summary>
        public const int Wood = 2;

        /// <summary>木炭（文档中称「碳」）</summary>
        public const int Charcoal = 3;

        /// <summary>热硫</summary>
        public const int FushionSluphur = 4;

        /// <summary>白磷</summary>
        public const int WhitePhosphorus = 5;

        /// <summary>沙子</summary>
        public const int Sand = 6;

        /// <summary>玻璃罐</summary>
        public const int GlassJar = 7;

        /// <summary>水瓶</summary>
        public const int WaterBottle = 8;

        /// <summary>金属</summary>
        public const int Metal = 9;

        /// <summary>硫酸</summary>
        public const int SulfuricAcid = 10;

        /// <summary>放射性矿物（设计文档道具表把它列在配方 0 段，故 ID 11 放在这里）</summary>
        public const int RadioactiveOre = 11;

        // ---- 配方 1 ----
        // 按设计文档的 ID 编号。缺号的（13 核电池、16 万能药、19/20…）
        // 是尚未实现的道具，等真正做的时候在对应位置补上，不要把编号往后挤。

        /// <summary>镐子</summary>
        public const int Pickaxe = 12;

        /// <summary>碘（原材料）</summary>
        public const int Iodine = 14;

        /// <summary>碘片</summary>
        public const int IodineTablet = 15;

        /// <summary>金属罐</summary>
        public const int MetalCan = 17;

        /// <summary>热硫罐（容器：装起来的热硫不会 3 回合后消失）</summary>
        public const int HeatSulphurCan = 19;

        /// <summary>药（+5 最大生命 +15 血，可用 3 次）</summary>
        public const int Medicine = 20;
        public const int Coffee = 30;
        public const int UniversalMedicine = 16;
        public const int GoldenMedicine = 32;
        internal const int RetiredDivisionOperator = 35;
        public const int ReverseMedicine = 36;
        public const int GodPotion = 42;
        public const int RadiationSword = 23;
        public const int HybertyVariable = 33;
        public const int RhythmString = 34;
        public const int NuclearBattery = 13;
        public const int ElectronCloud = 43;
        public const int UnfinishedScaleArmor = 46;
        public const int ScaleArmor = 47;
        public const int ChainLink = 48;
        public const int ChainArmor = 49;
        public const int HybertyDrop = 37;
        public const int VariableI = 38;
        public const int Dice = 39;
        public const int LoopPump = 40;
        public const int NullItem = -1;

        /// <summary>放射金属罐</summary>
        public const int RadioactiveMetalCan = 18;

        /// <summary>铁剑</summary>
        public const int IronSword = 21;

        /// <summary>磷化剑</summary>
        public const int PhosphorusSword = 22;

        /// <summary>盔甲</summary>
        public const int Armor = 24;

        /// <summary>
        /// 盖革计数器（饰品）：把所在房间的辐射间隔 ×1.25（原设计为 +5 秒，Hyberty 2026-11-22 改）。
        /// 编号取空出来的 25 —— 前后邻居 24 盔甲 / 26 毒气弹都已占用，按「只补空号不挤号」的约定。
        /// </summary>
        public const int GeigerCounter = 25;

        /// <summary>毒气弹</summary>
        public const int GasBomb = 26;

        /// <summary>斗篷</summary>
        public const int Cloak = 27;

        /// <summary>压缩沙瓶</summary>
        public const int CompressedSandBottle = 29;

        /// <summary>盾</summary>
        public const int Shield = 28;

        /// <summary>红磷</summary>
        public const int RedPhosphorus = 31;

        // ---- 配方 0 补全 ----

        /// <summary>布料（ID 41，按设计文档的编号取；41 超出上面 30-40 的分段，照「允许跳号」直接使用）</summary>
        public const int Cloth = 41;

        /// <summary>硫酸剑（ID 44）：铁剑 + 硫酸合成，**获得即消失**（只是句玩笑，不是真装备）</summary>
        public const int SulfuricSword = 44;

        /// <summary>镜子（ID 45）：两组基础属性对换 + 背包数量整体轮换一格，用完即消失</summary>
        public const int Mirror = 45;
        public const int Compass = 50;
    }
}
