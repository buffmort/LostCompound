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

        private const double EliteWeight = 0.5;
        private static readonly PoolEntry[] FoggedCityPool =
        [
            new("做题蠕虫", () => new ExamWorm(), 1, int.MaxValue, EliteWeight),
        ];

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
            new("洞潜僵尸", () => new DiverZombie(), 1, int.MaxValue, EliteWeight),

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
            new("穿模骆驼", () => new Camel(), 1, int.MaxValue, EliteWeight),

            // 沙虫（Hyberty 2026-11-08 定）：普通怪，开局遁地 ——
            // 单体攻击打不中，只能靠采沙（把它翻出来）或 AOE；遁地时它的伤害翻倍。
            new("沙虫", () => new Sandworm(), 1, int.MaxValue, 1),

            // 木乃伊（Hyberty 2026-11-08 定）：精英，100 血、DEF 10 ——
            // 怕磷系/火系道具（中了磷灼烧 DEF 归零），每回合一半概率给自己上易伤。
            new("木乃伊", () => new Mummy(), 1, int.MaxValue, EliteWeight),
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
            new("放射僵尸", () => new RadioactiveZombie(), 1, int.MaxValue, EliteWeight),
        ];

        public const int MaxMonsters = 3;

        public static int RollSpawnCount(int layer, bool isBoss = false)
        {
            (int pairs, int triples) = layer switch
            {
                <= 2 => (15, 0),
                <= 4 => (35, 0),
                <= 6 => (50, 5),
                <= 8 => (55, 15),
                <= 10 => (55, 25),
                _ => (50, 35)
            };
            // 首领战的双怪、三怪概率分别减半，余量归单怪。
            int roll = Random.Shared.Next(isBoss ? 200 : 100);
            return roll < triples ? 3 : roll < triples + pairs ? 2 : 1;
        }

        public static List<Monster> Spawn(EnvType envType, int layer, bool firstFight = false) =>
            SpawnMany(envType, layer, firstFight && layer == 1 ? 1 : RollSpawnCount(layer));

        public static List<Monster> SpawnExtras(EnvType envType, int layer) =>
            SpawnMany(envType, layer, RollSpawnCount(layer, isBoss: true) - 1);

        private static List<Monster> SpawnMany(EnvType envType, int layer, int count)
        {
            List<Monster> monsters = new(count);
            if (count == 0) return monsters;

            layer = Math.Max(layer, 1);
            PoolEntry[] local = EnvPool(envType);
            // 一场只建一份候选表，保留通用池在前、环境池在后的抽取顺序。
            PoolEntry[] candidates = new PoolEntry[CommonPool.Length + local.Length];
            int available = 0;
            AddEligible(CommonPool, true);
            AddEligible(local, true);

            while (monsters.Count < count)
            {
                if (available == 0)
                {
                    Console.WriteLine($"【警告】{envType} 第 {layer} 层没有符合条件的怪，临时放宽层数限制。");
                    AddEligible(CommonPool, false);
                    AddEligible(local, false);
                    if (available == 0)
                    {
                        monsters.Add(CreateSpawned(() => new LavaSlime(), layer));
                        continue;
                    }
                }

                PoolEntry entry = PickWeighted(candidates.AsSpan(0, available));
                Monster monster = CreateSpawned(entry.Create, layer);
                monsters.Add(monster);
                if (monster is ShieldSoldier or Piranha or Camel)
                {
                    // 移除同名候选，不能交换末项，否则会改变权重区间顺序。
                    int keep = 0;
                    for (int i = 0; i < available; i++)
                        if (candidates[i].Name != entry.Name) candidates[keep++] = candidates[i];
                    available = keep;
                }
            }
            return monsters;

            void AddEligible(PoolEntry[] pool, bool checkLayer)
            {
                foreach (PoolEntry entry in pool)
                {
                    if (checkLayer && (layer < entry.FromLayer || layer > entry.ToLayer)) continue;
                    if (count == 1 && entry.Name is "盾兵" or "食人鱼") continue;
                    if (!checkLayer && AlreadySpawnedUnique(entry.Name)) continue;
                    candidates[available++] = entry;
                }
            }

            bool AlreadySpawnedUnique(string name)
            {
                foreach (Monster m in monsters)
                    if (m.Name == name && m is ShieldSoldier or Piranha or Camel) return true;
                return false;
            }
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
                EnvType.FoggedCity => FoggedCityPool,
                EnvType.RadioactiveArea => RadioactiveAreaPool,
                // 未实现的环境（含 None）：没有专属怪，只用通用池。
                _ => [],
            };


        /// <summary>
        /// 按权重抽一条（Hyberty 2026-11-21）。
        ///
        /// 权重是**相对值**：把候选的 Weight 加起来，掷一个 [0, 总权重) 的数，
        /// 落在谁的区间里就是谁。全部填 1 时，这就是原来的"等权重随机"。
        ///
        /// 权重 <= 0 的条目会被跳过（防御性：将来有人填 0 表示"暂时禁用"也能按预期工作）；
        /// 万一所有条目都是 0（理论上不该发生），退回等权重，绝不返回 null。
        /// </summary>
        private static PoolEntry PickWeighted(ReadOnlySpan<PoolEntry> entries)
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
