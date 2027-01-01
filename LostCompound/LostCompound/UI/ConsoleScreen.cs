// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.UI
{
    /// <summary>
    /// 左栏按决策顺序排列敌情、记录、环境与操作，右栏固定角色状态和地图。
    /// 坐标从 1 开始，所有 ANSI 定位均写入重定向前的 _raw。
    /// </summary>
    public sealed class ConsoleScreen
    {
        private readonly TextWriter _raw;          // 真实输出，必须在 SetOut 之前抓住
        private readonly LogRegionWriter _writer;

        /// <summary>是否正接管着 Console.Out（Install / Uninstall 的幂等标记）。</summary>
        private bool _installed;

        /// <summary>
        /// 日志按原文保存，绘制时根据当前宽度换行。
        /// </summary>
        private readonly List<LogRow> _log = [];

        // 分页时也保留原文和偏移，以便续行沿用整条日志的语义颜色。
        internal readonly record struct LogRow(string Source, int Start, int Length)
        {
            internal string Text => Source.Substring(Start, Length);
            internal static LogRow Full(string text) => new(text, 0, text.Length);
        }

        private string _lastMap;                   // 上次画过的地图文本（跳过无变化的重绘）
        private string _lastCompactMap;
        private string[] _mapLines = [];
        private bool _compactMap;
        private bool _trackWindowSize;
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
        public int MapRows { get; private set; }
        /// <summary>
        /// 状态区内容行数。环境信息已移到独立信息栏，腾出两行给地图图例。
        /// </summary>
        public const int StatusRows = 4;
        private int MapLegendRows => ShortWindow ? 0 : 2;
        /// <summary>日志区内容行数。两列分完剩下的纵向空间全归它，所以可写。</summary>
        public int LogRows { get; private set; }

        public const int DefaultEnemyRows = 0;
        public const int MaxEnemyRows = 7;

        /// <summary>日志区至少保留的行数。敌人框再长也不能把日志压到 0 行（见 <see cref="SetEnemyRows"/>）。</summary>
        public const int MinimumLogRows = 1;

        public int EnemyRows { get; private set; } = DefaultEnemyRows;
        public const int BuffRows = 4;
        /// <summary>地图框外框宽度（含左右竖线）。</summary>
        public int MapWidth { get; private set; }
        internal int StatusWidth => MapWidth - 2 - ContentOffset;
        /// <summary>左列各框外框宽度（含左右竖线）。随地图宽度反向变化。</summary>
        public int LeftWidth { get; private set; }

        /// <summary>终端宽度。重排时要用它重新分配左右列。</summary>
        private int _terminalWidth;

        // 正常宽度优先容纳十格地图，窄屏给操作区保留至少 43 个字符。
        private const int MinimumMapContentWidth = 41;

        /// <summary>终端高度，用于保证重排后总高依然放得下。</summary>
        private int _terminalHeight;

        // ---- 位置（1-based）----
        private const int LeftBoxLeft = 1;
        private int MapBoxLeft => LeftBoxLeft + LeftWidth + 1;   // 中间留 1 列空隙

        // 信息区只放环境和装备的常驻数值。
        public const int InfoRows = 3;
        internal int VisibleInfoRows => Math.Clamp(_terminalHeight - 16, 1, InfoRows);
        internal bool ShortWindow => _terminalHeight < 19;

        /// <summary>
        /// 左列的固定开销（不含 EnemyRows / LogRows / InfoRows）：
        /// 敌人框上下边框 2 + 日志框上下边框 2 + 信息框上下边框 2 + 输入框 3 = 9。
        /// 左列总高 = EnemyRows + LogRows + InfoRows + 本常量。
        /// </summary>
        private const int LeftColumnFixedHeight = 2 + 2 + 2 + 3;

        // 左列：敌人（EnemyRows 行）→ 日志 → 信息 → 输入
        private int EnemyBoxTop => 1;
        private int LogBoxTop => EnemyRows == 0 ? 1 : EnemyBoxTop + EnemyRows + 2;
        private int InfoBoxTop => LogBoxTop + LogRows + 2;
        private int InputBoxTop => InfoBoxTop + VisibleInfoRows + 2;

        private const int StatusBoxTop = 1;
        private const int MapBoxTop = StatusBoxTop + StatusRows + 2;
        private int BuffBoxTop => MapBoxTop + MapRows + MapLegendRows + 2;
        public int TotalRows => Math.Max(InputBoxTop + _actionRows + 2,
            BuffBoxTop + (VisibleBuffRows == 0 ? -1 : VisibleBuffRows + 1));
        private const int ContentOffset = 2;

        /// <summary>
        /// 游戏用构造：终端尺寸从控制台读取；读不到时用 100×40 兜底
        /// （输出被重定向 / 没有真实控制台时 <see cref="Console.WindowWidth"/> 会抛异常）。
        /// </summary>
        public ConsoleScreen(int mapRows, int mapColumns)
            : this(mapRows, mapColumns, ReadWindowWidth(), ReadWindowHeight())
        {
            _trackWindowSize = true;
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

            _terminalWidth = terminalWidth > 0 ? terminalWidth : 100;
            _terminalHeight = terminalHeight > 0 ? terminalHeight : 40;
            ApplyLayout();
        }

        private int VisibleBuffRows => string.IsNullOrWhiteSpace(_lastBuffs) ? 0 :
            Math.Clamp(_terminalHeight - StatusRows - MapLegendRows - 9, 1, BuffRows);
        private int MaxMapRows => Math.Max(1, _terminalHeight - StatusRows - MapLegendRows - 4
            - (VisibleBuffRows == 0 ? 0 : VisibleBuffRows + 2));

        // 两栏共用同一组断点，换地图、开背包都不会改变文字列宽。
        private int MaxMapWidth => Math.Max(9, Math.Min(_terminalWidth - 50,
            Math.Max(MinimumMapContentWidth + 4, (_terminalWidth - 2) * 45 / 100))) | 1;
        private int MaxEnemyRowsFit => Math.Max(1, Math.Min(MaxEnemyRows,
            _terminalHeight - LeftColumnFixedHeight - VisibleInfoRows - MinimumLogRows - Math.Min(2, _actions.Length)));

        private void ApplyLayout()
        {
            MapWidth = MaxMapWidth;
            LeftWidth = Math.Max(8, _terminalWidth - 2 - MapWidth);
            MapRows = MaxMapRows;
            SizeLeftColumn();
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

            Relayout();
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
                        if (_lastMap != null && ReadNewWindowSize())
                        {
                            UpdateMapLayout();
                            _raw.Write("\u001b[2J");
                            Relayout();
                            haveCursor = false;
                        }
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
        public void DrawMap(string mapText, string compactMap = null)
        {
            lock (_writeGate)
            {
                bool changed = mapText != _lastMap || compactMap != _lastCompactMap;
                _lastMap = mapText;
                _lastCompactMap = compactMap;
                if (TerminalPlay.Enabled)
                {
                    if (changed) TerminalPlay.Report("MAP", mapText);
                    return;
                }

                if (changed) PlaytestRecorder.Record("MAP", mapText);
                bool resized = ReadNewWindowSize();
                if (!changed && !resized) return;

                int oldMapWidth = MapWidth, oldMapRows = MapRows, oldLeftWidth = LeftWidth;
                bool oldCompact = _compactMap;
                UpdateMapLayout();

                if (resized || oldMapWidth != MapWidth || oldMapRows != MapRows ||
                    oldLeftWidth != LeftWidth || oldCompact != _compactMap)
                {
                    _raw.Write("\u001b[2J");
                    Relayout();
                }
                else
                {
                    DrawMapBox(_mapLines);
                    RedrawInputBox();
                }
            }
        }

        private bool ReadNewWindowSize()
        {
            if (!_trackWindowSize || TerminalPlay.Enabled || Console.IsOutputRedirected) return false;
            int width = ReadWindowWidth();
            int height = ReadWindowHeight();
            if (width <= 0 || height <= 0 || (width == _terminalWidth && height == _terminalHeight)) return false;
            _terminalWidth = width;
            _terminalHeight = height;
            return true;
        }

        private void UpdateMapLayout()
        {
            string[] full = SplitLines((_lastMap ?? "").TrimEnd('\r', '\n'));
            string[] compact = SplitLines((_lastCompactMap ?? "").TrimEnd('\r', '\n'));
            int fullWidth = full.Max(DisplayWidth);
            _compactMap = _lastCompactMap != null &&
                (full.Length > MaxMapRows || fullWidth > MaxMapWidth - 2 - ContentOffset);
            _mapLines = _compactMap ? compact : full;
            ApplyLayout();
        }

        private void DrawMapBox(string[] lines)
        {
            if (EnemyRows > 0 && !_showBattleMap)
            {
                DrawEnemyHealth();
                return;
            }
            string[] content = new string[MapRows + MapLegendRows];
            int width = Math.Max(1, MapWidth - 2 - ContentOffset);
            int playerRow = Array.FindIndex(lines, line => line.Contains('*'));
            int playerCol = playerRow >= 0 ? lines[playerRow].IndexOf('*') : 0;
            int startRow = playerRow < 0 ? 0 : playerRow - MapRows / 2;
            int startColumn = playerCol - width / 2;
            int endColumn = startColumn + width;
            // 紧凑地图的房型和门向必须一起出现，边缘不能只露出半格。
            if (_compactMap)
            {
                int radius = (width / 2 - 1) / 3 * 3;
                endColumn = playerCol + radius + 2;
                startColumn = playerCol - radius;
            }
            int sourceColumn = Math.Max(0, startColumn);
            int padding = width / 2 - playerCol + sourceColumn;

            for (int i = 0; i < MapRows; i++)
            {
                int rowIndex = startRow + i;
                string line = rowIndex >= 0 && rowIndex < lines.Length ? lines[rowIndex] : "";
                int length = Math.Min(endColumn, line.Length) - sourceColumn;
                content[i] = length > 0
                    ? new string(' ', padding) + line.Substring(sourceColumn, length)
                    : "";
            }

            if (MapLegendRows > 0)
            {
                const string first = "* 玩家   S 起点   F 战斗   B 首领";
                const string second = "E 空房   C 合成   T 宝箱   M 魔法";
                bool full = width >= Math.Max(DisplayWidth(first), DisplayWidth(second));
                string Center(string label) => new string(' ', Math.Max(0, (width - DisplayWidth(label)) / 2)) + label;
                content[MapRows] = Center(full ? first : "*我  S起  F战  B王");
                content[MapRows + 1] = Center(full ? second : "E空  C合  T宝  M魔");
            }
            DrawBox(MapBoxTop, MapBoxLeft, MapWidth, "地图", content.Length, content);
        }

        /// <summary>
        /// 按当前 LeftWidth / MapWidth 重排两列（所有框的边框与内容）。
        /// 各框位置都是计算属性，所以只要重画一遍即可。
        /// 注意必须重排「两列」：状态框的宽度绑在 MapWidth 上，地图宽度一变它也跟着变。
        /// </summary>
        private void Relayout()
        {
            _paintedLog = [];
            DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(_lastEnemies));
            if (!TerminalPlay.Enabled) RedrawLogFrame();
            DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, VisibleInfoRows, SplitLines(_lastInfo ?? ""));
            RedrawInputFrame();
            RedrawLog();
            DrawMapBox(_mapLines);
            DrawBox(StatusBoxTop, MapBoxLeft, MapWidth, "状态", StatusRows, SplitLines(_lastStatus ?? ""));
            // Buff 框的宽度同样绑在 MapWidth 上，地图一变宽它也要跟着重画
            DrawBuffBox();
            RedrawInputBox();
        }

        private bool _showBattleMap;
        private (string Name, double Hp, double Peak)[] _health = [];

        internal void SetEnemyHealth((string Name, double Hp, double Peak)[] health)
        {
            if (TerminalPlay.Enabled || _health.SequenceEqual(health)) return;
            _health = health;
            if (EnemyRows > 0 && !_showBattleMap) DrawEnemyHealth();
        }

        private void DrawEnemyHealth()
        {
            int height = MapRows + MapLegendRows;
            bool spacious = height >= 2 * _health.Length;
            List<string> lines = [];
            foreach (var (name, hp, peak) in _health)
            {
                if (spacious) lines.Add(name);
                string label = $"{(spacious ? "HP" : name)}  {hp:0.#}/{peak:0.#}";
                int size = Math.Min(26, MapWidth - 6 - DisplayWidth(label));
                if (size > 0)
                {
                    int filled = Math.Clamp((int)Math.Round(hp / peak * size), 1, size);
                    label += "  " + new string('━', filled) + new string('─', size - filled);
                }
                lines.Add(label);
            }
            if (lines.Count > height) lines[height - 1] = $"另有 {lines.Count - height + 1} 名敌人";
            DrawBox(MapBoxTop, MapBoxLeft, MapWidth, "敌方生命", height, lines.Take(height).ToArray());
        }

        private string[] _actions = [];
        private string _actionPrompt;

        internal void SetActionPrompt(string prompt)
        {
            _actionPrompt = prompt;
            RedrawInputBox();
        }
        private int _actionRows;
        private int _requestedEnemyRows = DefaultEnemyRows;

        private void SizeLeftColumn()
        {
            EnemyRows = Math.Clamp(_requestedEnemyRows, 0, MaxEnemyRowsFit);
            int available = Math.Max(MinimumLogRows, _terminalHeight - LeftColumnFixedHeight - EnemyRows - VisibleInfoRows
                + (EnemyRows == 0 ? 2 : 0));
            _actionRows = Math.Min(_actions.Length, Math.Max(0, available - MinimumLogRows));
            LogRows = available - _actionRows;
        }

        // 行动键与输入光标共用底框。敌人数改变时只调整左栏，不清屏或重画地图。
        internal void SetBattleLayout(int enemies, string[] actions)
        {
            if (TerminalPlay.Enabled) return;
            lock (_writeGate)
            {
                _requestedEnemyRows = enemies;
                int oldEnemies = EnemyRows, oldActions = _actionRows;
                bool changed = !_actions.SequenceEqual(actions);
                _actions = actions;
                SizeLeftColumn();
                if ((oldEnemies == 0) != (EnemyRows == 0))
                {
                    _showBattleMap = false;
                    if (EnemyRows == 0) _health = [];
                    DrawMapBox(_mapLines);
                }
                if (oldEnemies != EnemyRows || oldActions != _actionRows)
                {
                    _paintedLog = [];
                    DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(_lastEnemies));
                    RedrawLogFrame();
                    RedrawLog();
                    DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, VisibleInfoRows, SplitLines(_lastInfo ?? ""));
                }
                else if (!changed) return;
                RedrawInputFrame();
                RedrawInputBox();
            }
        }

        public void SetEnemyRows(int desiredRows) => SetBattleLayout(desiredRows, _actions);

        // 临时面板不接受战斗快捷键，腾出底部空间给背包和配方列表。
        internal bool WithPanel(Func<bool> panel)
        {
            string[] actions = _actions;
            int enemies = _requestedEnemyRows;
            SetBattleLayout(enemies, []);
            try { return panel(); }
            finally { SetBattleLayout(enemies, actions); }
        }

        internal void RestoreBattleLog(string[] history, bool includeResult)
        {
            var result = includeResult ? _log.ToArray() : [];
            _log.Clear();
            _log.AddRange(history.Select(LogRow.Full).Concat(result).TakeLast(LogRows + 1));
            RedrawLog();
            RedrawInputBox();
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

        /// <summary>右上角的固定四行角色数据。</summary>
        public void DrawStatus(string statusText)
        {
            if (statusText == _lastStatus) return;
            _lastStatus = statusText;
            if (TerminalPlay.Report("STATUS", statusText)) return;

            DrawBox(StatusBoxTop, MapBoxLeft, MapWidth, "状态", StatusRows, SplitLines(statusText));
        }

        /// <summary>没有效果时将预留空间交给地图。</summary>
        public void DrawBuffs(string buffText, bool?[] debuffs = null)
        {
            debuffs ??= [];
            // 与 DrawStatus / DrawEnemies 同一口径：内容没变就不重画，避免每回合整框闪烁
            if (buffText == _lastBuffs && _lastBuffDebuffs.SequenceEqual(debuffs)) return;
            lock (_writeGate)
            {
                int oldRows = VisibleBuffRows;
                _lastBuffs = buffText;
                _lastBuffDebuffs = debuffs;
                if (TerminalPlay.Report("BUFFS", buffText)) return;
                if (oldRows != VisibleBuffRows)
                {
                    UpdateMapLayout();
                    DrawMapBox(_mapLines);
                }
                DrawBuffBox();
            }
        }

        private void DrawBuffBox()
        {
            if (VisibleBuffRows == 0) return;
            string[] lines = SplitLines(_lastBuffs ?? "");
            if (lines.Length > VisibleBuffRows)
            {
                lines = lines[..VisibleBuffRows];
                lines[^1] += " …";
            }
            DrawBox(BuffBoxTop, MapBoxLeft, MapWidth, "Buff", VisibleBuffRows, lines);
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
        private (string Code, string Label)[] _grid;
        internal (string Code, string Label)[] BattleGrid { get; set; }
        private int _target = -1;
        internal void MarkTarget(int index)
        {
            _target = index;
            DrawBox(EnemyBoxTop, LeftBoxLeft, LeftWidth, "敌人", EnemyRows, SplitLines(_lastEnemies));
        }
        private int _focus;
        private const int Columns = 3;

        private void DrawGridRow(int row, int first, (string Code, string Label)[] grid)
        {
            int cell = (LeftWidth - 4) / Columns;
            string line = "  ";
            for (int col = 0; col < Columns; col++)
            {
                int i = first + col;
                bool selected = _grid != null && i == _focus;
                string label = i >= grid.Length ? "" : (selected ? "> " : "  ") + grid[i].Label;
                label = Clamp(label, cell + 3);
                int gap = cell - DisplayWidth(label);
                string text = selected ? TerminalPalette.Selected(label) : TerminalPalette.Log(label, 0, label.Length);
                line += text + new string(' ', gap);
            }
            WriteRawAt(row, LeftBoxLeft, line + new string(' ', LeftWidth - ContentOffset - Columns * cell));
        }

        private void RedrawInputFrame()
        {
            DrawBoxTop(InputBoxTop, LeftBoxLeft, LeftWidth, _actionRows > 0 || _mapHint != null ? "行动" : "输入");
            var grid = _grid ?? (EnemyRows > 0 ? BattleGrid : null);
            int gridRows = grid == null ? 0 : (grid.Length + Columns - 1) / Columns;
            int offset = Math.Max(0, _focus / Columns + 1 - _actionRows);
            for (int i = 0; i < _actionRows; i++)
            {
                if (i < gridRows)
                {
                    DrawGridRow(InputBoxTop + i + 1, (i + offset) * Columns, grid);
                    continue;
                }
                DrawBoxContent(InputBoxTop + i + 1, LeftBoxLeft, LeftWidth, _actions[i],
                    text => TerminalPalette.Log(text, 0, text.Length));
            }
            DrawBoxBottom(InputBoxTop + _actionRows + 2, LeftBoxLeft, LeftWidth);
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
            PlaytestRecorder.Record("CONTEXT", title);
            if (!TerminalPlay.Enabled) RedrawLogFrame();
        }

        public void ClearLog()
        {
            if (_log.Count == 0) return;
            _log.Clear();
            RedrawLog();
        }

        internal void KeepBattleRound(int round)
        {
            if (round < 1 || TerminalPlay.Enabled) return;
            string heading = $"第 {round} 回合";
            int start = _log.FindLastIndex(row => row.Text == heading);
            // 小窗口可能已经滚过回合标题，此时剩下的都是本轮内容。
            if (start <= 0) return;
            _log.RemoveRange(0, start);
            RedrawLog();
        }

        internal string[] CaptureLog() => _log.Select(row => row.Text).ToArray();

        internal void RestoreExplorationLog(IReadOnlyList<string> roomLog, bool keepRecentResult)
        {
            if (roomLog.Count == 0) return;
            if (TerminalPlay.Report("ROOM_RECORD", string.Join("\n", roomLog))) return;

            LogRow[] recent = keepRecentResult ? _log.TakeLast(2).ToArray() : [];
            _log.Clear();
            _log.AddRange(roomLog.TakeLast(Math.Max(1, LogRows - recent.Length)).Select(LogRow.Full));
            _log.AddRange(recent);
            RedrawLog();
            RedrawInputBox();
        }

        internal long LogSequence { get; private set; }

        public void AppendLog(string line)
        {
            LogSequence++;
            if (TerminalPlay.Report("LOG", line)) return;
            _log.Add(LogRow.Full(line));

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
            DrawBox(InfoBoxTop, LeftBoxLeft, LeftWidth, _infoTitle, VisibleInfoRows, SplitLines(text));
        }

        /// <summary>
        /// （已删除 SetPartial / SetPrompt）
        ///
        /// 输入框现在**只画一个 ">"**，不再显示任何提示文字。
        /// 原因：提示文字长度不定，而玩家敲的字是终端回显在光标处的 —— 两者叠在同一个框里，
        /// 输入次数一多就会出现「提示文字与词条重叠」「上一句的残影还在」这类错位。
        /// 提示一律改走日志区（`ReadInt` 会先写一行，方向提示由 ShowAvailableDirections 给）。
        /// </summary>

        internal void ShowRecordPage(IEnumerable<LogRow> rows, string navigation)
        {
            ClearLog();
            foreach (LogRow row in rows)
            {
                if (!TerminalPlay.Report("LOG", row.Text)) _log.Add(row);
            }
            AppendLog(navigation);
        }

        internal IEnumerable<LogRow> WrapLogRows(IEnumerable<LogRow> lines)
        {
            foreach (LogRow line in lines)
            {
                string source = StripControl(line.Source);
                int start = line.Start;
                string text = line.Start == 0 && line.Length == line.Source.Length
                    ? source : source.Substring(start, line.Length);
                foreach (string part in WrapLogLines([text]))
                {
                    yield return new LogRow(source, start, part.Length);
                    start += part.Length;
                }
            }
        }

        internal IEnumerable<string> WrapLogLines(IEnumerable<string> lines)
        {
            int limit = LeftWidth - 2 - ContentOffset;
            foreach (string line in lines)
            {
                string text = StripControl(line);
                if (TerminalPlay.Enabled || DisplayWidth(text) <= limit)
                {
                    yield return text;
                    continue;
                }

                int start = 0;
                int width = 0;
                var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text);
                while (elements.MoveNext())
                {
                    int elementWidth = DisplayWidth(elements.GetTextElement());
                    if (width > 0 && width + elementWidth > limit)
                    {
                        yield return text[start..elements.ElementIndex];
                        start = elements.ElementIndex;
                        width = 0;
                    }
                    width += elementWidth;
                }
                yield return text[start..];
            }
        }

        private LogRow[] _paintedLog = [];
        private LogRow[] _choices = [];
        private string _mapHint;

        // 方向键只在菜单打开后接管地图移动。空串表示继续等待，null 让原快捷键处理。
        internal string Choose(TerminalPlay.InputMode mode, (string Code, string Label)[] items,
            string back = null, Action<int> highlight = null, bool pages = false,
            string mapHint = null, string slots = null)
        {
            bool map = mode == TerminalPlay.InputMode.Map;
            bool battle = mode == TerminalPlay.InputMode.Battle;
            int index = 0;
            bool open = !map;
            string[] expanded = map ? Enumerable.Repeat("", (items.Length + Columns - 1) / Columns).ToArray() : [];
            if (map && !string.IsNullOrEmpty(slots)) expanded = [.. expanded, slots];
            void Draw()
            {
                highlight?.Invoke(index);
                if (battle || map)
                {
                    _grid = open ? items : null;
                    _focus = index;
                    if (map)
                    {
                        _mapHint = open ? null : mapHint;
                        SetBattleLayout(0, open ? expanded : []);
                    }
                    RedrawInputFrame();
                    SetActionPrompt(!open ? null : battle ? "Z 确认  C 背包  Tab " + (_showBattleMap ? "生命" : "地图") : "Z 确认  X 返回");
                    return;
                }
                SetActionPrompt($"{items[index].Label}  ↑↓ Z确认" + (back != null ? " X返回" : ""));
            }
            string Navigate(ConsoleKey key)
            {
                if (battle && key == ConsoleKey.Tab)
                {
                    _showBattleMap = !_showBattleMap;
                    DrawMapBox(_mapLines);
                    Draw();
                    return "";
                }
                if (battle && key == ConsoleKey.C) return "3";
                if (map && (key == ConsoleKey.C || !open && key == ConsoleKey.Z))
                {
                    open = !open;
                    index = 0;
                    Draw();
                    return "";
                }
                if (!open) return null;
                if (map && key is ConsoleKey.W or ConsoleKey.A or ConsoleKey.S or ConsoleKey.D) return "";
                if (TerminalPlay.IsBack(key))
                {
                    if (back != null) return back;
                    index = 0;
                    open = !map;
                    Draw();
                    return "";
                }
                if (key == ConsoleKey.Z) return items[index].Code;
                if (pages && key is ConsoleKey.P or ConsoleKey.LeftArrow) return "p";
                if (pages && key is ConsoleKey.N or ConsoleKey.RightArrow) return "n";
                int step = key switch
                {
                    ConsoleKey.UpArrow or ConsoleKey.LeftArrow => -1,
                    ConsoleKey.DownArrow or ConsoleKey.RightArrow => 1,
                    _ => 0
                };
                if (step == 0) return null;
                index = battle || map ? MoveGrid(index, key, items.Length) : (index + step + items.Length) % items.Length;
                Draw();
                return "";
            }
            try
            {
                Draw();
                return TerminalPlay.ReadWithKeys(mode, Navigate);
            }
            finally
            {
                if (map || _grid != null)
                {
                    _mapHint = null;
                    _grid = null;
                    _focus = 0;
                    if (map) SetBattleLayout(0, []);
                    RedrawInputFrame();
                }
                SetActionPrompt(null);
            }
        }

        internal static int MoveGrid(int index, ConsoleKey key, int count)
        {
            int next = key switch
            {
                ConsoleKey.LeftArrow when index % Columns > 0 => index - 1,
                ConsoleKey.RightArrow when index % Columns < Columns - 1 => index + 1,
                ConsoleKey.UpArrow => index - Columns,
                ConsoleKey.DownArrow => index + Columns,
                _ => index
            };
            return next >= 0 && next < count ? next : index;
        }

        internal string ReadChoices(string[] choices, TerminalPlay.InputMode mode)
        {
            _choices = choices.Select(LogRow.Full).ToArray();
            try
            {
                if (TerminalPlay.SingleKey)
                {
                    var items = choices.Skip(1).Select(line => (line[..1], line[3..].Split("  ")[0])).ToArray();
                    return Choose(TerminalPlay.InputMode.Selection, items,
                        mode == TerminalPlay.InputMode.ZeroBack ? "0" : null, selected =>
                        {
                            for (int i = 1; i < choices.Length; i++)
                                _choices[i] = LogRow.Full((selected + 1 == i ? "> " : "  ") + choices[i]);
                            RedrawLog();
                        });
                }
                RedrawLog();
                SetActionPrompt("选择补给");
                return TerminalPlay.ReadLine(mode);
            }
            finally
            {
                _choices = [];
                RedrawLog();
                SetActionPrompt(null);
            }
        }

        private void RedrawLog()
        {
            if (TerminalPlay.Enabled) return;
            // 保留原始日志，窗口变化时按新宽度重新排版。
            var rows = WrapLogRows(_log.Concat(_choices)).ToArray();
            int offset = Math.Max(0, rows.Length - LogRows);
            if (_choices.Length > 0)
            {
                int focus = Array.FindIndex(rows, row => row.Source.StartsWith("> ", StringComparison.Ordinal));
                if (focus >= 0) offset = Math.Min(offset, focus);
            }
            LogRow[] visible = rows.Skip(offset).Take(LogRows).ToArray();
            int padding = LogRows - visible.Length;
            if (_paintedLog.Length != LogRows) _paintedLog = new LogRow[LogRows];
            for (int i = 0; i < LogRows; i++)
            {
                LogRow row = i < padding ? LogRow.Full("") : visible[i - padding];
                if (_paintedLog[i] == row) continue;
                _paintedLog[i] = row;
                DrawBoxContent(LogBoxTop + 1 + i, LeftBoxLeft, LeftWidth, row.Text,
                    text => TerminalPalette.Log(row.Source, row.Start, text.Length));
            }
        }

        /// <summary>重画输入框内容，并把光标定位到待输入的位置。</summary>
        private void RedrawInputBox()
        {
            int row = InputBoxTop + _actionRows + 1;
            if (_mapHint != null)
            {
                DrawBoxContent(row, LeftBoxLeft, LeftWidth, _mapHint, text => TerminalPalette.Log(text, 0, text.Length));
                _raw.Write($"\u001b[{row};{LeftBoxLeft + ContentOffset + DisplayWidth(_mapHint)}H");
                return;
            }
            string prefix = _actionPrompt == null ? PromptPrefix :
                _grid != null || _target >= 0 ? _actionPrompt : _actionPrompt + " " + PromptPrefix;
            if (DisplayWidth(prefix) > LeftWidth - 8) prefix = PromptPrefix;
            DrawBoxContent(row, LeftBoxLeft, LeftWidth, prefix, text => TerminalPalette.Paint(text, TerminalPalette.Tone.Accent));

            // 中文提示按终端列宽定位，输入回显紧跟在提示符之后。
            int col = LeftBoxLeft + ContentOffset + DisplayWidth(prefix);
            _raw.Write($"\u001b[{row};{col}H");
        }

        // ==================== 画框 ====================

        private static string[] SplitLines(string text) => text.Replace("\r", "").Split('\n');

        /// <summary>画一个带标题的完整框。</summary>
        private void DrawBox(int topRow, int leftCol, int width, string title, int contentRows, string[] content)
        {
            if (contentRows == 0) return;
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
                    if (title == "敌方生命")
                        paint = text => text.StartsWith("HP ", StringComparison.Ordinal)
                            ? TerminalPalette.Box("状态", text) : TerminalPalette.EnemyBar(text);
                    if (title == "地图" && i >= MapRows)
                        paint = text => TerminalPalette.Paint(text, TerminalPalette.Tone.Muted);
                    if (title == "Buff" && i < _lastBuffDebuffs.Length)
                    {
                        TerminalPalette.Tone tone = _lastBuffDebuffs[i] switch
                        {
                            true => TerminalPalette.Tone.Debuff,
                            false => TerminalPalette.Tone.Recovery,
                            _ => TerminalPalette.Tone.Default
                        };
                        paint = text => TerminalPalette.Buff(text, tone);
                    }
                    string value = i < content.Length ? content[i] : "";
                    if (title == "敌人" && _target >= 0 && value.StartsWith($"[{_target}] ", StringComparison.Ordinal))
                    {
                        string selected = Clamp(value, width);
                        WriteRawAt(topRow + 1 + i, leftCol, TerminalPalette.Selected("> " + selected)
                            + new string(' ', width - 2 - DisplayWidth(selected)));
                    }
                    else DrawBoxContent(topRow + 1 + i, leftCol, width, value, paint);
                }

                DrawBoxBottom(topRow + contentRows + 1, leftCol, width);
            }
        }

        private void DrawBoxTop(int row, int col, int width, string title)
        {
            bool active = title is "行动" or "输入";
            string label = Clamp(title switch
            {
                "Buff" => "状态效果",
                "状态" => "角色",
                "地图" when _compactMap => "地图 · 紧凑",
                _ => title
            }, width - 2);
            int rule = Math.Max(0, width - 2 * ContentOffset - DisplayWidth(label) - 2);
            WriteRawAt(row, col, "  " + TerminalPalette.Paint(label,
                active ? TerminalPalette.Tone.Accent : TerminalPalette.Tone.White)
                + "  " + TerminalPalette.Paint(new string('─', rule), TerminalPalette.Tone.Rule) + "  ");
        }

        private void DrawBoxBottom(int row, int col, int width) =>
            WriteRawAt(row, col, new string(' ', width));

        private void DrawBoxContent(int row, int col, int width, string text, Func<string, string> paint = null)
        {
            string clamped = Clamp(StripControl(text), width);
            // 覆写整行，避免短文本替换长文本时留下旧字符。
            int pad = Math.Max(0, width - ContentOffset - DisplayWidth(clamped));
            WriteRawAt(row, col, "  " + (paint?.Invoke(clamped) ?? clamped) + new string(' ', pad));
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
