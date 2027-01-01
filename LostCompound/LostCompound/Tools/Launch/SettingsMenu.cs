using LostCompound.Save;
using LostCompound.UI;

namespace LostCompound.Tools.Launch;

internal static class SettingsMenu
{
    private static string Label(DisplaySpeed speed) => speed switch
    {
        DisplaySpeed.Fast => "快速",
        DisplaySpeed.Instant => "瞬间",
        DisplaySpeed.Slow => "慢速",
        _ => "正常"
    };

    private static DisplaySpeed Next(DisplaySpeed speed) => speed switch
    {
        DisplaySpeed.Normal => DisplaySpeed.Fast,
        DisplaySpeed.Fast => DisplaySpeed.Instant,
        DisplaySpeed.Instant => DisplaySpeed.Slow,
        _ => DisplaySpeed.Normal
    };

    private static string State(bool enabled) => enabled ? "开启" : "关闭";

    internal static void Show()
    {
        while (true)
        {
            var settings = Profile.Current.Settings;
            if (TerminalPlay.Interactive) Console.Write("\u001b[2J\u001b[H");
            TerminalPalette.MenuHeading("设置", "LostCompound");
            TerminalPalette.MenuRow(1, "战斗速度", value: Label(settings.BattleSpeed));
            TerminalPalette.MenuRow(2, "剧情速度", value: Label(settings.DialogueSpeed));
            TerminalPalette.MenuRow(3, "伤害预览", value: State(settings.DamagePreview));
            TerminalPalette.MenuRow(4, "颜色高亮", value: State(settings.Highlight));
            TerminalPalette.MenuRow(5, "快捷栏", value: State(settings.ShowQuickSlots));
            TerminalPalette.MenuRow(6, "单键操作", value: State(settings.SingleKey));
            Console.WriteLine();
            TerminalPalette.MenuRow(7, "恢复默认设置");
            TerminalPalette.MenuRow(0, "返回");
            Console.Write("\n  > ");
            string choice = TerminalPlay.ReadLine(TerminalPlay.InputMode.ZeroBack)?.Trim();
            if (TerminalPlay.Interactive) Console.WriteLine();
            switch (choice)
            {
                case null or "0": return;
                case "1": settings.BattleSpeed = Next(settings.BattleSpeed); break;
                case "2": settings.DialogueSpeed = Next(settings.DialogueSpeed); break;
                case "3": settings.DamagePreview = !settings.DamagePreview; break;
                case "4": settings.Highlight = !settings.Highlight; break;
                case "5": settings.ShowQuickSlots = !settings.ShowQuickSlots; break;
                case "6": settings.SingleKey = !settings.SingleKey; break;
                case "7": Profile.Current.Settings = new(); break;
                default: continue;
            }
            Profile.Save();
        }
    }
}
