using System.Text;

namespace LostCompound.Tools.Debug
{
    /// <summary>
    /// **战斗时间轴**：把「这一回合按什么顺序做了什么」实时写到一个日志文件。
    ///
    /// 为什么写文件，而不是自己再开一个控制台窗口（Hyberty 2026-11-21 定的 B 方案）：
    ///   实测过 FreeConsole + AllocConsole 这条路 —— 两个调用都"成功"，但
    ///   **主控制台会被立刻切走**：游戏主界面已经画在屏幕上的内容变成孤儿，
    ///   而后续所有绘制都跑到新窗口去了。本项目的 TUI 每一帧都靠 _raw 重绘全屏，
    ///   一旦那个句柄失效，主界面直接不刷新。
    ///
    ///   所以"另开窗口"必须由**另一个进程**来做，游戏这边只负责写文件。
    ///   跟读用游戏目录下的 timeline.ps1（或任何 tail 工具），主窗口零影响。
    ///
    /// 文件位置：exe 同目录的 timeline.log。每次开新的覆盖写（不追加），
    ///   否则调试时容易看到上一局的内容而误判。
    /// </summary>
    public static class TimelineWindow
    {
        /// <summary>是否启用。没启用时所有 Write 都只是一次布尔判断，开销可忽略。</summary>
        public static bool Enabled { get; private set; }

        /// <summary>日志文件完整路径（跟读脚本要用的话从这里拿）。</summary>
        public static string FilePath { get; private set; }

        private static StreamWriter _writer;
        private static readonly object _lock = new();

        /// <summary>
        /// 打开时间轴（新建 / 覆盖 timeline.log）。重复调用是安全的。
        ///
        /// 失败不报错也不崩：写文件失败（目录只读、被占用）只是没有时间轴，
        /// 决不能让一个调试功能把游戏搞挂。
        /// </summary>
        public static void Open()
        {
            lock (_lock)
            {
                if (Enabled) return;

                try
                {
                    string dir = AppContext.BaseDirectory;
                    if (string.IsNullOrEmpty(dir)) dir = Directory.GetCurrentDirectory();
                    FilePath = Path.Combine(dir, "timeline.log");

                    // 覆盖写 + 自动刷新：跟读脚本才能实时看到新行。
                    // 不加 BOM：BOM 会让某些 tail 工具把第一行显示成乱码。
                    //
                    // FileShare.ReadWrite 是必须的：默认的 FileShare.Read 会禁止别人写，
                    // 而跟读脚本用 ReadWrite 方式打开文件时会被拒绝 → 脚本报「文件被占用」。
                    // 两边都开放读写共享，谁也锁不住谁。
                    var stream = new FileStream(
                        FilePath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.ReadWrite);
                    _writer = new StreamWriter(stream, new UTF8Encoding(false))
                    {
                        AutoFlush = true,
                    };

                    Enabled = true;
                    _writer.WriteLine("=== LostCompound 战斗时间轴 ===");
                    _writer.WriteLine("（游戏主窗口在另一个控制台；这个文件由 timeline.ps1 跟读显示）");
                    _writer.WriteLine();
                }
                catch
                {
                    Enabled = false;
                    _writer = null;
                }
            }
        }

        /// <summary>关闭时间轴。游戏退出时调用 —— 不关的话最后几行可能没落盘。</summary>
        public static void Close()
        {
            lock (_lock)
            {
                if (!Enabled) return;

                try
                {
                    _writer?.WriteLine();
                    _writer?.WriteLine("=== 时间轴结束 ===");
                    _writer?.Flush();
                    _writer?.Dispose();
                }
                catch
                {
                    // 关不掉就算了，不值得报错
                }

                _writer = null;
                Enabled = false;
            }
        }

        /// <summary>写一行。没启用时什么都不做（不要退回写主窗口：那会把战斗日志刷满）。</summary>
        public static void Write(string line)
        {
            if (!Enabled) return;

            lock (_lock)
            {
                try
                {
                    _writer?.WriteLine(line);
                }
                catch
                {
                    // 磁盘满 / 文件被独占：停用，不再反复尝试
                    Enabled = false;
                }
            }
        }

        /// <summary>回合分隔。</summary>
        public static void WriteRound(int round)
        {
            if (!Enabled) return;
            Write("");
            Write("──────── 第 " + round + " 回合 ────────");
        }
    }
}
