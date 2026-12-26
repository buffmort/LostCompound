// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.MapEnvironment;
using LostCompound.Monsters;
using LostCompound.Monsters.Elite;
using LostCompound.Monsters.Normal;

namespace LostCompound.Rooms
{
    public static class MobSpawner
    {
        /**
         * 全地图通用的普通怪池（DESIGN §6.2「普通怪物（只在第 1-3 层出现）」）。
         *
         * 这些怪**任何环境**都可能出现，所以它们不再挂在某一个环境的池子里，
         * 而是所有环境的「公共底子」。每个环境再按 <see cref="EnvPool"/> 叠上自巳的专属怪。
         *
         * 元组字段：(名字, 工厂, 起始层, 结束层)。
         *
         * ⚠️ 层数用「区间」而不是「单个上限」：FromLayer 与 ToLayer 都是**闭区间端点**，
         * 第 FromLayer 层和第 ToLayer 层都算「能出现」（闭区间 [FromLayer, ToLayer]）。
         * 为什么不用单个 MaxLayer：单上限只能表达「第 1 层起、到第 N 层止」，
         * 表达不了「只在第 3-5 层出现」这种**两侧都有界**的怪；将来真加这种怪时
         * 就得把数据结构和过滤条件整个推翻重写。区间模型一次到位。
         * 以后要加一只「只在第 3-5 层」的怪，只需在本表加一行：
         *     ("Xxx", () => new Xxx(), 3, 5)
         */
        /// <summary>
        /// 池里的一只怪。Weight = **相对权重**（不是绝对概率）：
        /// 抽怪时把候选的权重加起来，按各自占比抽 —— 所以 1 和 3 表示「3 倍于 1 的那只」，
        /// 而不是「30%」。全部写 1 就退化成原来的等权重。
        /// </summary>
        private readonly record struct PoolEntry(string Name, Func<Monster> Create, int FromLayer, int ToLayer, double Weight);

        private static readonly PoolEntry[] CommonPool =
        [
            // 僵尸与骷髅：只在第 1-3 层（闭区间 [1, 3]，第 1 层和第 3 层都算）。
            new("僵尸", () => new Zombie(), 1, 3, 1),
            new("骷髅", () => new Skeleton(), 1, 3, 1),

            // 盾兵：第 1-5 层（闭区间 [1, 5]）。它是**纯辅助**怪 —— 自己不打人，
            // 每回合给随机一只其它怪加盾（见 ShieldSoldier 的类注释）。
            // ⚠️「仅在多怪物时出现」不靠这张表表达：单只出场时由 SpawnMany 重抽（见那里）。
            new("盾兵", () => new ShieldSoldier(), 1, 5, 1),

            // 锈铁傀儡：第 2-5 层（闭区间 [2, 5]）。补的是「第 4-5 层通用怪只剩盾兵」这个空档 ——
            // 僵尸与骷髅到第 3 层就退场了，而盾兵自己不打人，没有它的话第 4-5 层
            // 常规战斗全靠环境专属怪撑着。机制是「双向生锈」，见 RustedGolem 的类注释。
            new("锈铁傀儡", () => new RustedGolem(), 2, 5, 1),

            // 第 6-12 层（Hyberty 2026-11-22 设计书）：三只中层通用怪，不分环境。
            // 为什么放在 CommonPool 而不是某个环境的专属池：设计书写的是「出现层数 6–12」，
            // 没提环境 —— 它们是随着层数变深才登场的，不是某张地图的特产。
            // 之前第 6 层起通用池是空的（锈铁傀儡到 5 层就退场），全靠环境专属怪撑着；
            // 这三只补的正是那个空档。
            new("装甲", () => new ArmoredHulk(), 6, 12, 1),
            new("寄生虫", () => new Parasite(), 6, 12, 1),
            new("活棱镜", () => new LivingPrism(), 6, 12, 1),
        ];

        /**
         * 熔岩瀑布的**环境专属**池（DESIGN §6「地图 1」）。
         *
         * ToLayer = int.MaxValue 表示「环境专属怪，任何层都能出现」。
         * 抽怪时候选 = <see cref="CommonPool"/> ∪ 本表，再按层数过滤后**等权重**抽：
         *   - 第 1-3 层 = 僵尸 / 骷髅 / 岩浆怪，各 1/3（与加层数参数之前完全一致）；
         *   - 第 4 层起 = 僵尸与骷髅被层数过滤掉，只剩岩浆怪（必定出岩浆怪）。
         */
        private static readonly PoolEntry[] LavaWaterfallPool =
        [
            // 岩浆怪：熔岩瀑布的环境专属怪，不限层。
            new("岩浆怪", () => new LavaSlime(), 1, int.MaxValue, 1),

            // 硫磺怪（Hyberty 2026-11-08 定）：同样是熔岩瀑布专属、不限层。
            // 它在高温房间里攻击无视 DEF 与盾并附带流血，普通房间里只是普通的 5 点攻击 ——
            // 所以它把「要不要进高温房」这件事的成本又抬高了一档。
            new("硫磺怪", () => new SulphurMonster(), 1, int.MaxValue, 1),
        ];

        /**
         * 水淹洞穴的**环境专属**池（DESIGN §6「地图 2」：食人鱼 / 洞潜僵尸）。
         *
         * ⚠️ 这两只**还没实现**（代码里没有对应类），所以本表暂时是**空的**。
         * 因此水淹洞穴今天只能靠 <see cref="CommonPool"/> 出怪：
         *   - 第 1-3 层 → 僵尸 / 骷髅各 1/2（**本次修复的重点：不再是测试假人**）；
         *   - 第 4 层起 → 通用池被层数过滤空，走 <see cref="SpawnOne"/> 的兜底
         *     「忽略层数限制」再抽一次，于是**破例**出僵尸 / 骷髅（见该方法的注释）。
         *
         * 一旦实现食人鱼 / 洞潜僵尸，只需在下面加两行，MobSpawner 其它代码一行都不用改：
         *     new("食人鱼", () => new Piranha(), 1, int.MaxValue, 1),
         *     new("洞潜僵尸", () => new DiverZombie(), 1, int.MaxValue, 1),
         * 有了专属怪之后，第 4 层起的候选池就不再为空，**不会**再走到「忽略层数」的兜底。
         */
        /// <summary>
        /// 食人鱼在池子里的**相对权重**（Hyberty 2026-11-21 定）。
        ///
        /// 它是**相对权重**，不是"33.3% 的绝对概率"：抽怪时把候选的权重加起来按占比抽，
        /// 最终概率由同池其它怪的权重占比决定。
        ///   第 1 层（6 只候选，食人鱼权重 2，其余各 1）= 2/7 ≈ 28.6%
        ///   第 6 层起（食人鱼 / 洞潜僵尸 / 水蛭）= 2/4 = 50%
        ///
        /// 为什么需要提高：食人鱼的机制（只能 AOE 打、同伴死光自灭）要求它**成对出现**
        /// 才有威胁；等权重时它只有 1/6~1/3，经常孤零零刷出来等于白送。
        /// </summary>
        private const double PiranhaWeight = 2;
        private static readonly PoolEntry[] FloodedCavernPool =
        [
            // 食人鱼：普通怪，不能被单体选中、只能被 AOE 打；同伴全死时自己消失。
            new("食人鱼", () => new Piranha(), 1, int.MaxValue, PiranhaWeight),

            // 洞潜僵尸：精英，100 血，每回合 10% 猝死 / 50% 挂 debuff。
            new("洞潜僵尸", () => new DiverZombie(), 1, int.MaxValue, 1),

            // 水蛭（Hyberty 2026-11-08 定）：普通怪，开局只有 10 血，但靠吸血能涨到 200。
            // 70% 攻击 + 30% 不动；吸血按玩家**实际掉血**算，被盾挡住就吸不到。
            new("水蛭", () => new Leech(), 1, int.MaxValue, 1),
        ];

        /// <summary>
        /// 沙漠的**环境专属**池（DESIGN §6「地图 3」：穿模骆驼）。
        ///
        /// 只有一只精英，所以沙漠的战斗里它每场都在（与熔岩瀑布的岩浆怪同一写法）。
        /// </summary>
        private static readonly PoolEntry[] DesertPool =
        [
            // 穿模骆驼：精英，50 血，20% 让玩家跳过一回合。
            new("穿模骆驼", () => new Camel(), 1, int.MaxValue, 1),

            // 沙虫（Hyberty 2026-11-08 定）：普通怪，开局遁地 ——
            // 单体攻击打不中，只能靠采沙（把它翻出来）或 AOE；遁地时它的伤害翻倍。
            new("沙虫", () => new Sandworm(), 1, int.MaxValue, 1),

            // 木乃伊（Hyberty 2026-11-08 定）：精英，100 血、DEF 10 ——
            // 怕磷系/火系道具（中了磷灼烧 DEF 归零），每回合一半概率给自己上易伤。
            new("木乃伊", () => new Mummy(), 1, int.MaxValue, 1),
        ];

        /// <summary>
        /// 放射性区域专属池（Hyberty 2026-11-22 定）。
        ///
        /// 这层的优先级决策是「先杀谁」：
        ///   秒针虫 —— 不攻击，但只要活着辐射间隔减半，放着不管每 25 秒多掉 2~3 血；
        ///   放射僵尸 —— 每次命中给玩家叠辐照，而辐照又让它自己越打越疼。
        /// 两者都不「直接」打你，但拖下去都会致命，是全层唯一需要排序的图。
        /// </summary>
        private static readonly PoolEntry[] RadioactiveAreaPool =
        [
            // 秒针虫：普通，75 血、不攻击，只要活着就把环境辐射间隔 ×2（减半）。
            new("秒针虫", () => new SecondHandWorm(), 1, int.MaxValue, 1),

            // 放射僵尸：精英，90 血、def 5，攻击力随玩家身上的辐照层数成长。
            new("放射僵尸", () => new RadioactiveZombie(), 1, int.MaxValue, 1),
        ];

        /// <summary>
        /// 一场战斗里同时出现的怪物数上限（= 敌人框能显示的 7 行）。
        ///
        /// 与 <see cref="UI.ConsoleScreen.MaxEnemyRows"/> 是同一个数字的两端：
        /// 这里是「生成侧」的封顶，那里是「显示侧」的封顶。两处必须一起改，
        /// 否则会生成第 8 只、而敌人框只画得下 7 行（静默丢一行）。
        /// </summary>
        public const int MaxMonsters = 7;

        /// <summary>基础「多出一只」概率（0 点战斗计数时）。</summary>
        private const double BaseExtraChance = 0.1;

        /// <summary>每 1 点战斗计数增加的「多出一只」概率。</summary>
        private const double ChancePerFightCount = 0.01;

        /// <summary>Boss 战的概率系数（Hyberty裁定：Boss 战算计数，但概率降为原来的 0.5）。</summary>
        private const double BossChanceMultiplier = 0.5;

        /**
         * 按环境类型、当前层数与战斗计数生成本轮战斗的怪物列表（普通战斗入口）。
         *
         * 多怪公式（Hyberty原话换算）：
         *     chance    = 0.1 + 0.01 × fightCount      // Boss 战再 × 0.5
         *     guaranteed = floor(chance)               // 必然多出的只数
         *     remainder  = chance - guaranteed         // 余数 → 概率多出 1 只
         *     extra      = guaranteed + (rand < remainder ? 1 : 0)
         *     total      = min(1 + extra, MaxMonsters)
         *
         * 自查：
         *     fightCount = 0   → 0.10 → 1~2 只
         *     fightCount = 90  → 1.00 → 必定 2 只
         *     fightCount = 110 → 1.20 → 必定 2 只 + 20% 第 3 只
         *     fightCount = 600 → 7.00 → 封顶 7 只
         *
         * 每多出的一只都**独立**从池里抽（可以重复抽到同一种怪），
         * 并且每次都重新按层数过滤 —— 所以僵尸 / 骷髅默认只会在第 1-3 层出现
         * （唯一例外是「过滤后为空」的兜底，见 <see cref="SpawnOne"/>）。
         *
         * 参数：
         *   layer     当前地图层数（从 1 开始）。防御性处理：layer < 1 时按第 1 层算，
         *             免得将来某个调用方传 0 / 负数把僵尸与骷髅整个过滤掉。
         *   fightCount 本场战斗开始前的累计战斗次数（Player.FightCount）。
         *   isBoss     Boss 战：概率 ×0.5。
         */
        public static List<Monster> Spawn(EnvType envType, int layer, int fightCount, bool isBoss = false)
        {
            int total = RollSpawnCount(fightCount, isBoss);
            return SpawnMany(envType, layer, total);
        }

        /**
         * Boss 房的「额外小怪」入口：Boss 本身固定只有一只，额外小怪从普通池里抽。
         *
         * 为什么单独开一个入口而不是让 BossRoom 调 Spawn 再拼：
         *   Spawn 的返回值包含「本场战斗的基础 1 只」，Boss 房里那 1 只已经被龙占了；
         *   直接拼会得到「龙 + 1~7 只小怪」= 最多 8 只，超出敌人框的 7 行。
         *   这里明确返回 **total - 1** 只额外小怪，且再夹到 MaxMonsters - 1（= 6），
         *   保证「龙 + 额外小怪」总数不超过 7。
         *
         * 概率仍用 Boss 系数（×0.5），与普通战斗的多怪公式同一份实现。
         * 额外小怪走**同一套**「通用池 ∪ 环境专属池」逻辑 —— Boss 房不会另立规则。
         */
        public static List<Monster> SpawnExtras(EnvType envType, int layer, int fightCount)
        {
            int total = RollSpawnCount(fightCount, isBoss: true);
            int extras = Math.Min(total - 1, MaxMonsters - 1);
            return SpawnMany(envType, layer, extras);
        }

        /**
         * 纯函数：按战斗计数算出这一战总共生成几只怪（含基础 1 只）。
         *
         * 独立成一个方法，是为了让「概率 → 只数」这段公式只有一份实现：
         * 普通战斗（<see cref="Spawn"/>）与 Boss 额外怪（<see cref="SpawnExtras"/>）
         * 都走它，不会出现「两处各写一遍、改一处忘另一处」。
         *
         * fightCount 为负数时按 0 算（防御性：调用方传错不该把概率压到 0.1 以下）。
         */
        public static int RollSpawnCount(int fightCount, bool isBoss = false)
        {
            int safeFightCount = Math.Max(fightCount, 0);
            double chance = BaseExtraChance + ChancePerFightCount * safeFightCount;
            if (isBoss) chance *= BossChanceMultiplier;

            int guaranteed = (int)Math.Floor(chance);
            double remainder = chance - guaranteed;
            int extra = guaranteed + (Random.Shared.NextDouble() < remainder ? 1 : 0);

            return Math.Min(1 + extra, MaxMonsters);
        }

        /**
         * 生成 count 只怪。每只都**独立**调用 SpawnOne（独立抽池、独立过滤层数），
         * 所以可以抽到同一种怪 —— 这正是「多只」的语义，不是 bug。
         */
        private static List<Monster> SpawnMany(EnvType envType, int layer, int count)
        {
            // 层数下限夹到 1：层数系统落地前，任何「未初始化 / 传错」的 0 都等价于第 1 层。
            int currentLayer = Math.Max(layer, 1);

            List<Monster> monsters = [];

            // ⚠️ count <= 0 必须**直接返回空列表**：Boss 房里 SpawnExtras 算出 extras=0
            // （RollSpawnCount 返回 1，减 1 就是 0）时，这里若不拦，后面的
            // 「双保险重抽」分支会对空列表做 monsters[0] 访问；更重要的是
            // 万一将来有人把 for 循环的边界写成别的形式，0 也会被算成「至少 1 只」。
            // 统一在入口收口：不生成就是不生成，调用方拿到空列表。
            if (count <= 0) return monsters;

            for (int i = 0; i < count; i++)
            {
                // 只有「这一整场就 1 只」时才禁止这些怪：多怪物时它们才允许出场。
                // 注意判定依据是 **count**（本场计划生成几只），不是 monsters.Count ——
                // 后者在循环中还没填满，用它判断会把「多怪」误判成「单怪」。
                //
                // 盾兵：纯辅助，单只时没人可保护。
                // 食人鱼（Hyberty 2026-11-21）：单只时玩家打死它身边的怪它就自灭，
                //   构不成威胁 —— 所以单只场次换成池里别的怪。
                bool multi = count > 1;
                monsters.Add(SpawnOne(envType, currentLayer, allowShieldSoldier: multi, allowPiranha: multi));
            }

            // 双保险：万一因为兜底逻辑还是抽出了「只有一只盾兵」的场面，重抽一次（最多 8 次）。
            // 为什么需要它：SpawnOne 的兜底分支会忽略层数过滤，理论上可能绕过上面的 count 判断。
            // 重抽仍失败就保持原样（宁可出一只盾兵，也不能在这里死循环或崩）。
            for (int attempt = 0; attempt < 8 && monsters.Count == 1 &&
                   (monsters[0] is ShieldSoldier || monsters[0] is Piranha); attempt++)
            {
                monsters[0] = SpawnOne(envType, currentLayer, allowShieldSoldier: false, allowPiranha: false);
            }

            return monsters;
        }

        /**
         * 按环境类型取「环境专属池」。未实现的环境返回空表 —— 它们就只用通用池。
         *
         * 这样加新环境时只需在这里加一个 case + 一张专属池表；
         * 专属池为空的含义是「该环境还没有原生怪」，不是「该环境没有怪」。
         */
        private static PoolEntry[] EnvPool(EnvType envType) =>
            envType switch
            {
                EnvType.LavaWaterfall => LavaWaterfallPool,
                EnvType.FloodedCavern => FloodedCavernPool,
                EnvType.Desert => DesertPool,
                EnvType.RadioactiveArea => RadioactiveAreaPool,
                // 未实现的环境（含 None）：没有专属怪，只用通用池。
                _ => [],
            };

        /**
         * 抽一只怪：候选 = 通用池 ∪ 环境专属池，合并后按层数过滤，再**等权重**取一只。
         *
         * 空池兜底（硬要求：绝不能因为池空而崩溃）：
         *   1. 第一优先：过滤后为空 → **忽略层数限制**，用「通用池 + 专属池」的全部成员再抽一次。
         *      今天只有「水淹洞穴第 4 层起」会走到这里（专属池为空、通用池 [1,3] 全被滤掉），
         *      于是会**破例**出僵尸 / 骷髅 —— 这是**临时状态**：该环境还没有原生怪，
         *      只能借用通用池。实现食人鱼 / 洞潜僵尸（填进 <see cref="FloodedCavernPool"/>）后，
         *      第 4 层起的候选池不再为空，这条兜底就不会再被走到。
         *   2. 第二优先：如果连「全部成员」都是空的（两张表都空，理论上不该发生），
         *      打印一行醒目的警告并回退到**岩浆怪** —— 它的区间是 [1, ∞]，任何层都可用，
         *      所以这个回退分支自身**不可能**再抽到空池。
         *
         * 为什么第 1 步不直接回退到岩浆怪：水淹洞穴第 4 层起出岩浆怪（熔岩专属怪）
         * 比出通用池的僵尸 / 骷髅更不符合环境设定；借用通用池的怪是偏差最小的临时解。
         */
        private static Monster SpawnOne(EnvType envType, int layer, bool allowShieldSoldier = true, bool allowPiranha = true)
        {
            PoolEntry[] pool =
                [.. CommonPool, .. EnvPool(envType)];

            // 「盾兵只在多怪物时出现」：单只出场的场合由调用方传 false，
            // 这里把池子里的盾兵整条过滤掉（按表里的名字过滤，最直接、也不用 new 一个实例来判类型）。
            if (!allowShieldSoldier)
            {
                pool = pool.Where(m => m.Name != "盾兵").ToArray();
            }

            // 「食人鱼只在多怪物时出现」（Hyberty 2026-11-21）：
            // 它单只刷出等于白送 —— 机制是「只能被 AOE 打 + 同伴死光自灭」，
            // 孤零零一只时玩家只要打死它身边的怪它就自己没了，完全构不成威胁。
            // 所以单只场次直接把它排除（与盾兵同一写法）。
            if (!allowPiranha)
            {
                pool = pool.Where(m => m.Name != "食人鱼").ToArray();
            }

            PoolEntry[] available =
                pool.Where(m => m.FromLayer <= layer && layer <= m.ToLayer).ToArray();

            if (available.Length > 0)
            {
                return CreateSpawned(PickWeighted(available).Create, layer);
            }

            // 兜底 1：忽略层数限制，从「通用池 + 专属池」的全部成员里抽。
            if (pool.Length > 0)
            {
                Console.WriteLine("【警告】" + envType + " 第 " + layer +
                                  " 层没有符合层数区间的怪（专属池为空、通用池又被层数滤掉），" +
                                  "临时忽略层数限制，从全部候选里抽一只。实现该环境的原生怪后不会再走到这里。");
                return CreateSpawned(PickWeighted(pool).Create, layer);
            }

            // 兜底 2：两张表都空（理论上不该发生）—— 醒目警告 + 岩浆怪（[1, ∞]，永远可用）。
            Console.WriteLine("【警告】" + envType + " 第 " + layer +
                              " 层的候选池完全为空（通用池与环境专属池都没有成员），已回退到岩浆怪。请检查 MobSpawner 的池表！");
            return CreateSpawned(() => new LavaSlime(), layer);
        }

        /// <summary>
        /// 按权重抽一条（Hyberty 2026-11-21）。
        ///
        /// 权重是**相对值**：把候选的 Weight 加起来，掷一个 [0, 总权重) 的数，
        /// 落在谁的区间里就是谁。全部填 1 时，这就是原来的"等权重随机"。
        ///
        /// 权重 <= 0 的条目会被跳过（防御性：将来有人填 0 表示"暂时禁用"也能按预期工作）；
        /// 万一所有条目都是 0（理论上不该发生），退回等权重，绝不返回 null。
        /// </summary>
        private static PoolEntry PickWeighted(PoolEntry[] entries)
        {
            double total = 0;
            foreach (PoolEntry e in entries) if (e.Weight > 0) total += e.Weight;

            if (total <= 0) return entries[Random.Shared.Next(entries.Length)];

            double roll = Random.Shared.NextDouble() * total;
            foreach (PoolEntry e in entries)
            {
                if (e.Weight <= 0) continue;
                roll -= e.Weight;
                if (roll < 0) return e;
            }

            // 浮点误差兜底：上面没返回就说明刚好落在末端，取最后一个有权重的
            for (int i = entries.Length - 1; i >= 0; i--) if (entries[i].Weight > 0) return entries[i];
            return entries[^1];
        }

        /// <summary>
        /// 造出来之后补一句 <see cref="Monster.OnSpawn"/>：把「本场层数」告诉怪物。
        /// 盾兵靠它把血量定成 `10 × 层数`；其它怪默认什么也不做。
        /// </summary>
        private static Monster CreateSpawned(Func<Monster> create, int layer)
        {
            Monster m = create();
            m.OnSpawn(layer);
            return m;
        }
    }
}
