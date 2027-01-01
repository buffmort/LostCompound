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

    internal static void DiscardDelayInput()
    {
        if (Enabled || Console.IsInputRedirected) return;
        // 清掉停顿时积压的按键，包括回车，避免误选下一项。
        while (Console.KeyAvailable) Console.ReadKey(intercept: true);
    }

    internal enum InputMode { Line, Battle, Map, Target, Back, ZeroBack, Cancel, Selection }
    internal const int QuickStart = 1001;
    internal const string QuickKeys = "QFG";

    internal static bool IsBack(ConsoleKey key) => key is ConsoleKey.Backspace or ConsoleKey.Escape or ConsoleKey.X;

    // 输入框为空时退格返回，有内容时仍然逐字删除。
    private static string ReadMenuLine(string back, bool debugNumber = false)
    {
        var output = LogRegionWriter.RealOut ?? Console.Out;
        string value = debugNumber ? "1" : "";
        if (debugNumber) output.Write(value);
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (SingleKey && back is "0" or "-1" && key.Key == ConsoleKey.X) return back;
            if (SingleKey && back is "0" or "-1" && key.Key == ConsoleKey.Z && value.Length > 0) return value;
            if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.Backspace && value.Length == 0)) return back;
            if (key.Key == ConsoleKey.Enter) return value;
            if (key.Key == ConsoleKey.Backspace && value.Length > 0)
            {
                value = value[..^1];
                output.Write("\b \b");
                if (debugNumber && value.Length == 0) return null;
            }
            else if (value.Length < 12 && key.KeyChar is >= ' ' and <= '~' &&
                     (!debugNumber || char.IsAsciiDigit(key.KeyChar)))
            {
                value += key.KeyChar;
                output.Write(key.KeyChar);
                if (debugNumber && value.Length == 3) return value;
            }
        }
    }

    internal static bool Interactive => !Enabled && !Console.IsInputRedirected && !Console.IsOutputRedirected;
    internal static bool SingleKey => Interactive && Save.Profile.Current.Settings.SingleKey;
    internal static string WeaponKey => SingleKey ? "E" : "12";


    private static string ReadCommand(InputMode mode, Func<ConsoleKey, string> navigate = null)
    {
        if (!Interactive || mode == InputMode.Line) return Console.ReadLine();
        if (mode == InputMode.Cancel) return ReadMenuLine("");
        if (mode is InputMode.Back or InputMode.ZeroBack)
            return ReadMenuLine(mode == InputMode.Back ? "-1" : "0");
        if (!SingleKey)
        {
            if (mode == InputMode.Target) return ReadMenuLine("-1");
            string line = Console.ReadLine();
            int slot = line?.Length == 1 ? QuickKeys.IndexOf(char.ToUpperInvariant(line[0])) : -1;
            if (slot >= 0) return (QuickStart + slot).ToString();
            return line;
        }
        bool minus = false;
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (navigate != null)
            {
                string choice = navigate(key.Key);
                if (choice == "") { minus = false; continue; }
                if (choice != null) return choice;
            }
            if (minus && key.KeyChar == '1') return "-1";
            minus = mode is InputMode.Map or InputMode.Selection && key.KeyChar == '-';
            if (key.KeyChar == '/')
            {
                Console.WriteLine("输入完整编号，按回车确认。");
                string command = ReadMenuLine(null);
                if (command == null) continue;
                return command;
            }
            if (mode is InputMode.Battle or InputMode.Map && Tools.Debug.DebugState.Enabled && key.KeyChar == '1')
            {
                // 1 同时是操作键和调试编号前缀，等到第三位或回车。
                string number = ReadMenuLine(null, debugNumber: true);
                if (number == null) continue;
                return number;
            }
            if (mode is InputMode.Battle or InputMode.Map && Tools.Debug.DebugState.Enabled && key.Key == ConsoleKey.Spacebar) return "1";
            if (char.IsAsciiDigit(key.KeyChar)) return key.KeyChar.ToString();
            if (mode == InputMode.Selection) continue;
            if (mode == InputMode.Target)
            {
                if (IsBack(key.Key)) return "-1";
                continue;
            }
            int slot = QuickKeys.IndexOf(char.ToUpperInvariant(key.KeyChar));
            if (slot >= 0) return (QuickStart + slot).ToString();
            if (key.Key == ConsoleKey.E) return "12";
            if (mode != InputMode.Map) continue;
            switch (key.Key)
            {
                case ConsoleKey.W: case ConsoleKey.UpArrow: return "W";
                case ConsoleKey.S: case ConsoleKey.DownArrow: return "S";
                case ConsoleKey.A: case ConsoleKey.LeftArrow: return "A";
                case ConsoleKey.D: case ConsoleKey.RightArrow: return "D";
                case ConsoleKey.R: return "10";
                case ConsoleKey.M: return "11";
                case ConsoleKey.N: return "-1";
            }
        }
    }

    internal static string ReadLine() => ReadLine(InputMode.Line);

    internal static string ReadLine(InputMode mode) => ReadWithKeys(mode, null);

    internal static string ReadWithKeys(InputMode mode, Func<ConsoleKey, string> navigate)
    {
        if (Enabled) Console.WriteLine("[INPUT]");
        PlaytestRecorder.Record("INPUT_WAIT", null);
        string line = ReadCommand(mode, navigate);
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

