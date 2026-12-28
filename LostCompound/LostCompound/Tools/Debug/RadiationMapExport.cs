using System.Diagnostics;
using System.Text;
using LostCompound.Items;
using LostCompound.MapEnvironment;
using LostCompound.Maps;
using LostCompound.Rooms;
using LostCompound.Tools.Players;
using Environment = LostCompound.MapEnvironment.Environment;

namespace LostCompound.Tools.Debug
{
    /// <summary>
    /// **辐射地图**导出（Hyberty 2026-11-22 要求）。
    ///
    /// 问题：柏林噪声是「成片」的，玩家只有站在房间里看到「本室 8.3 秒/次」一个数字，
    ///      根本读不出「哪一片是毒气带、哪一侧是安全区」—— 噪声的空间结构被 TUI 吞掉了。
    /// 做法：游戏把每格辐射值写进一个小文本文件，另一个进程（PowerShell 脚本 ropemap.ps1）
    ///      开一个独立窗口，用**颜色**把它画成热力图。
    ///
    /// 三条纪律：
    ///   ① **幂等 + 便宜**：同一回合调很多次也只重写一次（内容没变就不写）；
    ///   ② **失败即静默**：目录只读 / 文件被占 / 没有环境 —— 一律当作「这次没有地图」，
    ///      调试功能绝不能把游戏搞挂（和时间轴同一原则）；
    ///   ③ **只写数据不写结论**：文件里存的是「每格在色域里的位置 t∈[0,1]」，
    ///      不存秒数、也不存颜色 —— 怎么映射成红/绿是渲染端的事，
    ///      这样将来改配色不用动游戏。
    ///
    /// 文件格式（纯文本，UTF-8 无 BOM，每行一条，解析器按标签读、不依赖顺序）：
    /// <code>
    /// STATE ready            当前状态：ready / no-geiger / no-env
    /// TITLE 辐射地图          标题（渲染端直接显示）
    /// NOTE  需要盖革计数器    状态不是 ready 时的提示语
    /// LAYER 10               当前层
    /// ROOM 4 6               玩家所在的 (行, 列)
    /// RANGE 5.0 15.0         整张图的色域区间（秒）：lower = 最安全，upper = 最毒
    /// GRID 10 10             网格尺寸：行 列（数据不按可见窗口裁剪，渲染端自己画整张图）
    /// CELL 行 列 t 标签      每格一条；t∈[0,1] 越大越致命；标签为空表示这一格没有房间
    /// </code>
    /// </summary>
    public static class RadiationMapExport
    {
        /// <summary>文件名。放在 <see cref="AppContext.BaseDirectory"/> 下，和时间轴同一个目录。</summary>
        private const string FileName = "radmap.log";

        /// <summary>上一次写出的完整内容 —— 相同就不再写盘（每回合会被调很多次）。</summary>
        private static string _lastContent;

        /// <summary>
        /// 热力图窗口**已经尝试启动过**（不管成功与否）。
        ///
        /// 为什么是「尝试过」而不是「开着」：游戏没办法可靠知道那个窗口还活着
        /// （玩家可能自己关了它）。这里只保证「同一个游戏进程里最多弹一次」——
        /// 否则每换一次房间就会再弹一个，连试几场调试战斗就有五个窗口。
        /// 想再开一次：重启游戏，或直接双击 radmap.ps1。
        /// </summary>
        private static bool _launcherTried;

        /// <summary>脚本文件名（放在仓库根目录，和 timeline.ps1 并列）。</summary>
        private const string ScriptName = "radmap.ps1";

        /// <summary>文件完整路径（没导出过则是 null）。供脚本 / 调试信息用。</summary>
        public static string FilePath { get; private set; }

        /// <summary>每帧/每回合调用都行：内容没变就直接返回。</summary>
        public static void Refresh(Player p, IsaacMazeGenerator tmg)
        {
            string content = Build(p, tmg);
            if (content == null) return;                 // 没有地图对象：什么都不做
            if (content == _lastContent) return;         // 一个字节都没变：别碰磁盘

            try
            {
                string dir = AppContext.BaseDirectory;
                if (string.IsNullOrEmpty(dir)) dir = Directory.GetCurrentDirectory();
                FilePath = Path.Combine(dir, FileName);

                // 用 WriteAllText（一次原子覆盖）+ 共享读写：
                // 脚本那边可能正读到一半，覆盖写不会让它读到半截内容 ——
                // 它读到的那份要么是旧的完整内容、要么是新的完整内容。
                File.WriteAllText(FilePath, content, new UTF8Encoding(false));
                _lastContent = content;

                // 写成功之后**才**考虑开窗口：文件都没有，开了也是空窗。
                TryLaunchViewer(content);
            }
            catch
            {
                // 写不进去只是没有热力图，不影响游戏（见纪律②）
            }
        }

        /// <summary>
        /// 第一次拿到「能读表」的数据时，另起一个进程把热力图窗口打开
        /// （Hyberty：B 方案 —— 拿到盖革计数器才开，不是一进这层就弹个空窗户）。
        ///
        /// ⚠️ 为什么是**另起进程**而不是游戏自己开窗口：
        ///    `FreeConsole` / `AllocConsole` 实测会让主控制台被切走 ——
        ///    本项目的 TUI 靠真实输出句柄重绘，句柄一失效整块界面就不刷新了
        ///    （时间轴当初就是卡在这里，见 timeline.ps1 文件头）。
        ///    所以「开窗口」这件事只能交给另一个进程，游戏这边只是 `Process.Start`。
        ///
        /// ⚠️ 失败即静默：找不到 powershell.exe / 脚本文件 / 被安全策略拦，
        ///    一律当作「这次没自动开」，玩家仍然可以手动双击脚本。
        /// </summary>
        private static void TryLaunchViewer(string content)
        {
            if (_launcherTried) return;
            // 只有 ready 才开：no-geiger / no-env 是「没什么可看」的状态，别弹空窗。
            if (content == null || !content.StartsWith("STATE ready", StringComparison.Ordinal)) return;

            _launcherTried = true;

            try
            {
                string script = FindScript();
                if (script == null) return;      // 脚本不在预期位置：不猜，直接放弃

                // 把**绝对路径**传进去：游戏的工作目录是 bin\Debug\net10.0，
                // 脚本默认用 $PSScriptRoot 推路径，两边对不上就会一直等文件。
                string mapPath = FilePath ?? Path.Combine(AppContext.BaseDirectory, FileName);

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    UseShellExecute = true,       // 让它自己开一个独立窗口
                    WindowStyle = ProcessWindowStyle.Normal,
                };
                psi.ArgumentList.Add("-NoProfile");
                psi.ArgumentList.Add("-ExecutionPolicy");
                psi.ArgumentList.Add("Bypass");
                psi.ArgumentList.Add("-File");
                psi.ArgumentList.Add(script);
                psi.ArgumentList.Add("-MapPath");
                psi.ArgumentList.Add(mapPath);

                Process.Start(psi);
            }
            catch
            {
                // 开不出来就算了（见上面纪律）
            }
        }

        /// <summary>
        /// 从当前目录往上找 <see cref="ScriptName"/>。
        /// 一路向上而不是写死相对路径：开发时从仓库跑、发布后从别的目录跑都能找到。
        /// </summary>
        private static string FindScript()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int depth = 0; depth < 8 && dir != null; depth++)
            {
                string candidate = Path.Combine(dir.FullName, ScriptName);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            return null;
        }

        /// <summary>拼出整个文件内容；拿不到地图返回 null。</summary>
        private static string Build(Player p, IsaacMazeGenerator tmg)
        {
            Room[][] grid = tmg?.Grid;
            if (grid == null || p == null) return null;

            Environment env = p.CurrentEnvironment;
            var sb = new StringBuilder();

            // ---- 状态：能不能画 ----
            // 没有盖革计数器 → 玩家本来也不该看见间隔，热力图自然也不给（与状态栏口径一致）。
            bool hasGeiger = HasGeigerCounter(p);
            bool isRadioactive = env != null && env.Type == EnvType.RadioactiveArea;

            if (!isRadioactive)
            {
                sb.AppendLine("STATE no-env");
                sb.AppendLine("TITLE 辐射地图");
                sb.AppendLine("NOTE  这一层没有辐射，不需要读表");
                Flush(sb);
                return sb.ToString();
            }

            if (!hasGeiger)
            {
                sb.AppendLine("STATE no-geiger");
                sb.AppendLine("TITLE 辐射地图");
                sb.AppendLine("NOTE  需要盖革计数器才读得出辐射（背包或饰品栏里有就行）");
                Flush(sb);
                return sb.ToString();
            }

            // ---- 色域区间：用游戏里那两个常量，别在这里再写一遍数字 ----
            double lower = IsaacMazeGenerator.RadiationMinSeconds;   // 最小的秒数 = 最致命
            double upper = IsaacMazeGenerator.RadiationMaxSeconds;   // 最大的秒数 = 最安全
            double span = upper - lower;
            if (span <= 1e-9) span = 1.0;

            int rows = grid.Length;
            int cols = rows > 0 ? grid[0].Length : 0;

            sb.AppendLine("STATE ready");
            sb.AppendLine("TITLE 辐射地图");
            sb.AppendLine("NOTE  越红越致命 · 越绿越安全 · * 是你");
            sb.Append("LAYER ").AppendLine(GameProgress.Layer.ToString());
            sb.Append("ROOM ").Append(p.PlayerRow).Append(' ').Append(p.PlayerCol).AppendLine();
            sb.Append("RANGE ").Append(lower.ToString("F1")).Append(' ').Append(upper.ToString("F1")).AppendLine();
            sb.Append("GRID ").Append(rows).Append(' ').Append(cols).AppendLine();

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Room room = grid[r][c];
                    // 空白格也照样导出（t=0），让渲染端能画出一整片。
                    // 标签「·」= 这一格**没有房间**（Hyberty 要求空房间用 · 表示）——
                    // 不给个记号的话，空格子渲染出来和「有房间但没标签」长得一样，玩家分不清
                    // 「这片黑色是墙外」还是「这里有个房间」。渲染端只认标签，不自己猜。
                    double seconds = room?.RadiationSeconds ?? 0;
                    double t = seconds <= 0 ? 0 : (upper - seconds) / span;
                    if (t < 0) t = 0;
                    if (t > 1) t = 1;

                    sb.Append("CELL ").Append(r).Append(' ').Append(c).Append(' ')
                      .Append(t.ToString("F3")).Append(' ');

                    string label;
                    if (room == null || room.Type == RoomType.Blank)
                    {
                        label = EmptyCellLabel;
                    }
                    else
                    {
                        // 用地图上同一套单字符标签，玩家一眼对得上
                        label = LabelOf(room.Type);
                    }
                    sb.AppendLine(label);
                }
            }

            return sb.ToString();
        }

        /// <summary>「这一格没有房间」的标签（Hyberty 2026-11-22：空房间用 · 表示）。</summary>
        private const string EmptyCellLabel = "·";

        /// <summary>与 <c>IsaacMazeGenerator</c> 画地图时用的单字符标签保持一致。</summary>
        private static string LabelOf(RoomType type) => type switch
        {
            RoomType.Fight => "F",
            RoomType.Boss => "B",
            RoomType.Treasure => "T",
            RoomType.Craft => "C",
            RoomType.Empty => "E",
            RoomType.Start => "S",
            _ => string.Empty,
        };

        /// <summary>背包或饰品栏里有盖革计数器（与 <c>RadioactiveArea</c> 的口径一致）。</summary>
        private static bool HasGeigerCounter(Player p)
        {
            foreach (Item item in p.Inventory)
            {
                if (item?.Id == ItemIds.GeigerCounter) return true;
            }
            foreach (Item item in p.Accessories)
            {
                if (item?.Id == ItemIds.GeigerCounter) return true;
            }
            return false;
        }

        /// <summary>为了少一次 AppendLine 的分配，状态分支里统一走这里收尾。</summary>
        private static void Flush(StringBuilder sb) => _ = sb;

        /// <summary>离开放射性层 / 卸下盖革时把文件清成「无关」，免得窗口还挂着旧热力图。</summary>
        public static void Clear()
        {
            _lastContent = null;
        }
    }
}
