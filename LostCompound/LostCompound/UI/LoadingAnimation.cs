namespace LostCompound.UI;

/// <summary>短暂的场景过渡动画，统一在控制台原始输出上绘制。</summary>
internal static class LoadingAnimation
{
    private const int BarWidth = 20;
    private static readonly int[] ProgressStops = [0, 15, 40, 65, 90, 100];
    private const int MinDurationMs = 1000;
    private const int MaxDurationMs = 1500;

    internal static void Play(string title, params string[] stages)
        => PlayCore(title, false, stages);

    internal static void PlayCentered(string title, params string[] stages)
        => PlayCore(title, true, stages);

    private static void PlayCore(string title, bool centered, string[] stages)
    {
        if (TerminalPlay.Enabled || Console.IsOutputRedirected) return;

        int remainingMs = Random.Shared.Next(MinDurationMs, MaxDurationMs + 1);
        if (centered) Console.Write("\u001b[2J\u001b[H\u001b[?25l");
        else Console.WriteLine(title);
        try
        {
            for (int i = 0; i < ProgressStops.Length; i++)
            {
                int percent = ProgressStops[i];
                int filled = BarWidth * percent / 100;
                string bar = new string('━', filled) + new string('─', BarWidth - filled);
                string stage = i == ProgressStops.Length - 1 ? "就绪"
                    : stages.Length == 0 ? "正在初始化" : stages[Math.Min(i, stages.Length - 1)];
                if (centered)
                {
                    int row = Math.Max(2, Console.WindowHeight / 2);
                    WriteCentered(row - 1, title);
                    WriteCentered(row, $"{bar}  {percent,3}%");
                    WriteCentered(row + 1, stage);
                }
                else Console.Write($"\r  {TerminalPalette.Paint(bar, TerminalPalette.Tone.Accent)}  {percent,3}%  {stage}\u001b[K");
                int remainingPauses = ProgressStops.Length - 1 - i;
                if (remainingPauses == 0) continue;

                int pauseMs = remainingPauses == 1 ? remainingMs
                    : Random.Shared.Next(remainingMs / (remainingPauses * 2),
                        remainingMs * 3 / (remainingPauses * 2) + 1);
                Thread.Sleep(pauseMs);
                remainingMs -= pauseMs;
            }
        }
        finally
        {
            if (centered) Console.Write("\u001b[2J\u001b[H\u001b[?25h");
            else Console.WriteLine();
        }
    }

    private static void WriteCentered(int row, string text)
    {
        int width = ConsoleScreen.DisplayWidth(text);
        int column = Math.Max(1, (Console.WindowWidth - width) / 2 + 1);
        Console.Write($"\u001b[{row};1H\u001b[2K\u001b[{row};{column}H{text}");
    }
}
