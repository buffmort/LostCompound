// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.UI
{
    /// <summary>
    /// 控制台左右分栏布局（带边框 + 独立输入框）。
    ///
    ///   左列（窄）                      右列（地图，宽而方）
    ///   ┌─ 敌人 ──────────┐            ┌─ 地图 ──────────────────┐
    ///   │ [0] 僵尸(30.0)   │            │ +---+---+---+---+---+    │
    ///   │ [1] 岩浆怪(30.0) │            │ | S | F | E |   |   |    │
    ///   │ [2] （空）       │            │ +---+---+---+---+---+    │
    ///   └─────────────────┘            │ ...                      │
    ///   ┌─ 日志 ──────────┐            └──────────────────────────┘
    ///   │ ...（滚动）      │            ┌─ 状态 ──────────────────┐
    ///   │ ...              │            │ 当前房间:Start           │
    ///   └─────────────────┘            │ 血量:.... 防御:.... 护盾: |
    ///   ┌─ 输入 ──────────┐            │ 力量:....                │
    ///   │ > _              │            │ 熔岩瀑布水量：200/200    │
    ///   └─────────────────┘            │ （DescribeStatus 另有行  │
    ///                                  │   时会顶掉上面某一行）   │
    ///                                  └──────────────────────────┘
    ///                                  ┌─ Buff ──────────────────┐
    ///                                  │ 流血: 每回合7伤害 · 剩余2回合 │
    ///                                  │ （空）                   │
    ///                                  └──────────────────────────┘
    ///
    /// 状态框是 <see cref="StatusRows"/>（4）行，上面的示意图就是它的实际高度 ——
    /// 注意它**并不**只有「当前房间 + 环境」两行：战斗时玩家自己的血量/防御/护盾/力量
    /// 会插在房间行之后（见 Player.RefreshStatus），超出的行会被 DrawBox 丢掉。
    ///
    /// 为什么左右分栏？地图是宽而方的（10×10 地图 = 41 列 × 21 行），
    /// 状态/日志/输入本来就窄。上下堆叠时地图会吃掉纵向空间，日志被压到个位数；
    /// 分栏之后，左列整列高度都归日志，日志能多好几倍。
    ///
    /// 为什么敌人框在左列顶部？
    ///   「敌人」和「状态」原先都在左列顶部，只能有一个占着。敌人列表是战斗时每次决策
    ///   都要看的信息，而且 Attack / SelectTarget / OpenItems 的提示都写着「选择编号」——
    ///   编号必须一直挂在眼前。所以把敌人框固定钉在左列顶部（默认 3 行、遇敌后按实际
    ///   怪物数在 1~7 行之间自适应），状态框挪到地图框下方：状态只在「进新房间 / 受伤」时变，
    ///   不需要头部位置。
    ///
    /// 光标定位用 ANSI 转义序列（\u001b[行;列H），而不是 Console.SetCursorPosition。
    /// 原因：ANSI 在「输出被重定向」时只是失效，不会抛异常；SetCursorPosition 会直接抛 IOException。
    ///
    /// 注意：所有画屏幕的操作都必须走 <see cref="_raw"/>（重定向之前的真实输出），
    /// 否则会写回自己的重定向器，造成无限递归。
    /// </summary>
    public sealed class ConsoleScreen
    {
        private readonly TextWriter _raw;          // 真实输出，必须在 SetOut 之前抓住
        private readonly LogRegionWriter _writer;

        /// <summary>是否正接管着 Console.Out（Install / Uninstall 的幂等标记）。</summary>
        private bool _installed;

        /// <summary>
        /// 日志内容：**只留最近 LogRows 行**（翻页功能已删除，Hyberty 2026-11-20）。
        /// </summary>
        private readonly List<string> _log = [];

        private string _lastMap;                   // 上次画过的地图文本（跳过无变化的重绘）
        private string _lastStatus;                // 上次画过的状态文本
        private string _lastEnemies = "";          // 上次画过的敌人文本
        private string _lastBuffs = "";            // 上次画过的 Buff 文本
        private bool?[] _lastBuffDebuffs = [];
        private string _infoTitle = "信息";
        private string _lastInfo = "";             // 上次画过的信息框文本

        // ---- 实时刷新（后台重绘线程）----
        //
        // 为什么需要它：TUI 卡在 Console.ReadLine 上时**主线程画不了屏**，
        // 于是「放射性区域后台掉血」这类不依赖玩家操作的变化要等到下一次按键才看得到
        // （Hyberty 反馈：「必须进行操作才能打印扣血」）。
        //
        // 做法跟 NetHack 一个路子：另开一条后台线程，每 LiveIntervalMs 比对一次，
        // 「有区别才改区别的地方」—— 具体比对由 DrawStatus / DrawBuffs / DrawEnemies 自己做
        // （它们本来就「内容没变就 return」），这里只负责「按时把它们叫起来」。
        //
        // 三条纪律：
        //   ① 只在**没被重定向**的控制台上跑（重定向时后台画屏没有意义，还会污染日志）；
        //   ② 所有写屏幕的动作都过 _writeGate，避免和主线程的日志/输入框写入交错成花屏；
        //   ③ 画之前存光标、画完还原 —— 玩家可能正在输入，光标不能跳走。
        private Action _liveRepaint;
        private Thread _liveThread;
        private volatile bool _liveRunning;
        private const int LiveIntervalMs = 120;
        private readonly object _writeGate = new();

        /// <summary>输入框里提示文字前面的前缀。</summary>
        private const string PromptPrefix = "> ";

        // ---- 尺寸 ----
        /// <summary>地图区内容行数。</summary>
        public int MapRows { get; }
        /// <summary>
        /// 状态区内容行数。环境信息已移到独立信息栏，腾出两行给地图图例。
        /// </summary>
        public const int StatusRows = 4;
        private const int MapLegendRows = 2;
        /// <summary>日志区内容行数。两列分完剩下的纵向空间全归它，所以可写。</summary>
        public int LogRows { get; private set; }

        /// <summary>
        /// 敌人框的**默认**内容行数（进游戏时、还没遇到敌人前）。
        /// 遇到敌人后由 <see cref="SetEnemyRows"/> 按实际怪物数调整（1~<see cref="MaxEnemyRows"/>）。
        /// </summary>
        public const int DefaultEnemyRows = 3;

        /// <summary>
        /// 敌人框能长到的最大内容行数（Hyberty要求：自适应、封顶 7）。
        /// 与 <see cref="Rooms.MobSpawner.MaxMonsters"/> 是同一个数字的两端：生成侧封顶 7 只，
        /// 显示侧封顶 7 行；两者必须一起改，否则会生成第 8 只、框里却只画 7 行（静默丢一行）。
        /// </summary>
        public const int MaxEnemyRows = 7;

        /// <summary>日志区至少保留的行数。敌人框再长也不能把日志压到 0 行（见 <see cref="SetEnemyRows"/>）。</summary>
        public const int MinimumLogRows = 1;

        /// <summary>
        /// 敌人框的内容行数（**可变**，1~<see cref="MaxEnemyRows"/>）。
        /// 由 <see cref="SetEnemyRows"/> 按「本场实际怪物数」设置；0 只时缩到 1 行。
        /// </summary>
        public int EnemyRows { get; private set; } = DefaultEnemyRows;
        /// <summary>
        /// Buff 框的内容行数。固定 **4** 行（原先 2 行，2026-10-31 按Hyberty裁定加高）。
        ///
        /// 为什么改成 4：那条「够放当前全部 buff 种类（现在只有流血一种）」的理由早就过时了 ——
        /// 现在有 7 种 buff，洞潜僵尸一场就能给你叠 3~4 个（减压病 / 碱中毒 / 搅乱泥沙 / 缺氧），
        /// 2 行意味着第 3 个起**不显示但照样生效**（静默截断，玩家会以为没中招）。
        ///
        /// 代价（要知道）：右列总高 +2，地图框能分到的行数再少 2。
        /// </summary>
        public const int BuffRows = 4;
        /// <summary>地图框外框宽度（含左右竖线）。会随地图内容宽度只涨不缩。</summary>
        public int MapWidth { get; private set; }
        /// <summary>左列各框外框宽度（含左右竖线）。随地图宽度反向变化。</summary>
        public int LeftWidth { get; private set; }

        /// <summary>终端宽度。重排时要用它重新分配左右列。</summary>
        private readonly int _terminalWidth;

        /// <summary>是否已经按「实际地图内容宽度」定过一次尺寸（首次绘制时允许收缩）。</summary>
        private bool _mapWidthReady;

        /// <summary>
        /// 地图区最少保留的内容宽度（列）。41 列 ≈ 10 格地图（每格 4 字符 + 边框）。
        ///
        /// 为什么取整张地图的宽度而不是"够看几格就行"：
        ///   状态框和 Buff 框的宽度**绑在地图框上**（都在右列、用同一个 MapWidth），
        ///   而地图框会随探索进度只涨不缩。如果最小值太小，迷雾下只探索了左上角时
        ///   地图框会很窄 → 状态框跟着窄 → 「熔岩瀑布水量：191/200」这类描述被截断。
        ///   取满宽度后，状态栏从第一屏起就够用，不必等探索开。
        /// 代价：早期地图框右侧会留一段空白（迷雾未探索的区域本来也没内容）。
        /// </summary>
        private const int MinimumMapContentWidth = 41;

        /// <summary>终端高度，用于保证重排后总高依然放得下。</summary>
        private readonly int _terminalHeight;

        // ---- 位置（1-based）----
        private const int LeftBoxLeft = 1;
        private int MapBoxLeft => LeftBoxLeft + LeftWidth + 1;   // 中间留 1 列空隙

        /// <summary>
        /// **信息框**内容行数（Hyberty 2026-11-08 要求「加个框分流日志」）：
        /// 专门放「获得物品 / 装备变化 / 中了 debuff」这类**状态变化**，
        /// 战斗叙事（谁打谁、伤害多少）仍然留在日志框。
        ///
        /// 为什么把它放在日志**下方**、而不是右列：右列已经被地图 + 状态 + Buff 占满，
        /// 再塞一个框就只能压地图；而左列日志本来就在无限长、天生适合与日志共享纵向空间。
        /// 代价：LogRows 少 InfoRows 行 —— 所以日志必须能翻页（见 ScrollLog）。
        /// </summary>
        public const int InfoRows = 3;

        /// <summary>
        /// 左列的固定开销（不含 EnemyRows / LogRows / InfoRows）：
        /// 敌人框上下边框 2 + 日志框上下边框 2 + 信息框上下边框 2 + 输入框 3 = 9。
        /// 左列总高 = EnemyRows + LogRows + InfoRows + 本常量。
        /// </summary>
        private const int LeftColumnFixedHeight = 2 + 2 + 2 + 3;

        // 左列：敌人（EnemyRows 行）→ 日志 → 信息 → 输入
        private int EnemyBoxTop => 1;
        private int LogBoxTop => EnemyBoxTop + EnemyRows + 2;
        private int InfoBoxTop => LogBoxTop + LogRows + 2;
        private int InputBoxTop => InfoBoxTop + InfoRows + 2;

        // 右列：地图 → 状态 → Buff
        private const int MapBoxTop = 1;
        private int StatusBoxTop => MapBoxTop + MapRows + MapLegendRows + 2;
        /// <summary>Buff 框顶部行号：状态框正下方（中间不加空隙，两框紧贴成一组）。</summary>
        private int BuffBoxTop => StatusBoxTop + StatusRows + 2;

        /// <summary>
        /// 整个布局占用的总行数（= 最下面那条边框所在的行号，用于判断/恢复光标位置）。
        /// 左右两列各自占满纵向空间，所以取两者的最大值 —— 少算了矮的那列没关系，
        /// 但绝不能少算高的那列，否则 Uninstall 后光标会停在框中间。
        ///
        /// 两列各自的「最后一行」：
        ///   左列 = 输入框顶行 + 2（顶边框 + 1 行内容 + 底边框）
        ///   右列 = Buff 框顶行 + BuffRows + 1（顶边框 + 内容 + 底边框）
        /// ⚠️ 右列原先写的是 `+ BuffRows + 2`，比实际多算 1 行 —— 框本身并没有多占那一行，
        /// 只是 Uninstall 的光标会多下移一行。自适应敌人框上线后这个数要用于核对
        /// 「是否超过终端高度」，所以按真实底边框改准。
        /// </summary>
        public int TotalRows => Math.Max(InputBoxTop + 2, BuffBoxTop + BuffRows + 1);

        /// <summary>竖线之后、内容之前的边距（"│ " 两格）。</summary>
        private const int ContentOffset = 2;

        /// <summary>
        /// 游戏用构造：终端尺寸从控制台读取；读不到时用 100×40 兜底
        /// （输出被重定向 / 没有真实控制台时 <see cref="Console.WindowWidth"/> 会抛异常）。
        /// </summary>
        public ConsoleScreen(int mapRows, int mapColumns)
            : this(mapRows, mapColumns, ReadWindowWidth(), ReadWindowHeight())
        {
        }

        /// <summary>
        /// 显式指定终端尺寸的构造：**给布局验证 / 渲染测试用**
        /// （RenderScreen.ps1 无法控制子进程的 Console.WindowHeight，需要能模拟 15 / 20 行矮屏）。
        /// 游戏代码不要用它 —— 用上面那个无尺寸版本。
        /// </summary>
        public ConsoleScreen(int mapRows, int mapColumns, int terminalWidth, int terminalHeight)
        {
            // ★ 必须用 LogRegionWriter.RealOut，不能直接 Console.Out。
            //   构造这一刻 Console.Out 可能**已被别的界面接管**（嵌套界面 / 从地图里开调试战斗），
            //   那样 _raw 会指向旧的 LogRegionWriter：所有光标定位码都会被当成日志内容画进框里，
            //   终端一执行就花屏（Hyberty 2026-11-21 报的那串 `[36;5H` 就是它）。
            _writer = new LogRegionWriter(this);
            _raw = LogRegionWriter.RealOut ?? Console.Out;

            _terminalWidth = terminalWidth;

            // ---- 横向分配 ----
            // 地图框要放得下地图（内容宽 + 左右边距 + 两条竖线）
            int wantedMapWidth = mapColumns + 2 * ContentOffset + 2;
            // 左列给个合适的固定宽度：要装得下「熔岩瀑布水量：191/200」这类状态行
            int wantedLeftWidth = 60;

            int budget = terminalWidth - 1;                       // 留最右一列不写，避免自动换行
            if (wantedMapWidth + 1 + wantedLeftWidth > budget)
            {
                // 太窄：先压左列（日志会被截断），还不够再压地图
                int excess = wantedMapWidth + 1 + wantedLeftWidth - budget;
                int takeFromLeft = Math.Min(excess, Math.Max(0, wantedLeftWidth - 26));
                wantedLeftWidth -= takeFromLeft;
                excess -= takeFromLeft;
                wantedMapWidth = Math.Max(20, wantedMapWidth - excess);
            }

            MapWidth = wantedMapWidth;
            LeftWidth = wantedLeftWidth;

            // ---- 纵向分配 ----
            // 两列各自的总高（含边框）：
            //   左列 = 敌人框(EnemyRows + 2) + 日志框(LogRows + 2) + 信息框(InfoRows + 2) + 输入框(3)
            //        = EnemyRows + LogRows + InfoRows + 9
            //   右列 = 地图框(MapRows + MapLegendRows + 2) + 状态框(StatusRows + 2) + Buff框(BuffRows + 2)
            //        = MapRows + MapLegendRows + StatusRows + BuffRows + 6
            // 两者取最大不能超过终端高度，否则会触发终端滚动、绝对定位全废（见 CONVENTIONS 2.6）。
            _terminalHeight = terminalHeight;

            // 右列超高时优先压缩地图（日志比地图多显示一行 ≠ 少看一格地图，地图压到 5 行就够辨认方向）
            // 反推：MapRows ≤ terminalHeight - MapLegendRows - StatusRows - BuffRows - 6
            int maxMapRows = terminalHeight - StatusRows - BuffRows - MapLegendRows - 6;
            MapRows = Math.Clamp(mapRows, 5, Math.Max(5, maxMapRows));

            // 左列超高时压缩日志：已知「左列总高 = EnemyRows + LogRows + InfoRows + 9」，
            // 令其 ≤ terminalHeight 即得 LogRows ≤ terminalHeight - 9 - InfoRows - EnemyRows。
            // 先反过来夹 EnemyRows：日志至少留 MinimumLogRows 行。
            // 这一步是新增的（EnemyRows 以前是 const 3，不需要夹）：
            // 终端太矮时必须先把敌人框夹到放得下的高度，否则 7 行敌人框会把日志压成 0 行、
            // 甚至把输入框顶出终端（CONVENTIONS 2.6：顶到最底行会触发滚动，绝对定位全废）。
            int maxEnemyRowsFit = terminalHeight - LeftColumnFixedHeight - MinimumLogRows - InfoRows;
            EnemyRows = Math.Clamp(EnemyRows, 1, Math.Max(1, Math.Min(MaxEnemyRows, maxEnemyRowsFit)));

            // ⚠️ 必须同时减去 InfoRows：左列总高 = EnemyRows + LogRows + InfoRows + LeftColumnFixedHeight。
            //    漏掉它会让左列比终端高（探针 probe_layout_info 抓到：40 行终端算出 43 行）——
            //    而左列一旦超屏就会触发终端滚动，绝对定位全废（CONVENTIONS 2.6）。
            int logRowsFit = terminalHeight - LeftColumnFixedHeight - EnemyRows - InfoRows;
            LogRows = Math.Max(MinimumLogRows, logRowsFit);

            // 极端矮屏兜底：两列各有绕不开的硬下限 ——
            //   左列 ≥ 敌人框(1+2) + 日志框(1+2) + 输入框(3) = 9 行
            //   右列 ≥ 地图框(3+2) + 状态框(4+2) + Buff框(2+2) = 13 行
            // 终端矮于这些值时，任何排布都不可能完全放下；这里仍只压地图
            // （Buff 框是常驻框，压它等于把功能压没了）。
            // 左列已经由上面的 maxEnemyRowsFit / MinimumLogRows 夹到最小 9 行，
            // **不能**再用「压地图」来补左列的差 —— 地图在右列，改它不会让左列变矮。
            int overRight = (MapRows + MapLegendRows + StatusRows + BuffRows + 6) - terminalHeight;
            if (overRight > 0)
            {
                MapRows = Math.Max(3, MapRows - overRight);
            }
        }

        /// <summary>读终端宽度；输出被重定向 / 没有控制台句柄时返回兜底值 100。</summary>
        private static int ReadWindowWidth()
        {
            try { return Console.WindowWidth; } catch { return 100; }
        }

        /// <summary>读终端高度；输出被重定向 / 没有控制台句柄时返回兜底值 40。</summary>
        private static int ReadWindowHeight()
        {
            try { return Console.WindowHeight; } catch { return 40; }
        }

        /// <summary>
        /// 接管 Console.Out，清屏并画出四个固定框的边框。
        /// 敌人框与状态框的内容每回合都会变，但边框一次画好即可（内容由 DrawEnemies / DrawStatus 填）。
        /// </summary>
        public void Install()
        {
            // 幂等：装着的时候再装一次等于什么都没做。
            // 重复 Install 会让 Console.Out 层层套着自己的重定向器，
            // 每层都往日志里塞一份光标码 —— 比花屏更难查的「日志自己变长」。
            if (TerminalPlay.Enabled || Console.Out == _writer) return;
            _installed = true;

            _raw.Write("\u001b[2J");
            Console.SetOut(_writer);

            // 日志框与输入框的边框只画一次（内容会变，边框不动）。
            DrawBoxTop(LogBoxTop, LeftBoxLeft, LeftWidth, "日志");
            DrawBoxBottom(LogBoxTop + LogRows + 1, LeftBoxLeft, LeftWidth);

            // 信息框：专放「获得物品 / 装备变化 / 中了 debuff」这类状态变化。
            DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, InfoRows, SplitLines(_lastInfo ?? ""));

            DrawBoxTop(InputBoxTop, LeftBoxLeft, LeftWidth, "输入");
            DrawBoxBottom(InputBoxTop + 2, LeftBoxLeft, LeftWidth);
            DrawBoxContent(InputBoxTop + 1, LeftBoxLeft, LeftWidth, "");

            // 敌人框（左列顶部）：内容行数可变（默认 3 行，遇敌后由 SetEnemyRows 调整）
            DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(""));

            // 状态框（右列、地图下方）：宽度跟着 MapWidth 走，所以必须等地图宽度定下来后再画。
            // 首次绘制时 DrawMap 可能还会调整 MapWidth 并整屏重排，那时会连同状态框一起重画。
            DrawBox(StatusBoxTop, MapBoxLeft, MapWidth, "状态", StatusRows, SplitLines(_lastStatus ?? ""));

            // Buff 框（右列、状态框正下方）：与状态框同理，宽度绑在 MapWidth 上，位置绑在 MapRows 上。
            DrawBox(BuffBoxTop, MapBoxLeft, MapWidth, "Buff", BuffRows, SplitLines(_lastBuffs ?? ""));
        }

        /// <summary>把 Console.Out 还给真实输出（离开地图时调用）。</summary>
        public void Uninstall()
        {
            // 幂等：本来就没接管，直接返回，否则会把**别人**装的重定向器摘掉。
            if (!_installed && Console.Out != _writer) return;
            _installed = false;

            // 把光标移到整个布局下方，否则退出地图后主菜单的输出会盖在框上面
            _raw.Write($"\u001b[{TotalRows + 1};1H");
            Console.SetOut(_raw);

            // 离开这个界面就停掉后台重绘 —— 否则它会继续往已经被主菜单占用的屏幕上画
            StopLiveRefresh();
        }

        /// <summary>
        /// 启动后台重绘线程：每 <see cref="LiveIntervalMs"/> 毫秒调一次 <paramref name="repaint"/>。
        ///
        /// `repaint` 干的事就是「把可能变化的那几块重新算一遍、画一遍」，
        /// 交给 <see cref="DrawStatus"/> / <see cref="DrawBuffs"/> / <see cref="DrawEnemies"/>
        /// 自己判断有没有变化（内容相同直接 return），所以重复调用是廉价的。
        ///
        /// 幂等：已经跑着就只换回调，不会开第二条线程。
        /// </summary>
        public void StartLiveRefresh(Action repaint)
        {
            _liveRepaint = repaint;

            // 输出被重定向（> file / 管道）时不要跑：那种场合没有「屏幕」，画了也没人看，
            // 反而会让日志文件里混进一堆光标转义序列。
            if (TerminalPlay.Enabled || Console.IsOutputRedirected) return;
            if (_liveRunning) return;

            _liveRunning = true;
            _liveThread = new Thread(LiveLoop)
            {
                IsBackground = true,          // 主线程退出时不要拖着进程不放
                Name = "screen-live",
            };
            _liveThread.Start();
        }

        /// <summary>停掉后台重绘线程（离开界面时调用；重复调用安全）。</summary>
        public void StopLiveRefresh()
        {
            _liveRunning = false;
            _liveRepaint = null;
            if (_liveThread != null && _liveThread != Thread.CurrentThread)
                _liveThread.Join();
        }

        /// <summary>
        /// 后台循环。**只管「按时叫醒重绘」**，不碰任何游戏状态 ——
        /// 状态由回调自己读（调用方在 Player 那边拿），这里只保证「同一时刻只有一个线程在写屏幕」。
        /// </summary>
        private void LiveLoop()
        {
            while (_liveRunning)
            {
                Thread.Sleep(LiveIntervalMs);

                Action repaint = _liveRepaint;
                if (!_liveRunning || repaint == null) continue;

                lock (_writeGate)
                {
                    // 玩家可能正停在输入框里打字，光标必须在画完之后原样还回去，
                    // 否则每 120ms 就把光标拽走一次，根本没法输入。
                    int left = 0, top = 0;
                    bool haveCursor = false;
                    try
                    {
                        left = Console.CursorLeft;
                        top = Console.CursorTop;
                        haveCursor = true;
                    }
                    catch
                    {
                        // 拿不到光标（无控制台 / 被宿主接管）就退回「不还原」，仍然重绘
                    }

                    try
                    {
                        repaint();
                    }
                    catch
                    {
                        // 重绘失败不能影响正在进行的游戏（最坏情况就是这一帧没刷）
                    }

                    if (haveCursor)
                    {
                        try { Console.SetCursorPosition(left, top); } catch { }
                    }
                }
            }
        }

        /// <summary>重画地图区（右列上半）。内容与上次相同时直接跳过，避免无谓重绘导致闪烁。</summary>
        public void DrawMap(string mapText)
        {
            // 注意：C# 的 string 用 == 比较的是「内容」，Java 的 == 比较的是「引用」。
            // 所以这里可以直接写 ==，不需要像 Java 那样写 .equals()。
            if (mapText == _lastMap) return;
            _lastMap = mapText;
            if (TerminalPlay.Report("MAP", mapText)) return;

            string[] lines = SplitLines(mapText);

            // 实际内容宽度：去掉行尾空格后按显示宽度算（CJK 双宽）。
            // 早期迷雾下只有左上角一小块有内容，TrimEnd 之后行都很短，框就该窄。
            int contentWidth = 0;
            foreach (string line in lines)
            {
                int w = DisplayWidth(line.TrimEnd());
                if (w > contentWidth) contentWidth = w;
            }

            int wanted = contentWidth + 2 * ContentOffset + 2;

            // 地图框最小宽度：内容至少留 21 列（约 4-5 格地图）。
            // 否则迷雾下只探索了左上角时，框会缩到只显示 1 列地图，根本没法规划路线。
            int minimum = MinimumMapContentWidth + 2 * ContentOffset + 2;
            if (wanted < minimum) wanted = minimum;

            // 窄终端下给左列留出最小宽度，避免地图把屏幕撑破导致自动换行
            int maxWanted = Math.Max(20, _terminalWidth - 2 - 26);
            if (wanted > maxWanted) wanted = maxWanted;

            // 只涨不缩：探索时地图只会变宽，缩回去会让布局来回抖动。
            // 例外是第一次绘制 —— 构造函数里的宽度是按「未 TrimEnd 的地图文本」估的，通常偏大。
            if (!_mapWidthReady || wanted > MapWidth)
            {
                _mapWidthReady = true;
                if (wanted != MapWidth)
                {
                    MapWidth = wanted;
                    LeftWidth = Math.Clamp(_terminalWidth - 2 - MapWidth, 26, 60);

                    // 宽度变化会平移所有框的水平位置（状态框跟着 MapWidth 走），
                    // 整屏重画一次，避免留下旧边框字符
                    _raw.Write("\u001b[2J");
                    Relayout();
                }
            }

            DrawMapBox(lines);

            // 画地图会把光标留在右下角，这里放回输入框，玩家敲的字才会回显在框里
            RedrawInputBox();
        }

        private void DrawMapBox(string[] lines)
        {
            string[] content = new string[MapRows + MapLegendRows];
            for (int i = 0; i < MapRows; i++)
                content[i] = i < lines.Length ? lines[i] : "";

            const string fullFirst = "* 玩家  S 起点  F 战斗  B 首领";
            const string fullSecond = "E 空房  C 合成  T 宝箱";
            bool full = MapWidth - 2 - ContentOffset >= DisplayWidth(fullFirst);
            content[MapRows] = full ? fullFirst : "*我 S起 F战 B王";
            content[MapRows + 1] = full ? fullSecond : "E空 C合 T宝";
            DrawBox(MapBoxTop, MapBoxLeft, MapWidth, "地图", content.Length, content);
        }

        /// <summary>
        /// 按当前 LeftWidth / MapWidth 重排两列（所有框的边框与内容）。
        /// 各框位置都是计算属性，所以只要重画一遍即可。
        /// 注意必须重排「两列」：状态框的宽度绑在 MapWidth 上，地图宽度一变它也跟着变。
        /// </summary>
        private void Relayout()
        {
            DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(_lastEnemies));
            if (!TerminalPlay.Enabled) RedrawLogFrame();
            DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, InfoRows, SplitLines(_lastInfo ?? ""));
            RedrawInputFrame();
            RedrawLog();
            RedrawInputBox();

            DrawMapBox(SplitLines(_lastMap ?? ""));
            DrawBox(StatusBoxTop, MapBoxLeft, MapWidth, "状态", StatusRows, SplitLines(_lastStatus ?? ""));
            // Buff 框的宽度同样绑在 MapWidth 上，地图一变宽它也要跟着重画
            DrawBox(BuffBoxTop, MapBoxLeft, MapWidth, "Buff", BuffRows, SplitLines(_lastBuffs ?? ""));
        }

        /// <summary>
        /// 调整敌人框的行数（1~<see cref="MaxEnemyRows"/>），并**重排整个左列**。
        ///
        /// 调用时机：每回合把「本场实际怪物数」喂进来（Player.RefreshEnemyBox）；
        /// 战斗结束时传 0（Player.SetInBattle(false)），这里会夹成 1 行。
        ///
        /// 两处夹取（都不可省）：
        ///   1. 语义夹取：1..<see cref="MaxEnemyRows"/> —— 0 只怪时仍留 1 行空框，
        ///      理由：把敌人框整个藏起来会让左列布局在「有没有敌人」之间反复跳变，
        ///      而且 1 行空框就是「这里现在没有敌人」的明确提示；传 0 不会得到 0 行。
        ///   2. 高度夹取：EnemyRows ≤ 终端高度 - 7 - <see cref="MinimumLogRows"/>，
        ///      保证 LogRows 至少 1 行、左列总高 ≤ 终端高度（CONVENTIONS 2.6）。
        ///      终端只有 15 行时上限正好 7；更矮时敌人框会先被压小，而不是顶破屏幕。
        ///
        /// 重排为什么必须**清屏再整屏重画**：LogBoxTop / InputBoxTop 都是按 EnemyRows 算的
        /// 计算属性，EnemyRows 一变，日志框和输入框的上下边框位置全变；
        /// 不清掉旧位置就会在屏幕上留下上一套边框。Relayout 会把两列所有框都重画一遍
        /// （日志内容取自 _log 的**末尾**若干行，见下面的裁剪）。
        /// </summary>
        public void SetEnemyRows(int desiredRows)
        {
            if (TerminalPlay.Enabled) return;
            int maxFit = Math.Max(1, Math.Min(MaxEnemyRows,
                _terminalHeight - LeftColumnFixedHeight - MinimumLogRows));
            int target = Math.Clamp(desiredRows, 1, maxFit);

            if (target == EnemyRows) return;

            EnemyRows = target;

            LogRows = Math.Max(MinimumLogRows, _terminalHeight - LeftColumnFixedHeight - EnemyRows - InfoRows);

            // 位置变了：清屏后重画两列所有框，避免旧边框残留。
            _raw.Write("\u001b[2J");
            Relayout();
        }

        /// <summary>
        /// 重画敌人区（左列顶部）。enemyText 里用 \n 分行，最多 <see cref="MaxEnemyRows"/> 行。
        /// 不足的行会自动补空，超过的行由 DrawBox 忽略。
        /// </summary>
        public void DrawEnemies(string enemyText)
        {
            if (enemyText == _lastEnemies) return;
            _lastEnemies = enemyText;
            if (TerminalPlay.Report("ENEMIES", enemyText)) return;

            // 整个框重画一遍（含标题栏）：DrawBox 会按 EnemyRows 把不足的行补空、
            // 把多余的行丢掉，正好满足「行数可变、不足补空」的语义，不需要单独维护边框。
            // ⚠️ 只有在 EnemyRows 已经由 SetEnemyRows 设成实际怪物数之后，这里才不会丢行。
            DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(enemyText));
        }

        /// <summary>
        /// 重画状态区（右列、地图框正下方）。statusText 里用 \n 分行。
        /// 行数固定 <see cref="StatusRows"/>（**4**）—— 原先的「按内容涨缩、从日志借行」会导致整列抖动，
        /// 而且状态框现在跟地图同宽，高度再变会连带右列总高变化，风险更大。
        /// （这份注释上一版写的是「固定 StatusRows（3）」，与常量的实际值 4 不符，已改对。）
        /// </summary>
        public void DrawStatus(string statusText)
        {
            if (statusText == _lastStatus) return;
            _lastStatus = statusText;
            if (TerminalPlay.Report("STATUS", statusText)) return;

            DrawBox(StatusBoxTop, MapBoxLeft, MapWidth, "状态", StatusRows, SplitLines(statusText));
        }

        /// <summary>
        /// 重画 Buff 区（右列、状态框下方）。buffText 里用 \n 分行，最多 BuffRows 行。
        ///
        /// 为什么单独开一个框而不是塞进状态框：状态框是「玩家自己 + 环境」的固定快照
        /// （位置/房间/血迹/水量），行数被 StatusRows 钉死；buff 是数量可变的列表。
        /// 两者混在一起，buff 一来一回就会把状态行挤出去，行数又得自适应（会抖动）。
        ///
        /// 宽度同样用 MapWidth、起始列 MapBoxLeft —— 与状态框左右对齐，右列看起来是一整列。
        /// 空字符串 = 框内全空（没有 buff 时就是一块 2 行的空白框）。
        /// </summary>
        public void DrawBuffs(string buffText, bool?[] debuffs = null)
        {
            debuffs ??= [];
            // 与 DrawStatus / DrawEnemies 同一口径：内容没变就不重画，避免每回合整框闪烁
            if (buffText == _lastBuffs && _lastBuffDebuffs.SequenceEqual(debuffs)) return;
            _lastBuffs = buffText;
            _lastBuffDebuffs = debuffs;
            if (TerminalPlay.Report("BUFFS", buffText)) return;

            DrawBox(BuffBoxTop, MapBoxLeft, MapWidth, "Buff", BuffRows, SplitLines(buffText));
        }

        /// <summary>单独重画日志框的上下边框（位置变化时用）。标题里带翻页提示。</summary>
        private void RedrawLogFrame()
        {
            DrawBoxTop(LogBoxTop, LeftBoxLeft, LeftWidth, LogTitle);
            DrawBoxBottom(LogBoxTop + LogRows + 1, LeftBoxLeft, LeftWidth);
        }

        /// <summary>
        /// 日志框的标题。**可变**（Hyberty 2026-11-21）：
        /// 既然日志现在每一屏都会清空、只显示当前界面，标题就该跟着说清楚"这是哪个界面" ——
        /// 进背包时显示「背包」、战斗时显示「战斗」，比永远写「日志」有用得多。
        ///
        /// 默认「日志」：地图探索那种没有明确界面的场合用它。
        /// </summary>
        public string LogTitle { get; private set; } = "日志";

        /// <summary>单独重画输入框的边框（位置变化时用）。</summary>
        private void RedrawInputFrame()
        {
            DrawBoxTop(InputBoxTop, LeftBoxLeft, LeftWidth, "输入");
            DrawBoxBottom(InputBoxTop + 2, LeftBoxLeft, LeftWidth);
        }

        /// <summary>
        /// 提交一条日志（由 <see cref="LogRegionWriter"/> 在遇到换行时调用）。
        ///
        /// 只保留最近 LogRows 行：日志框就那么大，更早的看不见，留着只是占内存。
        /// </summary>
        /// <summary>
        /// **清空日志区**（Hyberty 2026-11-21：跨战斗 / 每回合都要清，只留当前有用的信息）。
        ///
        /// 为什么由 UI 负责清、而不是让调用方自己控制「别打那么多」：
        ///   历史清不清是**呈现**问题，不是业务问题。业务侧照常写它该写的，
        ///   由界面决定"现在该看到哪一段"。这样以后想加"回看上一回合"也只改这一处。
        ///
        /// 只清日志区，**不动信息框**：那个框放的是「获得物品 / 中了 debuff」这类
        /// 跨回合仍然有效的结果，每回合清掉反而丢信息。
        /// </summary>
        /// <summary>
        /// 切换日志框标题（并立刻重画那一行边框）。标题没变就不重画 —— 避免每帧刷屏。
        /// </summary>
        public void SetLogTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) title = "日志";
            if (title == LogTitle) return;

            LogTitle = title;
            if (!TerminalPlay.Enabled) RedrawLogFrame();
        }

        public void ClearLog()
        {
            if (_log.Count == 0) return;
            _log.Clear();
            RedrawLog();
        }

        public void AppendLog(string line)
        {
            if (TerminalPlay.Report("LOG", line)) return;
            _log.Add(line);

            // 多留一行余量，避免边界上差一行闪烁。
            int keep = Math.Max(1, LogRows) + 1;
            if (_log.Count > keep) _log.RemoveRange(0, _log.Count - keep);

            RedrawLog();
            RedrawInputBox();
        }


        /// <summary>
        /// 往**信息框**推一条状态变化（获得物品 / 装备变化 / 中了 debuff）。
        ///
        /// 为什么单独开一个框：这些内容原先和战斗叙事挤在同一个日志里，
        /// 「你获得了木头 x3」「你中了锈蚀」「锈铁傀儡受到 12 点伤害」混在一起，
        /// 打起来之后根本分不清刚才到底发生了什么。分框之后两边各自只说自己那一类事。
        /// </summary>
        public void DrawInfo(string text, string title = "信息")
        {
            if (text == _lastInfo && title == _infoTitle) return;
            _infoTitle = title;
            _lastInfo = text;
            if (TerminalPlay.Report("INFO", text)) return;
            DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, InfoRows, SplitLines(text));
        }

        /// <summary>
        /// （已删除 SetPartial / SetPrompt）
        ///
        /// 输入框现在**只画一个 ">"**，不再显示任何提示文字。
        /// 原因：提示文字长度不定，而玩家敲的字是终端回显在光标处的 —— 两者叠在同一个框里，
        /// 输入次数一多就会出现「提示文字与词条重叠」「上一句的残影还在」这类错位。
        /// 提示一律改走日志区（`ReadInt` 会先写一行，方向提示由 ShowAvailableDirections 给）。
        /// </summary>

        private void RedrawLog()
        {
            // 只画最后 LogRows 行（翻页已删除）
            int end = _log.Count;
            for (int i = 0; i < LogRows; i++)
            {
                int idx = end - LogRows + i;
                string text = idx >= 0 && idx < _log.Count ? _log[idx] : "";
                DrawBoxContent(LogBoxTop + 1 + i, LeftBoxLeft, LeftWidth, text, TerminalPalette.Log);
            }
        }

        /// <summary>重画输入框内容，并把光标定位到待输入的位置。</summary>
        private void RedrawInputBox()
        {
            int row = InputBoxTop + 1;
            DrawBoxContent(row, LeftBoxLeft, LeftWidth, PromptPrefix);   // 只画 ">"，不画提示

            // 光标停在 "> " 之后，玩家敲的字由终端回显在这里。
            //
            // 为什么不在这里算「提示文字宽度」了：输入框已经不画提示（提示改走日志）。
            // 之前把提示画进框里时，提示长度不定 + 终端回显叠在一起，输入次数一多就错位；
            // 现在这一行的内容宽度恒定为 "> "，光标位置也就恒定，不会再和词条/框线打架。
            int col = LeftBoxLeft + ContentOffset + DisplayWidth(PromptPrefix);
            _raw.Write($"\u001b[{row};{col}H");
        }

        // ==================== 画框 ====================

        private static string[] SplitLines(string text) => text.Replace("\r", "").Split('\n');

        /// <summary>画一个带标题的完整框。</summary>
        private void DrawBox(int topRow, int leftCol, int width, string title, int contentRows, string[] content)
        {
            // 整框原子绘制：后台重绘线程随时可能插进来，
            // 若只锁单次写，就可能出现「上半框是新内容、下半框是旧内容」的半张脸。
            lock (_writeGate)
            {
                // ⚠️ 防静默丢行：内容比框高时，多出来的行会被下面的循环直接忽略 ——
                // 不报错、不换行，从界面上看就是「我明明写了却没显示」。
                // 这个坑踩过两次（「力量」挤掉水量、测试行又挤掉一次），所以这里主动喊一声。
                // 只丢 Debug 断点式提示，不影响正常输出（正常情况各框的行数都是配平的）。
                if (content.Length > contentRows)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ConsoleScreen] 「{title}」框只有 {contentRows} 行，但收到 {content.Length} 行 —— " +
                        $"后 {content.Length - contentRows} 行会被丢弃。请调大对应的 *Rows 常量。");
                }

                DrawBoxTop(topRow, leftCol, width, title);

                for (int i = 0; i < contentRows; i++)
                {
                    Func<string, string> paint = text => TerminalPalette.Box(title, text);
                    if (title == "Buff" && i < _lastBuffDebuffs.Length)
                    {
                        TerminalPalette.Tone tone = _lastBuffDebuffs[i] switch
                        {
                            true => TerminalPalette.Tone.Debuff,
                            false => TerminalPalette.Tone.Recovery,
                            _ => TerminalPalette.Tone.White
                        };
                        paint = text => TerminalPalette.Paint(text, tone);
                    }
                    DrawBoxContent(topRow + 1 + i, leftCol, width, i < content.Length ? content[i] : "", paint);
                }

                DrawBoxBottom(topRow + contentRows + 1, leftCol, width);
            }
        }

        private void DrawBoxTop(int row, int col, int width, string title)
        {
            // ┌─ 标题 ───────────────┐
            string head = "┌─ " + title + " ";
            int fill = Math.Max(0, width - DisplayWidth(head) - 1);
            WriteRawAt(row, col, "┌─ " + TerminalPalette.Paint(title, TerminalPalette.Tone.Accent) + " " + new string('─', fill) + "┐");
        }

        private void DrawBoxBottom(int row, int col, int width)
        {
            WriteRawAt(row, col, "└" + new string('─', Math.Max(0, width - 2)) + "┘");
        }

        /// <summary>
        /// 画一行框内内容：│ 文本…（补齐空格）│
        ///
        /// ⚠️ 整行的**显示宽度必须正好等于 <paramref name="width"/>**，与上下边框（<see cref="DrawBoxTop"/> /
        /// <see cref="DrawBoxBottom"/>，各为 width 列）逐列对齐 —— 否则右边框会比上下边框的 ┐ / ┘ 少一列，
        /// 整个框的右边缘出现锯齿。
        /// 原先这里写的是 <c>new string(' ', ContentOffset - 1)</c>（只有 1 格边距），
        /// 而宽度预算是按 ContentOffset（2 格）扣的，于是每行实宽 = width - 1，正好差这一列。
        /// 改成 ContentOffset 之后：1（│）+ 2（边距）+ clamped + pad + 1（│）= width。
        /// </summary>
        private void DrawBoxContent(int row, int col, int width, string text, Func<string, string> paint = null)
        {
            string clamped = Clamp(StripControl(text), width);
            int inner = width - 2 - ContentOffset;                 // 可用内容宽度
            int pad = Math.Max(0, inner - DisplayWidth(clamped));

            // ANSI 只在截断与补齐之后添加，两个边框保持默认颜色。
            WriteRawAt(row, col, "│" + new string(' ', ContentOffset) + (paint?.Invoke(clamped) ?? clamped) + new string(' ', pad) + "│");
        }

        /// <summary>
        /// 把**控制字符**从要画进框里的文本中剔掉（ESC、换行、制表符等）。
        ///
        /// 为什么需要这一层：日志内容来自游戏里上百处 Console.WriteLine，
        /// 只要有一处把带 ESC 的字符串打出来，它就会被当成日志文本画进框里 ——
        /// 终端读到 ESC 会**真的执行它**（移动光标 / 改色），屏幕上就是花屏。
        /// 兜底在这里做，比指望「所有打印都不带控制字符」可靠。
        /// </summary>
        private static string StripControl(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            // 绝大多数行都干净 —— 先扫一遍，干净就原样返回，不额外分配
            bool dirty = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch < 0x20 || ch == 0x7F) { dirty = true; break; }
            }
            if (!dirty) return text;

            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch < 0x20 || ch == 0x7F) continue;
                sb.Append(ch);
            }
            return sb.ToString();
        }

        /// <summary>按显示宽度截断，避免撑破右边框。</summary>
        private static string Clamp(string text, int boxWidth)
        {
            int limit = boxWidth - 2 - ContentOffset;
            if (limit <= 0) return "";

            int width = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int w = IsWide(text[i]) ? 2 : 1;
                if (width + w > limit) return text[..i];
                width += w;
            }
            return text;
        }

        private void WriteRawAt(int row, int col, string text)
        {
            // 注意：这里绝不能用 "\u001b[K"（清到行尾）。
            // 左右分栏时，同一行右边还有另一个框，擦到行尾会把邻居的边框一起擦掉。
            // 各框自己都按「外框宽度」精确补足了空格，所以不需要清行尾。
            //
            // 锁：光标定位 + 文本是**两次**写，后台重绘线程若插在中间，
            // 文本就会写到别的行上去。必须让这两句待在一起。
            lock (_writeGate)
            {
                _raw.Write($"\u001b[{row};{col}H");
                _raw.Write(text);
            }
        }

        // ==================== 显示宽度（CJK 双宽） ====================

        /// <summary>
        /// 计算字符串在终端里占几列。中文/全角字符算 2 列，其余算 1 列。
        /// 直接用 string.Length 会让带中文的行右边框对不齐。
        /// </summary>
        internal static int DisplayWidth(string text)
        {
            int width = 0;
            foreach (char c in text)
            {
                width += IsWide(c) ? 2 : 1;
            }
            return width;
        }

        /// <summary>是否东亚宽字符（占两列）。覆盖常见区段。</summary>
        private static bool IsWide(char c) =>
            (c >= 0x1100 && c <= 0x115F) ||   // 韩文字母
            (c >= 0x2E80 && c <= 0xA4CF) ||   // CJK 部首 / 假名 / 汉字
            (c >= 0xAC00 && c <= 0xD7A3) ||   // 韩文音节
            (c >= 0xF900 && c <= 0xFAFF) ||   // CJK 兼容汉字
            (c >= 0xFE30 && c <= 0xFE6F) ||   // CJK 兼容形式
            (c >= 0xFF00 && c <= 0xFF60) ||   // 全角字符
            (c >= 0xFFE0 && c <= 0xFFE6);
    }
}
