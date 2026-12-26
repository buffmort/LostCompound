// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.UI;

internal static class TerminalPlay
{
    internal static long? Seed { get; } =
        long.TryParse(System.Environment.GetEnvironmentVariable("LOSTCOMPOUND_TERMINAL_SEED"), out long seed)
            ? seed
            : null;

    internal static string SaveDirectory { get; } =
        System.Environment.GetEnvironmentVariable("LOSTCOMPOUND_TERMINAL_SAVE") is { Length: > 0 } path
            ? Path.GetFullPath(path)
            : null;

    internal static bool Enabled => SaveDirectory != null;

    internal static string ReadLine()
    {
        if (Enabled) Console.WriteLine("[INPUT]");
        PlaytestRecorder.Record("INPUT_WAIT", null);
        string line = Console.ReadLine();
        PlaytestRecorder.Record("INPUT", line);
        return line;
    }

    internal static bool Report(string category, string text)
    {
        PlaytestRecorder.Record(category, text);
        if (!Enabled) return false;
        Console.WriteLine($"[{category}] {text}");
        return true;
    }
}

