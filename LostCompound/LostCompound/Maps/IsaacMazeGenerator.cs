// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using System.Text;
using LostCompound.MapEnvironment;
using LostCompound.Rooms;
using LostCompound.Rooms.Types;
using LostCompound.Tools.Debug;   // DebugState：调试模式下全图可见（去迷雾）
using LostCompound.Tools;         // DifficultyValues：矿脉数量按难度取

namespace LostCompound.Maps
{
    /**
     * **以撒式房间生成器（IMG = Isaac Maze Generator）**。
     *
     * 与旧版（树状窄通道）的根本区别：
     *   · 旧版把**每一个格子**都变成房间，再用 DFS 挖成一棵树 —— 任意两格之间只有一条路，
     *     「要不要绕」不构成决策，而且 10 层要清约 490 间房、打约 320 场仗。
     *   · 新版只挑**一部分格子**变成房间（每层 14~26 间），再从中心随机生长、随机加环，
     *     于是有多条路可选，还有天然的死胡同
     *     （死胡同末端放宝物房 / 合成台，正是以撒的布局逻辑）。
     *
     * 数值口径（Hyberty 2026-11-01 定，p0）：
     *   · 每层房间数 = 10 + 2×(边长-5)：7×7 → 14 间，13×13 → 26 间；10 层合计约 188 间；
     *   · 战斗房占普通房间的 **45%**（其余空房）→ 一局约 85 场战斗；
     *   · 环的比例 20%（相邻但没门的两间房里打通两成）。
     *
     * 外观的关键约束：**禁止 2×2 的房间块**。以撒的楼层里房间永远是一格宽的一条条分叉，
     * 一旦允许四间贴成方块，整张图就成了蜂窝 —— 这才是「看上去太密集」的真正来源。
     *
     * ⚠️ 没被选中的格子放 <see cref="BlankRoom"/>：它**没有门**，所以走不进去，
     *   在地图上显示成「 . 」。这是「房间少了但地图还很大」的实现方式。
     */
    public class IsaacMazeGenerator
    {
        // 方向对应的行列偏移，按 (int)Direction 索引：上、下、左、右
        private static readonly int[] DRows = [-1, 1, 0, 0];
        private static readonly int[] DCols = [0, 0, -1, 1];

        private readonly int _rows;
        private readonly int _cols;
        private readonly Room[][] _grid;

        /// <summary>
        /// 本层的环境对象（同一层所有房间**共享同一个实例** —— 水量等状态才能互相看见）。
        /// 在新版里由构造函数创建并存下来：房间类型是 <see cref="Generate"/> 里逐个分配的，
        /// 那时候已经拿不到构造参数了。
        /// </summary>
        private readonly Environment _env;
        internal Environment LayerEnvironment => _env;

        /// <summary>
        /// 本局专用的随机源。**它是“种子 → 地形”这套存档方案的地基。**
        ///
        /// 为什么不能用 `Random.Shared`：那是进程级的全局实例，**无法播种**，
        /// 所以「同样的种子生成同样的地图」根本不成立 —— 存档里只存种子就还原不出来。
        /// 改成每个生成器持有自己的 `Random(seed)`，6 个随机点全走它，才能复现。
        ///
        /// ⚠️ 关于线程安全：`Random` 实例**不是**线程安全的，而原来的 `Random.Shared` 是。
        /// 本类只在建图时（单线程、构造之后立刻 Generate）用它，所以没有问题；
        /// 如果将来要并行建多张图，必须各自 new 一个，绝不能共用一个实例。
        /// </summary>
        private readonly Random _rng;

        // ── 辐射场参数（设计文档 §5.6，Hyberty 2026-11-22 定下了区间与"保留小数"）──

        /// <summary>
        /// 辐射间隔下限（秒）：噪声值 0 → 每 5 秒扣 1 血。
        /// **必须 public**：辐射热力图（<c>Tools/Debug/RadiationMapExport</c>）要拿它算色域，
        /// 渲染端不该再抄一份数字 —— 否则改了区间这里忘了改，热力图就会悄悄错位。
        /// </summary>
        public const double RadiationMinSeconds = 5.0;

        /// <summary>辐射间隔上限（秒）：噪声值 1 → 每 15 秒扣 1 血（Hyberty 把 30 调成了 15）。</summary>
        public const double RadiationMaxSeconds = 15;

        /// <summary>
        /// 噪声频率：**决定"多长的距离内变化一次"**，也就是毒气带有多大。
        ///
        /// 0.18 = 大约 5~6 格走完一个噪声周期 —— 这张图（10×10）上会出现 2~3 片起伏，
        /// 相邻房间的秒数接近（差 1~3 秒），玩家能感到"往这边走越来越毒"。
        /// 调到 1.0 就变成每格一个周期，看起来和随机数没区别；
        /// 调到 0.05 则整张图几乎是同一个数，等于没有分布。
        /// 想改"成片程度"只动这一个数。
        /// </summary>
        private const double RadiationNoiseFrequency = 0.18;

        // ── 矿脉参数（设计文档 §5.6：「最少 3 个房间可采」）──

        /// <summary>
        /// 放射性区域有几间房带矿脉（§5.6：「最少 3 个（困难 2）个房间可采」）。
        ///
        /// 这里用的是**文档的字面值**，不按房间数取比例。
        /// 曾经写过「按比例算、下限 = 这个数」，但放射地固定 10×10、
        /// `RoomCountForLayer` 给 20 间房，`20 × 0.15` 恰好等于 3 ——
        /// 与普通档的 3 撞在同一数值上，困难档把下限降到 2 **完全不起作用**
        /// （比例算出来的 3 更大，`Math.Max` 永远选中 3）。
        /// 图大小是固定的，比例本来就发挥不了作用；留一个能真正生效的数字更省事。
        /// </summary>
        private static int MinOreVeins => DifficultyValues.MinOreVeins;

        /// <summary>
        /// 本局的随机种子。存档只存它 + 进度坐标，地形由它重新算出来。
        ///
        /// 类型是 **long**（64 位）：这样「时间戳类」的种子（如 `DateTime.Ticks`、
        /// `Environment.TickCount64`）可以直接丢进来，不用先想办法挤进 int。
        /// </summary>
        public long Seed { get; }
        public bool MagicEnabled { get; }

        /// <summary>
        /// 这张图属于**第几层** —— 生成时由调用方传进来的快照。
        ///
        /// 为什么要在这里存一份：`FightRoom` / `BossRoom` 要按层数出怪
        /// （盾兵 `10 × 层数` 血、怪物的出现层数区间），而地图就是 <c>Room[][]</c>，
        /// 数组上没地方挂属性；跟着「这张图是怎么来的」一起记在这里最省事。
        ///
        /// ⚠️ 不要把它当权威值去改：它是**快照**，权威值在
        /// <see cref="LostCompound.Tools.GameProgress.Layer"/>。
        /// 换层时先 <c>GameProgress.EnterNextLayer()</c>，再用新层数造一张新图，
        /// 两者就自然一致；反过来「只改这里」不会影响任何刷怪逻辑。
        /// </summary>
        public int Layer { get; }

        /// <summary>
        /// 生成算法的版本号。**存档里会存一份，读档时比对。**
        ///
        /// 为什么必须有：种子的全部魔力就是「同一种子 + 同一份算法 = 同一张图」。
        /// 以后只要动了这里的任何一个掷点顺序、概率、房间比例，旧存档的种子就会
        /// 算出**另一张地图** —— 玩家可能站在一堵新生成的墙里，或者宝箱房凭空消失，
        /// 而且全程不报错。
        ///
        /// 所以：**只要改了本类的建图逻辑，就把这个数字 +1**，
        /// 旧档会被明确拒绝，而不是安静地变成另一张图。
        ///
        /// 版本历史：
        ///   1 = 旧的树状窄通道（每个格子都是房间 + DFS 挖通）
        ///   2 = 以撒式（挑格子生长 + 加环 + 45% 战斗房）—— 2026-11-01 p0 重做
        ///   3 = 以撒式·稀疏走廊版（房间隔走廊 + 层尺寸 7→13 + 格子宽 5）—— 2026-11-01 当天被Hyberty否掉
        ///   4 = 以撒式·**无走廊**版（房间相邻 + 禁止 2×2 房间块 + 层尺寸 7→13 + 格子宽 5）
        ///   5 = 战斗房比例 45% → **67%**（Hyberty要求一局 75 场战斗）
        ///   6 = 高温房间（约 25% 的房间置 IsHot，仅熔岩瀑布）—— 2026-11-01
        ///   7 = 「最远格」在等距候选中随机挑（原先取遍历第一个，Boss 位置几乎不随种子变）
        /// </summary>
        public const int GeneratorVersion = 8;

        /// <param name="sharedEnv">
        /// 已经创建好的环境对象。给了就直接用，不给就按 <paramref name="envType"/> 自己造一个。
        ///
        /// 为什么需要这个参数（Hyberty 2026-11-22 实测发现）：调试战斗由
        /// <c>DebugMenu</c> 先造一个环境交给 <c>RunBattle</c>，再在这里生成一张图撑版面。
        /// 如果这里**再造一个**，玩家脚上那个（<c>p.CurrentEnvironment</c>，状态栏读它）
        /// 和战斗真正推进的那个就不是同一个实例 —— 涨潮者的潮涌涨的是战斗那份水位，
        /// 状态栏显示的却是地图那份，永远停在 0/15，看起来像技能没生效。
        /// 正常一局里两者本来就是同一个实例，只有调试路径会分叉。
        /// </param>
        public IsaacMazeGenerator(int rows, int cols, EnvType envType, long seed, int layer,
                                  Environment sharedEnv = null, bool? magicEnabled = null)
        {
            MagicEnabled = magicEnabled ?? (Difficulty.Current == GameDifficulty.Hard && Save.Profile.Current.HardCleared);
            _rows = rows;
            _cols = cols;
            Seed = seed;
            Layer = Math.Max(layer, 1);   // 传 0 / 负数当第 1 层，别让刷怪逻辑拿到 0
            _rng = new Random(ToRngSeed(seed));
            // Java: new Room[rows][cols]；C# 保持交错数组，需要逐行分配
            _grid = new Room[rows][];
            for (int r = 0; r < rows; r++)
            {
                _grid[r] = new Room[cols];
            }

            // 全场先铺成 BlankRoom（没有门、走不进去），再由 Generate() 挑出真正的房间。
            // 环境对象只创建一次，同一层所有房间共享（水量等状态才能互相看见）。
            // 调用方备好了就复用它（见 sharedEnv 的说明），否则按 envType 造一个。
            _env = sharedEnv ?? EnvironmentFactory.Create(envType);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    _grid[r][c] = new BlankRoom(_env);
                }
            }
        }

        /// <summary>
        /// 把 64 位的种子折成 `Random` 能接受的 32 位种子。
        ///
        /// 为什么要折：`System.Random` 的构造函数只收 int（这是 BCL 的限制，不是我们的选择）。
        /// 种子对外的类型仍是 <c>long</c>，存档、打印、玩家读到的都是 64 位那个原值。
        ///
        /// ⚠️ **兼容性靠这一句**：种子落在 int 范围内时**原样使用**，不做任何混合 ——
        ///   这样旧存档（当时种子是 int）读出来生成的地图与升级前**逐格一致**。
        ///   只有超出 int 范围的种子（如时间戳）才走 SplitMix64 收尾混合，
        ///   以保证 64 位输入也能均匀散到 32 位，而不是简单截断（截断会让高位全失效）。
        ///
        /// 代价（要知道）：两个不同的 long 仍可能折出同一个 int，即**理论上会撞图**。
        ///   32 位空间有约 43 亿种，实际游戏里无所谓；真要 64 位全用上，
        ///   就得换掉 System.Random、自己写一个 64 位 PRNG（如 xoshiro256**）。
        /// </summary>
        private static int ToRngSeed(long seed)
        {
            if (seed >= int.MinValue && seed <= int.MaxValue)
            {
                return (int)seed;   // 旧存档走这条，地图不变
            }

            // SplitMix64 的收尾混合：把 64 位扰动成 32 位
            ulong z = (ulong)seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return unchecked((int)z);
        }

        // ==================== 生成 ====================

        /// <summary>
        /// 每层的房间总数：`10 + 2×(边长−5)` —— 7×7 → 14 间，8×8 → 16，…，13×13 → 26。
        ///
        /// 为什么不用「格子数的百分比」：格子是平方增长（49 → 169，3.4 倍），
        /// 按比例算会让第 9/10 层变成 40 间以上，一局又回到两三百场战斗。
        /// 按边长线性给，10 层合计约 188 间（其中非死胡同的普通房约 112 间，按 67% 出战斗 → 一局约 75 场）。
        ///
        /// ⚠️ 实际能放多少间还受「禁止 2×2 房间块」限制：格子上限大约是 `rows × cols / 2`，
        ///    14~26 间远没到上限，所以这个公式不会被约束卡住。
        /// 返回前夹到 `[4, rows*cols]`：小图别超出格子数，也别少于 4 间（起点 + Boss + 2 间）。
        /// </summary>
        public static int RoomCountForLayer(int rows, int cols)
        {
            int size = Math.Min(rows, cols);
            int target = 10 + 2 * (size - 5);
            return Math.Clamp(target, Math.Min(4, rows * cols), rows * cols);
        }

        /// <summary>
        /// 非矿井普通候选房中直接显示为战斗房的概率。
        /// ⚠️ 改这个数就等于改「同种子生成的房间类型」，必须同时 +1 <see cref="GeneratorVersion"/>。
        /// </summary>
        public const double FightRoomRatio = 0.40;

        private Room RollOrdinaryRoom()
        {
            double roll = _rng.NextDouble();
            if (roll < FightRoomRatio) return new FightRoom(_env);
            double encounter = (roll - FightRoomRatio) / 0.25;
            if (encounter >= 1) return new EmptyRoom(_env);
            // 建图时确定结果，读档或折返都不会重掷。
            Room room = encounter switch
            {
                < 0.25 => new FightRoom(_env),
                < 0.50 => new TreasureRoom(_env),
                _ => new EmptyRoom(_env)
            };
            room.IsMystery = true;
            // 复用建图掷点，不改变旧种子的后续房间和门。
            if (_env?.Type == EnvType.FoggedCity && room is EmptyRoom empty)
            {
                // 保留原有城市事件，只将原布包区间按同一比例分给三个事件。
                double rollCity = encounter < 0.80 ? (encounter - 0.50) / 0.30 : (encounter - 0.80) / 0.20;
                empty.CityEvent = rollCity < 0.5 ? CityEvent.School
                    : rollCity < 5.0 / 6 ? CityEvent.Furnace : CityEvent.Tram;
            }
            return room;
        }

        /// <summary>加环概率：相邻但还没门的两间房，按这个概率打通（Hyberty裁定 20%）。</summary>
        public const double LoopChance = 0.2;

        /// <summary>
        /// 高温房间占比（Hyberty裁定 2026-11-01：约 25%，熔岩瀑布每层 4~6 间）。
        /// 只对声明了 <see cref="MapEnvironment.Environment.HasHotRooms"/> 的环境生效。
        /// </summary>
        public const double HotRoomRatio = 0.25;

        /// <summary>
        /// 生成整层（**以撒式房间图**）。三步：
        ///   ① 从地图中心随机生长出目标数量的房间，**且不许出现 2×2 的房间块**；
        ///   ② 随机加环（相邻但没门的两间房里打通两成）—— 多条路可走；
        ///   ③ 最远的房间给 Boss；死胡同给宝物 / 合成台；其余按 67% 给战斗、33% 空房。
        ///
        /// 为什么禁止 2×2 房间块：一旦允许四间房贴成一个方块，地图看上去就是一整片蜂窝 ——
        ///   而**以撒的楼层里任何位置都不会出现 2×2 的房间块**，房间永远是一格宽的一条条分叉。
        ///   这条规则比任何随机权重都更能决定「像不像以撒」，所以放在生长的第一顺位。
        ///
        /// 房间之间**没有走廊**：相邻的两间房共用一道墙，墙上有门就通，玩家一步走一间房。
        /// （2026-11-01 早先做过「房间之间隔一格走廊」的版本，Hyberty否掉了：不要走廊。）
        /// </summary>
        public void Generate()
        {
            int target = Math.Min(RoomCountForLayer(_rows, _cols), _rows * _cols);

            // 房间占用表：生长时既要查「这格有没有房」，也要查「放了它会不会凑成 2×2」
            bool[][] occupied = new bool[_rows][];
            for (int r = 0; r < _rows; r++) occupied[r] = new bool[_cols];
            List<(int Row, int Col)> rooms = new(target);

            // 起点放地图正中心：从角落长会全挤在左上角，大图上看起来「房间只占了一小块」
            (int Row, int Col) origin = (_rows / 2, _cols / 2);
            Place(origin);

            int guard = 0;
            Span<(int Row, int Col, Direction Dir)> options = stackalloc (int, int, Direction)[AllDirections.Length];
            while (rooms.Count < target && guard++ < _rows * _cols * 40)
            {
                (int Row, int Col) from = rooms[_rng.Next(rooms.Count)];

                int optionCount = 0;
                foreach (Direction dir in AllDirections)
                {
                    int nr = from.Row + DRows[(int)dir];
                    int nc = from.Col + DCols[(int)dir];
                    if (!IsInside(nr, nc)) continue;
                    if (occupied[nr][nc]) continue;
                    if (WouldMake2x2(occupied, nr, nc)) continue;
                    options[optionCount++] = (nr, nc, dir);
                }
                if (optionCount == 0) continue;      // 这间房四周都长不了，换一间

                (int Row, int Col, Direction Dir) pick = options[_rng.Next(optionCount)];
                Place((pick.Row, pick.Col));
                OpenDoor(from, pick.Dir);
            }

            // ── ② 加环 ──
            // 只往「右 / 下」看，避免同一对房间算两次。没有这一步整张图是一棵树，
            // 「要不要绕」就不构成决策。
            foreach ((int Row, int Col) cell in rooms)
            {
                foreach (Direction dir in RingDirections)
                {
                    int nr = cell.Row + DRows[(int)dir];
                    int nc = cell.Col + DCols[(int)dir];
                    if (!IsInside(nr, nc)) continue;
                    if (!occupied[nr][nc]) continue;
                    if (_grid[cell.Row][cell.Col].HasDoor(dir)) continue;
                    if (_rng.NextDouble() >= LoopChance) continue;
                    OpenDoor(cell, dir);
                }
            }

            // ── ③ 定 Boss 与房间类型 ──
            (int Row, int Col) bossCell = FarthestFrom(origin, rooms);

            // 死胡同（只有一个门）挂奖励房：先宝物、再合成台。
            // 进去要原路返回，「要不要拐这一下」才是真的选择。
            List<(int Row, int Col)> deadEnds = [];
            foreach ((int Row, int Col) cell in rooms)
            {
                if (cell == origin) continue;
                if (cell == bossCell) continue;
                if (DoorCount(_grid[cell.Row][cell.Col]) != 1) continue;
                deadEnds.Add(cell);
            }
            Shuffle(deadEnds);

            // 死胡同不够两间（环加多了会这样）时，用最靠外的房间补足 ——
            // 宝物房和合成台每层必须各有一间，不能让环把它们吃掉。
            while (deadEnds.Count < 2)
            {
                (int Row, int Col) pick = (-1, -1);
                int best = -1;
                foreach ((int Row, int Col) cell in rooms)
                {
                    if (cell == origin) continue;
                    if (cell == bossCell) continue;
                    if (deadEnds.Contains(cell)) continue;
                    int score = Math.Abs(cell.Row - origin.Row) + Math.Abs(cell.Col - origin.Col);
                    if (score > best)
                    {
                        best = score;
                        pick = cell;
                    }
                }
                if (pick.Row < 0) break;   // 房间太少，补不出来
                deadEnds.Add(pick);
            }

            // 补位只影响前两个特殊房，其余死路仍可从门数判断。
            var treasureCell = deadEnds.Count > 0 ? deadEnds[0] : (-1, -1);
            var craftCell = deadEnds.Count > 1 ? deadEnds[1] : (-1, -1);
            HashSet<(int Row, int Col)> mineFights = [];
            if (_env?.Type == EnvType.Mine)
            {
                var candidates = rooms.Where(cell => cell != origin && cell != bossCell &&
                    cell != treasureCell && cell != craftCell).ToList();
                Shuffle(candidates);
                mineFights.UnionWith(candidates.Take(5));
            }

            foreach ((int Row, int Col) cell in rooms)
            {
                if (cell == origin)
                {
                    _grid[cell.Row][cell.Col] = CreateKeepingDoors(cell, new StartRoom(_env));
                    continue;
                }
                if (cell == bossCell)
                {
                    _grid[cell.Row][cell.Col] = CreateKeepingDoors(cell, new BossRoom(_env));
                    continue;
                }

                Room replacement = cell switch
                {
                    _ when cell == treasureCell => new TreasureRoom(_env),
                    _ when cell == craftCell => new CraftRoom(_env),
                    _ when _env?.Type == EnvType.Mine => mineFights.Contains(cell)
                        ? new FightRoom(_env)
                        : new EmptyRoom(_env) { HasOreVein = true },
                    _ when DoorCount(_grid[cell.Row][cell.Col]) == 1 => new EmptyRoom(_env),
                    _ => RollOrdinaryRoom(),
                };
                _grid[cell.Row][cell.Col] = CreateKeepingDoors(cell, replacement);
            }

            // ── ④ 高温房间（设计文档 §5.1）──
            // 只有环境自己声明了 HasHotRooms 才掷（目前只有熔岩瀑布），所以其它层的
            // 掷点顺序完全不受影响。放在**最后**：上面的 ReplaceRoom 会换掉房间实例，
            // 先置位会被换成新对象时丢掉。
            // 起点房不参与：玩家一睁眼就站在里面，躲都没法躲，那不叫「特殊房间」。
            // ⚠️ 必须写 `_env?.`：EnvType.None 的层根本没有环境对象（EnvironmentFactory 返回 null），
            //    直接 _env.HasHotRooms 会在「无环境」的层上抛 NullReferenceException。
            if (MagicEnabled)
            {
                // 使用独立随机流，保持其他地形的种子序列。
                Random magic = new(ToRngSeed(Seed) ^ 0x4D414749);
                var eligible = rooms.Where(c => _grid[c.Row][c.Col] is FightRoom { IsMystery: false } or EmptyRoom { IsMystery: false }
                    && !mineFights.Contains(c)).ToArray();
                magic.Shuffle(eligible);
                foreach (var cell in eligible)
                {
                    if (magic.Next(20) != 0) continue;
                    _grid[cell.Row][cell.Col] = CreateKeepingDoors(cell, new MagicRoom(_env) { IsMystery = true });
                    break;
                }
            }
            if (_env?.HasHotRooms == true)
            {
                List<(int Row, int Col)> candidates = [];
                foreach ((int Row, int Col) cell in rooms)
                {
                    if (cell == origin) continue;
                    candidates.Add(cell);
                }
                Shuffle(candidates);   // 用注入的 _rng：高温房的位置也必须由种子决定
                int hotCount = (int)Math.Round(rooms.Count * HotRoomRatio);
                hotCount = Math.Clamp(hotCount, 1, candidates.Count);
                for (int i = 0; i < hotCount; i++)
                {
                    _grid[candidates[i].Row][candidates[i].Col].IsHot = true;
                }
            }

            // ── ⑤ 辐射强度（设计文档 §5.6 + Hyberty 2026-11-22）──
            // 每间房一个「每多少秒被辐射扣 1 血」，范围 5~30，保留小数。
            //
            // 为什么用**柏林噪声**而不是每间房 `_rng.NextDouble()`：
            //   噪声是连续函数，相邻房间的采样值相近，于是整张图上会出现一片一片的
            //   「毒气带」和「安全区」，玩家能靠走位判断该往哪边绕；换成一房一摇
            //   就是满图噪点，读不出任何形状，5~30 这个区间也就失去意义了
            //   （反正每间房都得挨一下，那不如直接写死 10 秒）。
            //
            // 种子由 `seed` 和层号派生：地图不存档、读档按种子重建，
            // 所以这张「辐射场」必须能由种子完全复现 —— 不能用 Random.Shared。
            // ⚠️ 必须写 `_env?.`：EnvType.None 的层没有环境对象。
            if (_env?.Type == EnvType.RadioactiveArea)
            {
                PerlinNoise radiationField = new(RadiationNoiseSeed(Seed, Layer));

                // **两遍**：先把整张图的原始噪声值采下来、找出实际的最值，
                // 再把 [最毒, 最安全] 拉伸到 [5, 30]。
                //
                // 为什么必须拉伸：柏林噪声理论值域是 -1~1，但那要求在噪声空间里跨过
                // 足够多的周期。10×10 的图在频率 0.18 下只覆盖不到两个周期，
                // 实测原始值只落在 0.17~0.78 之间 —— 直接线性映射得到的是 9~25 秒，
                // 设计文档承诺的 5 秒毒区和 30 秒安全区永远不出现。
                // 拉伸之后**每张图必然同时有最毒的一角和最安全的一角**，
                // 这正是这条路线的玩法前提：玩家要能找到那条"安全走廊"。
                double[,] raw = new double[_rows, _cols];
                double lowest = double.MaxValue;
                double highest = double.MinValue;
                for (int r = 0; r < _rows; r++)
                {
                    for (int c = 0; c < _cols; c++)
                    {
                        double value = radiationField.Sample01(c, r, RadiationNoiseFrequency);
                        raw[r, c] = value;
                        if (value < lowest) lowest = value;
                        if (value > highest) highest = value;
                    }
                }

                for (int r = 0; r < _rows; r++)
                {
                    for (int c = 0; c < _cols; c++)
                    {
                        if (_grid[r][c] == null) continue;
                        _grid[r][c].RadiationSeconds = StretchRadiation(raw[r, c], lowest, highest);
                    }
                }
            }

            // ── ⑥ 矿脉（设计文档 §5.6：「最少 3 个房间可采 3-5 个矿物」）──
            //
            // 只在放射性区域这一层铺。挑房间的规矩：
            //   · 起点房不参与（一睁眼就能挖，等于白送）；
            //   · 已经有别的用途的房间不参与 —— Boss 房挖了也不会再来第二趟，
            //     而且宝箱房/合成房各自有明确玩法，塞矿脉会让人以为「这房就为挖矿来的」。
            //
            // 用注入的 `_rng` 洗牌：矿脉位置和高温房一样必须由种子决定，
            // 否则同一存档读两次矿会换房间。
            // ⚠️ 必须写 `_env?.`：EnvType.None 的层没有环境对象。
            if (_env?.Type == EnvType.RadioactiveArea)
            {
                List<(int Row, int Col)> candidates = [];
                foreach ((int Row, int Col) cell in rooms)
                {
                    if (cell == origin) continue;
                    RoomType type = _grid[cell.Row][cell.Col].Type;
                    if (type != RoomType.Empty && type != RoomType.Fight) continue;
                    candidates.Add(cell);
                }

                Shuffle(candidates);

                // 直接取文档给的数量（普通 3 / 困难 2），不掺比例 —— 见 MinOreVeins 的注释。
                // 仍要夹到候选数：极端情况下可挖的房（非起点、空房/战斗房）可能不够。
                int veinCount = Math.Min(MinOreVeins, candidates.Count);

                for (int i = 0; i < veinCount; i++)
                {
                    _grid[candidates[i].Row][candidates[i].Col].HasOreVein = true;
                }
            }

            // ── 局部函数 ──
            void Place((int Row, int Col) cell)
            {
                _grid[cell.Row][cell.Col] = new EmptyRoom(_env);
                occupied[cell.Row][cell.Col] = true;
                rooms.Add(cell);
            }

            // 两间相邻的房之间开门：两边各开一半，玩家一步就能走过去
            void OpenDoor((int Row, int Col) cell, Direction dir)
            {
                int nr = cell.Row + DRows[(int)dir];
                int nc = cell.Col + DCols[(int)dir];
                _grid[cell.Row][cell.Col].SetDoor(dir, true);
                _grid[nr][nc].SetDoor(Opposite(dir), true);
            }
        }

        /// <summary>
        /// 在 (row, col) 放一间房**会不会凑出 2×2 的房间块**。
        ///
        /// 检查包含这一格的 4 个 2×2 方块：只要任何一个的另外三格都已经是房间，
        /// 放下去就凑成实心方块了 —— 以撒的楼层从不出现这种形状。
        /// 这条约束同时决定了地图「条状分叉」的外观，是整层像不像以撒的关键。
        /// </summary>
        private bool WouldMake2x2(bool[][] occupied, int row, int col)
        {
            for (int dr = -1; dr <= 0; dr++)
            {
                for (int dc = -1; dc <= 0; dc++)
                {
                    int top = row + dr;
                    int left = col + dc;
                    if (top < 0 || left < 0 || top + 1 >= _rows || left + 1 >= _cols) continue;

                    int filled = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        for (int j = 0; j < 2; j++)
                        {
                            int rr = top + i;
                            int cc = left + j;
                            if (rr == row && cc == col) continue;   // 自己那一格不当邻居算
                            if (occupied[rr][cc]) filled++;
                        }
                    }
                    if (filled == 3) return true;
                }
            }
            return false;
        }

        /// <summary>新建一个房间实例，但把旧格子上的门照搬过去（换类型不能把路断掉）。</summary>
        private Room CreateKeepingDoors((int Row, int Col) cell, Room fresh)
        {
            Room old = _grid[cell.Row][cell.Col];
            foreach (Direction dir in AllDirections)
            {
                if (old.HasDoor(dir)) fresh.SetDoor(dir, true);
            }
            return fresh;
        }

        /// <summary>加环时只看「右 / 下」两个方向，防止同一对相邻房间被处理两次。</summary>
        private static readonly Direction[] RingDirections = [Direction.Right, Direction.Down];

        /// <summary>把一个格子的房间换掉，但**保留原有门**（换类型不能把路断掉）。</summary>
        private void ReplaceRoom((int Row, int Col) cell, Room replacement)
        {
            Room old = _grid[cell.Row][cell.Col];
            foreach (Direction dir in AllDirections)
            {
                if (old.HasDoor(dir)) replacement.SetDoor(dir, true);
            }
            _grid[cell.Row][cell.Col] = replacement;
        }

        /// <summary>四个方向（顺序固定，用于遍历；需要随机时另外 Shuffle）。</summary>
        private static readonly Direction[] AllDirections =
            [Direction.Up, Direction.Down, Direction.Left, Direction.Right];

        /// <summary>这间房开了几个门（死胡同 = 1）。</summary>
        private static int DoorCount(Room room)
        {
            int count = 0;
            foreach (Direction dir in AllDirections)
            {
                if (room.HasDoor(dir)) count++;
            }
            return count;
        }

        /// <summary>
        /// 从起点做 BFS，返回**离起点最远**的已放置房间（同距离取先遇到的）。
        /// 用来定 Boss 房：保证它一定在图的另一头，玩家必须深入。
        /// 走的是门（而不是格子相邻），所以「有墙」的邻格不算连通 —— 与玩家实际能走的路径一致。
        /// </summary>
        private (int Row, int Col) FarthestFrom((int Row, int Col) origin, List<(int Row, int Col)> placed)
        {
            Dictionary<(int Row, int Col), int> distance = new() { [origin] = 0 };
            Queue<(int Row, int Col)> queue = new();
            queue.Enqueue(origin);

            while (queue.Count > 0)
            {
                (int Row, int Col) current = queue.Dequeue();
                Room room = _grid[current.Row][current.Col];

                foreach (Direction dir in AllDirections)
                {
                    if (!room.HasDoor(dir)) continue;
                    int nr = current.Row + DRows[(int)dir];
                    int nc = current.Col + DCols[(int)dir];
                    if (!IsInside(nr, nc)) continue;
                    if (_grid[nr][nc].Type == RoomType.Blank) continue;

                    (int Row, int Col) next = (nr, nc);
                    if (distance.ContainsKey(next)) continue;

                    distance[next] = distance[current] + 1;
                    queue.Enqueue(next);
                }
            }

            // 取距离最大的一格。图的连通性由「生长」保证，所以所有 placed 都应当能走到；
            // 万一有走不到的房间（守卫中断导致），它不在 distance 里，这里自然会被跳过。
            //
            // ⚠️ 距离相同的格子**必须随机挑一个**，不能取「遍历先遇到的那个」：
            //    placed 的顺序只由起点和生长顺序决定，而「最远格」在开阔地图上往往有一圈，
            //    取第一个等于让 Boss 永远落在同一个方向 —— 种子变了、Boss 却没挪窝。
            //    探针 probe_boss 实测：不随机的版本在 300 次生成里 Boss 位置只有 2~3 种。
            //    用注入的 _rng 挑，同种子仍然复现，跨种子才会变。
            (int Row, int Col) farthest = origin;
            int best = -1;
            List<(int Row, int Col)> candidates = [];
            foreach ((int Row, int Col) cell in placed)
            {
                if (!distance.TryGetValue(cell, out int d)) continue;
                if (d > best)
                {
                    best = d;
                    candidates.Clear();
                    candidates.Add(cell);
                }
                else if (d == best)
                {
                    candidates.Add(cell);
                }
            }
            if (candidates.Count > 0)
            {
                farthest = candidates[_rng.Next(candidates.Count)];
            }
            return farthest;
        }


        private bool IsInside(int row, int col)
        {
            return row >= 0 && row < _rows && col >= 0 && col < _cols;
        }

        public Room[][] Grid => _grid;

        /// <summary>
        /// 每格房间在图上的**字符宽度**（含右侧那道竖墙）。
        /// 原来是 4（房间内容 3 字符，只能放下 " F "）；Hyberty要「房间大一点」曾加到 6，
        /// 但层尺寸放大到 13×13 后 6 列宽会超出行宽（13×6+1 = 79 列，地图框上限 72），
        /// 所以 2026-11-01 定为 **5**：房间内容 4 字符（"  F "），仍是正经方框而非窄缝。
        ///
        /// 宽度账：地图文本宽 = cols × 5 + 1（13×13 → 66 列，地图框上限 72 列，够用）。
        /// </summary>
        private const int RoomCellWidth = 5;

        /// <summary>
        /// 画地图。星号 `*` **按房间对象上的 <c>IsPlayerHere</c>** 画 —— 也就是说玩家必须
        /// 站在一个真实存在的房间上才会出现星号。
        ///
        /// 需要「玩家脚下没有房间也照样画星号」时用带坐标的重载
        /// <see cref="ToDisplayString(int,int)"/>（131 传送会把人扔到空地上）。
        /// </summary>
        public string ToDisplayString()
        {
            return ToDisplayString(-1, -1);
        }

        /// <summary>
        /// 画地图，并**额外**在 (<paramref name="playerRow"/>, <paramref name="playerCol"/>) 这一格打星号。
        ///
        /// 为什么要有这个重载：原先星号完全挂在 <c>Room.IsPlayerHere</c> 上，而绘制循环在
        /// 第 1 步就把「空格 / BlankRoom」整格 `continue` 掉了（那些格子压根不画），
        /// 于是玩家靠传送站到没有房间的位置时，地图上**找不到自己**（Hyberty 2026-11-22）。
        /// 现在把「玩家在哪」和「那里有没有房间」解耦：
        ///   · 有房间 → 照旧由房间自己的 IsPlayerHere 画（老路径不变）；
        ///   · 没房间 → 由这组坐标补画一个 ` * `，墙也不画（那格本来就没有墙可言）。
        /// 传 (-1, -1) 等于「不知道玩家在哪」，行为与旧版完全一致。
        /// </summary>
        public string ToDisplayString(int playerRow, int playerCol, bool revealMap = false, bool compact = false)
        {
            // ── 先裁掉空白行列 ──
            // 房间是从地图中心长出来的，只占中间一小块：13×13 的图里常常只有 8×8 有内容。
            // 不裁的话地图文本会带上大片空行空列 —— 既把地图框撑宽撑高、又可能直接顶出终端边界。
            // 裁切按**所有房间**的包围盒算（而不是「已访问的房间」）：
            //   用已访问算的话，边走地图边走大，框会一路抖着变宽变高。
            (int MinRow, int MaxRow, int MinCol, int MaxCol) box = RoomBounds();
            if (playerRow >= 0 && playerRow < _rows && playerCol >= 0 && playerCol < _cols)
                box = (Math.Min(box.MinRow, playerRow), Math.Max(box.MaxRow, playerRow),
                    Math.Min(box.MinCol, playerCol), Math.Max(box.MaxCol, playerCol));
            int rowOffset = box.MinRow;
            int colOffset = box.MinCol;
            int rows = box.MaxRow - box.MinRow + 1;
            int cols = box.MaxCol - box.MinCol + 1;

            // 可见性只属于本次绘制，紧凑地图无需创建完整版画布。
            bool[,] visible = new bool[_rows, _cols];
            // 调试模式：**全图可见**（去掉迷雾）。
            // 只影响"这一次绘制"，**不改 IsVisited** —— 那是进度，会被存档采集，
            // 改了等于用调试模式永久探索了整层（而且关掉调试后迷雾再也回不来）。
            bool reveal = DebugState.Enabled || revealMap;

            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    // 只画**真正的房间**：空白格（BlankRoom）不画 —— 空盒子和「 . 」只会把地图糊成网格，
                    // 真正要看的「哪些格子有房间、房间怎么连」反而看不清。
                    if (_grid[r][c] == null || _grid[r][c].Type == RoomType.Blank) continue;
                    if (!reveal && !_grid[r][c].IsVisited) continue;

                    // 标记自身
                    MarkVisible(visible, r, c);
                    // 只沿「有门」的正交方向可见：不隔墙看、也不穿对角看。
                    // 原实现标记整个 3x3 区域，导致实体墙另一侧和对角房间都会显示为 ?。
                    Room room = _grid[r][c];
                    if (room.HasDoor(Direction.Up)) MarkVisible(visible, r - 1, c);
                    if (room.HasDoor(Direction.Down)) MarkVisible(visible, r + 1, c);
                    if (room.HasDoor(Direction.Left)) MarkVisible(visible, r, c - 1);
                    if (room.HasDoor(Direction.Right)) MarkVisible(visible, r, c + 1);
                }
            }

            if (compact)
            {
                // 每格三个字符：房型、四向连通图形、间隔。保留房间及门的拓扑，纵向只占一行。
                const string doorGlyphs = "·╵╷│╴┘┐┤╶└┌├─┴┬┼";
                StringBuilder compactMap = new(rows * (cols * 3 + 1));
                for (int r = box.MinRow; r <= box.MaxRow; r++)
                {
                    for (int c = box.MinCol; c <= box.MaxCol; c++)
                    {
                        Room room = _grid[r][c];
                        bool isPlayer = r == playerRow && c == playerCol;
                        if (!isPlayer && (!visible[r, c] || room == null || room.Type == RoomType.Blank))
                        {
                            compactMap.Append("   ");
                            continue;
                        }
                        int doors = 0;
                        if (room != null)
                        {
                            if (room.HasDoor(Direction.Up)) doors |= 1;
                            if (room.HasDoor(Direction.Down)) doors |= 2;
                            if (room.HasDoor(Direction.Left)) doors |= 4;
                            if (room.HasDoor(Direction.Right)) doors |= 8;
                        }
                        compactMap.Append(isPlayer ? '*' : room.IsHidden ? '?' : GetRoomTypeLabel(room.Type)[1]);
                        compactMap.Append(doorGlyphs[doors]).Append(' ');
                    }
                    compactMap.Append('\n');
                }
                return compactMap.ToString();
            }

            // 每行末尾预留一个换行符，整张地图只生成一次字符串。
            int displayRows = rows * 2 + 1;
            int displayCols = cols * RoomCellWidth + 1;
            int stride = displayCols + 1;
            int length = checked(displayRows * stride);
            Span<char> display = length <= 2048 ? stackalloc char[length] : new char[length];
            display.Fill(' ');
            for (int end = stride - 1; end < length; end += stride) display[end] = '\n';

            // 2. 设置可见房间的中心标签
            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    if (!visible[r, c] || _grid[r][c] == null) continue;
                    int centerRow = 2 * (r - rowOffset) + 1;
                    int centerCol = RoomCellWidth * (c - colOffset) + 2;
                    if (!InDisplay(centerRow, centerCol)) continue;
                    // 能画出来 = 已经探索过，或者与已探索的房间**隔着门相邻**。
                    // Hyberty裁定（2026-11-01）：相邻房间**不要迷雾**，直接显示真实类型，不再显示「?」。
                    // 也就是说「走到哪、隔壁是什么房间」一眼就能看清，探索只剩「往哪边走」这一层决策。
                    string label;
                    if (_grid[r][c].IsVisited && _grid[r][c].IsPlayerHere)
                    {
                        label = " * ";
                    }
                    else
                    {
                        label = _grid[r][c].IsHidden ? " ? " : GetRoomTypeLabel(_grid[r][c].Type);
                    }

                    display[centerRow * stride + centerCol - 1] = label[0];
                    display[centerRow * stride + centerCol] = label[1];
                    display[centerRow * stride + centerCol + 1] = label[2];
                }
            }

            // 3. 设置水平墙（上下墙）
            for (int r = 0; r <= _rows; r++)
            {
                int wallRow = 2 * (r - rowOffset);
                for (int c = 0; c < _cols; c++)
                {
                    int wallCol = RoomCellWidth * (c - colOffset) + 1;
                    bool topVisible = (r > 0) && visible[r - 1, c];
                    bool bottomVisible = (r < _rows) && visible[r, c];
                    if (!topVisible && !bottomVisible) continue;
                    if (wallRow < 0 || wallRow >= displayRows) continue;

                    bool hasDoor = false;
                    if (topVisible) hasDoor |= _grid[r - 1][c].HasDoor(Direction.Down);
                    if (bottomVisible) hasDoor |= _grid[r][c].HasDoor(Direction.Up);

                    // 横墙占 `RoomCellWidth - 1` 个字符（右端那一格留给竖墙）。
                    // 有门时**只挖中间一段**（两边仍留 '-'），画出来是「+-  -+」这种窄门洞。
                    // 为什么不能整面墙都留空：相邻两间房的墙被整段抹掉后，几间房会连成一条长条，
                    // 看起来像一整块区域而不是「一间间房 + 一道门」。
                    for (int k = 0; k < RoomCellWidth - 1; k++)
                    {
                        int col = wallCol + k;
                        if (col < 0 || col >= displayCols) continue;
                        bool isDoorGap = hasDoor && k > 0 && k < RoomCellWidth - 2;
                        display[wallRow * stride + col] = isDoorGap ? ' ' : '-';
                    }
                    // 两个墙角：左边在 wallCol-1，右边**正好是 wallCol + RoomCellWidth - 1**
                    // （也就是那道竖墙所在的列）。原先写成 +RoomCellWidth 会多推一格，
                    // 在窄格子(4)时刚好落在下一个横墙的起点、看不出来；格子加宽(6)之后就多出一个「++」。
                    SetCross(display, stride, wallRow, wallCol - 1);
                    SetCross(display, stride, wallRow, wallCol + RoomCellWidth - 1);
                }
            }

            // 4. 设置垂直墙（左右墙）
            for (int r = 0; r < _rows; r++)
            {
                int roomRow = 2 * (r - rowOffset) + 1;
                if (roomRow < 0 || roomRow >= displayRows) continue;
                for (int c = 0; c <= _cols; c++)
                {
                    int wallCol = RoomCellWidth * (c - colOffset);
                    bool leftVisible = (c > 0) && visible[r, c - 1];
                    bool rightVisible = (c < _cols) && visible[r, c];
                    if (!leftVisible && !rightVisible) continue;
                    if (wallCol < 0 || wallCol >= displayCols) continue;

                    bool hasDoor = false;
                    if (leftVisible) hasDoor |= _grid[r][c - 1].HasDoor(Direction.Right);
                    if (rightVisible) hasDoor |= _grid[r][c].HasDoor(Direction.Left);

                    display[roomRow * stride + wallCol] = hasDoor ? ' ' : '|';
                }
            }

            // 5. 设置四个角的交叉点（有相邻可见房间才出现）
            for (int r = 0; r <= _rows; r++)
            {
                int crossRow = 2 * (r - rowOffset);
                if (crossRow < 0 || crossRow >= displayRows) continue;
                for (int c = 0; c <= _cols; c++)
                {
                    int crossCol = RoomCellWidth * (c - colOffset);
                    if (crossCol < 0 || crossCol >= displayCols) continue;
                    bool upLeft = (r > 0 && c > 0) && visible[r - 1, c - 1];
                    bool upRight = (r > 0 && c < _cols) && visible[r - 1, c];
                    bool downLeft = (r < _rows && c > 0) && visible[r, c - 1];
                    bool downRight = (r < _rows && c < _cols) && visible[r, c];

                    if (upLeft || upRight || downLeft || downRight)
                    {
                        display[crossRow * stride + crossCol] = '+';
                    }
                }
            }

            // 5.5 玩家坐标补画星号（见方法注释）：玩家脚下没有房间时要在这里兜底。
            // 只在「那一格确实没有可画的房间」时动手 —— 有房间的格子已经由第 2 步按 IsPlayerHere 画好了，
            // 这里再覆盖一次虽然结果一样，但会盖掉别人加在标签上的东西，没必要。
            bool playerRoomMissing =
                playerRow >= 0 && playerCol >= 0 &&
                playerRow < _rows && playerCol < _cols &&
                (_grid[playerRow][playerCol] == null || _grid[playerRow][playerCol].Type == RoomType.Blank);
            if (playerRoomMissing)
            {
                int pr = 2 * (playerRow - rowOffset) + 1;
                int pc = RoomCellWidth * (playerCol - colOffset) + 2;
                if (InDisplay(pr, pc - 1) && InDisplay(pr, pc + 1))
                {
                    display[pr * stride + pc - 1] = ' ';
                    display[pr * stride + pc] = '*';
                    display[pr * stride + pc + 1] = ' ';
                }
            }

            return new string(display);

            // 局部函数：坐标是否落在裁切后的画布内
            bool InDisplay(int rr, int cc) => rr >= 0 && rr < displayRows && cc >= 0 && cc < displayCols;
        }

        /// <summary>
        /// 所有**真房间**（不含 BlankRoom）的包围盒。地图是从中心长出来的，
        /// 外围一圈常常全是空格 —— 绘制前按这个盒子裁掉空白行列，地图文本才不会虚胖。
        /// 一张空图（没有任何房间）时退回整幅地图，避免返回一个空盒子。
        /// </summary>
        private (int MinRow, int MaxRow, int MinCol, int MaxCol) RoomBounds()
        {
            int minRow = _rows, maxRow = -1, minCol = _cols, maxCol = -1;
            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    if (_grid[r][c] == null) continue;
                    if (_grid[r][c].Type == RoomType.Blank) continue;
                    if (r < minRow) minRow = r;
                    if (r > maxRow) maxRow = r;
                    if (c < minCol) minCol = c;
                    if (c > maxCol) maxCol = c;
                }
            }
            if (maxRow < 0) return (0, _rows - 1, 0, _cols - 1);
            return (minRow, maxRow, minCol, maxCol);
        }

        // 辅助方法：安全地标记 visible 数组
        private static void MarkVisible(bool[,] visible, int r, int c)
        {
            if ((uint)r < visible.GetLength(0) && (uint)c < visible.GetLength(1))
                visible[r, c] = true;
        }

        // 房间类型 → 三字符显示标签（DebugMap 与探索地图共用，避免重复）
        private static string GetRoomTypeLabel(RoomType type)
        {
            return type switch
            {
                RoomType.Start => " S ",
                RoomType.Boss => " B ",
                RoomType.Fight => " F ",
                RoomType.Empty => " E ",
                RoomType.Craft => " C ",
                RoomType.Magic => " M ",
                RoomType.Blank => " . ",
                RoomType.Treasure => " T ",
                _ => " ? ",
            };
        }

        // 辅助方法：设置交叉点为 '+'（如果当前位置是空格）
        private static void SetCross(Span<char> display, int stride, int row, int col)
        {
            if ((uint)row >= display.Length / stride || (uint)col >= stride - 1) return;
            int index = row * stride + col;
            if (display[index] == ' ') display[index] = '+';
        }

        // 反向方向映射：用于打通对面房间的门
        private static Direction Opposite(Direction d) => d switch
        {
            Direction.Up => Direction.Down,
            Direction.Down => Direction.Up,
            Direction.Left => Direction.Right,
            _ => Direction.Left,
        };

        // 辅助方法：C# 没有 Collections.shuffle，用 Fisher-Yates 手写等价实现
        // ⚠️ 必须是**实例**方法：它要用本局的 `_rng`。写成 static 就够不到种子，
        //    整个「种子 → 地形」的复现性就断了（这条编译器帮不了你，只有运行期才发现）。
        private void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        /// 由「本局种子 + 层号」派生出辐射噪声的种子。
        ///
        /// 为什么要掺层号：同一局里每层都要换一张辐射场，否则第 2 层和第 10 层
        /// 会长成一模一样的毒气带（同一个种子 → 同一张噪声图），玩家一眼看穿。
        /// 为什么不用 `Random.Shared`：地图不存档、读档按种子重建，
        /// 辐射场必须能**完全复现**，否则读一次档毒气带就挪位。
        /// </summary>
        private static long RadiationNoiseSeed(long seed, int layer)
        {
            unchecked
            {
                // 两个大质数分别搅动种子和层号，再异或；具体常数不影响正确性，
                // 只影响"不同层看起来是否足够不一样"。
                return (seed * 1000003L) ^ (layer * 7919L);
            }
        }

        /// <summary>
        /// 把整张图上的原始噪声值 <paramref name="raw"/>（0~1 之间的相对高低）
        /// 按本图实际的最值 <paramref name="lowest"/>~<paramref name="highest"/>
        /// 拉伸到 5~30 秒，保留 1 位小数。
        ///
        /// 用本图的最值而不是噪声的理论值域 ±1，理由见调用处那段注释
        /// （10×10 的小图上理论极值取不到，不拉伸就永远出不了 5 秒和 30 秒）。
        /// </summary>
        private static double StretchRadiation(double raw, double lowest, double highest)
        {
            double span = highest - lowest;

            // 整张图一个噪声值（理论上会发生在极小图 / 极低频率上）：
            // 没有"相对高低"可依，取区间中点，别除以 0。
            double t = span > 1e-9 ? (raw - lowest) / span : 0.5;

            double seconds = RadiationMinSeconds + t * (RadiationMaxSeconds - RadiationMinSeconds);
            return Math.Round(seconds, 1);
        }
    }
}
