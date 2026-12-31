// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.MapEnvironment;
using LostCompound.Maps;
using LostCompound.Rooms;

using static LostCompound.MapEnvironment.EnvType;
using LostCompound.Tools;
using LostCompound.Tools.Debug;

using LostCompound.Tools.Players;
using LostCompound.Save;

namespace LostCompound.Tools.Launch
{
    /**
     * Author:  Hyberty
     * OOP牛逼
     */
    public class GameLobby
    {

        private bool _running = true;

        // 这里原先有一个 private bool _debug —— 与 Player 里那个同名字段是**两份状态**，
        // 必然不一致（主菜单开了调试、战斗里读不到，反之亦然）。现已整体换成
        // 全局的 DebugState.Enabled（见 DebugState 的说明），两边读的是同一个开关。

        public void Run()
        {
            var updateCheck = GitHubUpdate.Enabled ? GitHubUpdate.CheckAsync() : null;
            AskNameIfNeeded();
            LostCompound.UI.LoadingAnimation.Play("进入主界面", "正在读取玩家档案", "正在初始化菜单", "正在准备界面");
            if (updateCheck != null)
            {
                var release = updateCheck.GetAwaiter().GetResult();
                if (release != null) Console.WriteLine($"发现新版本 {release.Tag}，输入 254 下载更新。");
            }

            while (_running)
            {
                PrintMenu();
                int? choice = ReadChoice();
                if (choice == null)
                {
                    // 输入流结束（EOF）：输入已经没有了，再刷一遍主菜单毫无意义 ——
                    // 直接结束主菜单循环，等价于玩家选了「2. 退出游戏」。
                    // 注意不能改成 continue：ReadChoice 会立刻再返回 null，主菜单变成不读输入的空转刷屏。
                    Console.WriteLine();
                    _running = false;
                    break;
                }
                HandleChoice(choice.Value);
            }
        }

        /// <summary>
        /// 第一次运行时问一次名字，存进 profile（`%APPDATA%\LostCompound\profile.json`）。
        ///
        /// 为什么在**主菜单之前**问：镜子(45) 与电子云的提示语里要显示名字，
        /// 而那些道具随时能用，与「开新局 / 继续游戏」无关；先问一次，后面两处都能直接用。
        /// 已经起过名就不再问（改了想改名，删掉 profile.json 即可 —— 不值得为它加一个菜单项）。
        ///
        /// 三个特例（Hyberty裁定）：
        ///   · `Hyberty` —— 该名称已经被注册，**拒绝并重问**；
        ///   · `buffmort` → 称号「开发者?」；`aliamgad` → 称号「老朋友.」。
        ///     称号**只是显示用**，不带任何权限；原名照旧存着。
        /// 回车 / EOF 都走默认名「玩家」：不能因为玩家没输入名字就把开局拦下来。
        /// </summary>
        private static void AskNameIfNeeded()
        {
            if (!Profile.HasNoName)
            {
                return;
            }

            Console.WriteLine("你叫什么名字？直接回车使用「" + Profile.DefaultName + "」。");

            while (true)
            {
                string input = LostCompound.UI.TerminalPlay.ReadLine();
                if (input == null)
                {
                    // 输入流结束：不能再问（ReadLine 会一直返回 null，问下去就是死循环）
                    input = Profile.DefaultName;
                }

                string name = input.Trim();
                if (name.Length == 0)
                {
                    name = Profile.DefaultName;
                }

                // 已经被注册的名字：拒绝，重问（与「重名」无关，纯粹是彩蛋）
                if (string.Equals(name, "Hyberty", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("这个名字已经有人用了，换一个吧。");
                    continue;
                }

                Profile.Rename(name, TitleFor(name));
                Console.WriteLine("你好，" + Profile.DisplayName + "！\n");
                return;
            }
        }

        /// <summary>
        /// 名字 → 称号。只有这两条（Hyberty裁定），其余一律没有称号。
        /// 用 OrdinalIgnoreCase：大小写不同也算同一个名字，免得玩家想触发彩蛋却打错大小写。
        /// </summary>
        private static string TitleFor(string name)
        {
            if (string.Equals(name, "buffmort", StringComparison.OrdinalIgnoreCase))
            {
                return "「开发者」";
            }
            if (string.Equals(name, "aliamgad", StringComparison.OrdinalIgnoreCase))
            {
                return "「Hyberty-起源」";
            }
            return "";
        }

        private void PrintMenu()
        {
            Console.WriteLine("主菜单");
            if (GitHubUpdate.Enabled) Console.WriteLine($"  254. 检查更新（当前 v{GitHubUpdate.Current}）");

            // 有存档时多出「继续游戏」，所以 1 是继续、2 是新游戏、3 是退出。
            // 没有存档时保持原来的 1 开始 / 2 退出 —— 玩家看不出区别，也不会误点到一个空选项。
            bool hasSave = SaveFile.Exists;
            if (hasSave)
            {
                Console.WriteLine("  1. 继续游戏");
                Console.WriteLine("  2. 开始新游戏");
                Console.WriteLine("  3. 退出游戏");
            }
            else
            {
                Console.WriteLine("  1. 开始游戏");
                Console.WriteLine("  2. 退出游戏");
            }

            // 调试项编号随正式菜单项数量变化。
            if (DebugState.Enabled)
            {
                Console.WriteLine("  " + DebugBattleChoice + ". 调试战斗");
                Console.WriteLine("  " + GiveItemsChoice + ". 获取道具");
                Console.WriteLine("  " + DebugFloorChoice + ". 进入调试楼层");
            }

            // 困难模式解锁后才显示一行提示（Hyberty 2026-12-05：一周目结束以后解锁）。
            // 没解锁时**不显示**这一行 —— 玩家不会看到自己点不了的档位，
            // 也不会因为「有个选项是灰的」而猜「是不是我漏了什么」。
            if (ProgressUnlocks.HardModeUnlocked)
            {
                Console.WriteLine();
                Console.WriteLine("  " + DifficultyChoice + ". 难度：" + Difficulty.NameOf(Difficulty.Current));
            }
            Console.WriteLine("  " + JournalChoice + ". 图鉴");
            Console.WriteLine("--------------------------------");
        }

        // 菜单编号集中在这里算，PrintMenu 与 HandleChoice 共用同一份 ——
        // 各写一遍的话，「有存档时 3 是调试战斗」这种偏移早晚会对不上。
        private static bool HasSave => SaveFile.Exists;
        private static int ContinueChoice => 1;
        private static int NewGameChoice => HasSave ? 2 : 1;
        private static int ExitChoice => HasSave ? 3 : 2;
        private static int DebugBattleChoice => HasSave ? 4 : 3;
        private static int GiveItemsChoice => HasSave ? 5 : 4;
        private static int DebugFloorChoice => GiveItemsChoice + 1;
        private static int JournalChoice => DebugState.Enabled
            ? DebugFloorChoice + (ProgressUnlocks.HardModeUnlocked ? 2 : 1)
            : ProgressUnlocks.HardModeUnlocked ? GiveItemsChoice + 1 : DebugBattleChoice;

        /// <summary>
        /// 正式难度选择在 Debug 关闭时沿用原编号，开启时排在调试楼层之后。
        /// </summary>
        private static int DifficultyChoice => DebugState.Enabled ? DebugFloorChoice + 1 : GiveItemsChoice;

        private void HandleChoice(int choice)
        {
            if (choice == 254 && GitHubUpdate.Enabled)
            {
                if (GitHubUpdate.ConfirmAndInstall()) _running = false;
                return;
            }
            if (choice == JournalChoice)
            {
                DiscoveryMenu.Show();
                return;
            }
            // 255 是「开启 debug 模式」而不是菜单项，所以它不出现在菜单里，先单独处理。
            if (choice == 255)
            {
                // 这里仅开开关，不做别的：菜单项的行为完全不变。
                // 开的是全局开关（DebugState），所以战斗中输 255 也开的是同一个，
                // 两处不会再各开一份、各看一份。
                DebugState.Enable();
                Console.WriteLine("已开启调试模式。\n");
                return;
            }

            if (HasSave && choice == ContinueChoice)
            {
                ContinueRun();
                return;
            }
            if (choice == NewGameChoice)
            {
                StartNewRun();
                return;
            }
            if (choice == ExitChoice)
            {
                ConfirmExit();
                return;
            }
            if (choice == DebugBattleChoice)
            {
                if (!DebugState.Enabled)
                {
                    Console.WriteLine("没有这个选项。\n");
                    return;
                }
                DebugMenu.RunDebugBattle();
                return;
            }
            if (choice == GiveItemsChoice && DebugState.Enabled)
            {
                DebugMenu.GiveItems();
                return;
            }
            if (choice == DebugFloorChoice && DebugState.Enabled)
            {
                DebugMenu.RunDebugFloor();
                return;
            }

            if (choice == DifficultyChoice && ProgressUnlocks.HardModeUnlocked)
            {
                SwitchDifficulty();
                return;
            }

            Console.WriteLine("没有这个选项。\n");
        }

        /// <summary>
        /// 切难度。只改 <see cref="Difficulty.Current"/>，**下一局开局才生效** ——
        /// 局中层数、环境秒数、矿脉数都是建图时定型的，中途改只会让同一张图前后规则不一致
        /// （比如前五层按普通算、后五层按困难算），那种局是没法解释的。
        /// </summary>
        private void SwitchDifficulty()
        {
            Difficulty.SwitchTo(Difficulty.Current switch
            {
                GameDifficulty.Normal => GameDifficulty.Hard,
                GameDifficulty.Hard when Profile.Current.HardCleared => GameDifficulty.Fatal,
                _ => GameDifficulty.Normal
            });

            Console.WriteLine("新游戏难度设为「" + Difficulty.NameOf(Difficulty.Current) + "」。");
            Console.WriteLine("继续游戏时仍沿用存档中的难度。");

            if (ProgressUnlocks.HardModeUnlocked)
            {
                // 提醒一句层数也会变 —— 困难只有 7-11 层，比普通短。
                Console.WriteLine("新游戏层数：" + GameProgress.LastLayer + " 层（仅对新游戏生效）");
            }
        }

        /// <summary>
        /// 从存档开局。
        ///
        /// 分工：<see cref="SaveFile"/> 管文件，<see cref="SaveRestorer"/> 管「数据 → 对象」，
        /// 这里只做「读失败就说人话、读成功就进场」。
        /// 地图不重新生成 —— 存档里带着地形，重生成等于把玩家走过的路抹掉。
        /// </summary>
        private void ContinueRun()
        {
            Console.WriteLine();
            Console.WriteLine(">>> 继续游戏");

            SaveData data = SaveFile.Load();
            if (data == null)
            {
                // Load 内部已经打印过具体原因（无档/损坏/版本不符）
                Console.WriteLine("读取存档失败，已返回主菜单。\n");
                return;
            }

            Player p = new Player();
            // 地图在 Restorer 里用**种子重新生成**，所以它会连生成器一起交回来
            if (!SaveRestorer.TryRestore(data, p, out Room[][] map, out IsaacMazeGenerator tmg))
            {
                Console.WriteLine("存档内容无法还原，已返回主菜单。\n");
                return;
            }

            int row = Math.Clamp(data.Player.Row, 0, map.Length - 1);
            int col = Math.Clamp(data.Player.Col, 0, map[0].Length - 1);

            LostCompound.UI.LoadingAnimation.Play("恢复游戏进度", "正在读取存档", "正在恢复玩家属性", "正在重建地图", "正在加载背包", "正在初始化界面");
            Console.WriteLine($"已读取存档（{data.SavedAt}），种子 {data.Seed}。");
            p.ContinueGame(map, tmg, row, col);
            LostCompound.UI.LoadingAnimation.Play("返回主界面", "正在整理玩家档案", "正在初始化菜单");
        }

        private void StartNewRun()
        {
            Difficulty.StartRun(Difficulty.Current);
            Console.WriteLine();
            Console.WriteLine(">>> 开始游戏");
            Console.WriteLine();
            Console.WriteLine();
            // 第 1 层的环境**固定是熔岩瀑布**（Hyberty裁定 2026-11-01：不给选）。
            // 以前这里是「让玩家挑本层环境」，现在只有第 2 层起才会出现选择（见 Player.AdvanceLayer）；
            // 开局直接按 EnvironmentCatalog.FirstLayerEnv 建图。
            // ⚠️ 类型名必须写全 EnvType —— 环境类 LostCompound.MapEnvironment.LavaWaterfall
            //    与枚举成员同名，用简单名会产生二义性（CS0229）。
            EnvType envType = EnvironmentCatalog.FirstLayerEnv;
            Console.WriteLine("第 1 层：" + EnvironmentCatalog.NameOf(envType));
            // 摇一个本局**总种子**。整局的地图都由它派生：
            //   第 N 层的种子 = GameProgress.SeedForLayer(总种子, N)
            // 存档里存总种子 + 层数 + 当前层种子，读档时能重算出同一张图，
            // 而且继续往下打时第 N+1 层的种子也能算出来（不用把 100 格地形写进文件）。
            long seed = Random.Shared.NextInt64();
            if (LostCompound.UI.TerminalPlay.Enabled)
                seed = LostCompound.UI.TerminalPlay.Seed ?? seed;
            Console.WriteLine("本局种子：" + seed);

            // 本局总层数：普通 10-12、困难 7-11（Hyberty 2026-12-05 裁定按设计文档走）。
            // 以前是写死的 10，现在每局不一样 —— 所以必须存进存档，读档时照抄不能重摇。
            int lastLayer = GameProgress.RollLastLayer(Difficulty.Current);

            // 开新局 = 从第一层开始。上一局打到第几层都不该带进来
            //（读档路径不走这里，它用存档里记的层数，见 SaveRestorer）。
            GameProgress.StartRun(seed, lastLayer);
            Console.WriteLine("本局共 " + GameProgress.LastLayer + " 层。");

            // 地图尺寸随层数长大（GameProgress.MapSizeForLayer，第 1 层 7×7，第 10 层 13×13）。
            (int rows, int cols) = GameProgress.MapSizeForLayer(GameProgress.Layer);
            IsaacMazeGenerator tmg = new IsaacMazeGenerator(
                rows, cols, envType, GameProgress.LayerSeed, GameProgress.Layer);
            tmg.Generate();
            Room[][] map = tmg.Grid;
            Player p = new Player();
            LostCompound.UI.LoadingAnimation.Play("进入新游戏", "正在生成种子", "正在生成地图", "正在初始化环境", "正在初始化玩家", "正在准备界面");
            p.StartGame(map, tmg);
            LostCompound.UI.LoadingAnimation.Play("返回主界面", "正在整理玩家档案", "正在初始化菜单");
        }


        private void ConfirmExit()
        {
            Console.Write("确定退出？(y/n): ");
            // Console.ReadLine() 在输入流结束（管道关闭 / Ctrl+Z / 重定向）时返回 null，
            // 直接 .Trim() 会 NullReferenceException 崩掉整个程序。
            string line = (LostCompound.UI.TerminalPlay.ReadLine(LostCompound.UI.TerminalPlay.InputMode.Cancel) ?? "").Trim();
            if (string.Equals(line, "y", StringComparison.OrdinalIgnoreCase))
            {
                _running = false;
            }
            else
            {
                Console.WriteLine();
            }
        }

        /// <summary>
        /// 读一个菜单选项：非数字与超出 int 范围的输入都不会崩，会一直重问。
        /// 返回 <c>null</c> 表示**输入流已结束（EOF）**，调用方必须据此退出，不能再重问
        /// （ReadLine 之后每次都返回 null，重问就是空转）。
        ///
        /// ⚠️ 空行（<c>""</c>）不是 EOF：空行是玩家有意「重问」的语义，仍然 continue。
        /// 两者绝不能混为一谈 —— 见 <see cref="DebugMenu.ReadIntOrCancel"/>（那份把两者都当取消，
        /// 是因为它所在菜单的约定不同；这里按主菜单原有语义，只把 EOF 当退出理由）。
        /// </summary>
        private int? ReadChoice()
        {
            while (true)
            {
                Console.Write("请选择: ");
                // 同 ConfirmExit：ReadLine 在输入流结束时会返回 null，不能直接 .Trim()
                string line = LostCompound.UI.TerminalPlay.ReadLine();
                if (line == null)
                {
                    // EOF：把 null 交回调用方（Run / SelectEnvironment），由它决定怎么收场 ——
                    // 在这里自设 _running = false 会让「选择本层环境」这条路径也悄悄退出主菜单，
                    // 语义上说不通（那时玩家还没进游戏，取消的应该是开局）。
                    return null;
                }
                line = line.Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                // 用 TryParse 而不是 int.Parse：int.Parse 遇到超长数字会抛 OverflowException，
                // 和 Player.ReadInt 保持同一种写法。
                if (int.TryParse(line, out int choice))
                {
                    return choice;
                }
                Console.WriteLine("请输入数字。");
            }
        }
    }
}
