using LostCompound.Items;
using LostCompound.Items.Capabilities;
using LostCompound.MapEnvironment;
using LostCompound.Save;
using LostCompound.UI;

namespace LostCompound.Tools.Launch;

internal static class DiscoveryMenu
{
    internal static void Show()
    {
        ProfileData profile = Profile.Current;
        while (true)
        {
            Console.WriteLine("=== 图鉴 ===");
            Console.WriteLine($"1. 怪物（{profile.DiscoveredMonsters.Count}）");
            Console.WriteLine($"2. 道具（{profile.DiscoveredItems.Count}）");
            Console.WriteLine($"3. 地形（{profile.DiscoveredEnvironments.Count}）");
            Console.WriteLine("0. 返回");
            string choice = TerminalPlay.ReadLine(TerminalPlay.InputMode.ZeroBack);
            if (choice == null || choice.Trim() == "0") return;

            switch (choice.Trim())
            {
                case "1":
                    ShowEntries("怪物 · 初次遭遇属性", profile.DiscoveredMonsters.Values
                        .OrderBy(entry => entry.FirstLayer).ThenBy(entry => entry.Name)
                        .Select(entry => $"{entry.Name} · {RankName(entry.Rank)} · 第 {entry.FirstLayer} 层 · HP {entry.Hp:F1} 打 {entry.DisplayDamage:0.#} DEF {entry.Def:F1}"));
                    break;
                case "2":
                    ShowEntries("道具", ItemFactory.All.Where(entry => profile.DiscoveredItems.Contains(entry.Id))
                        .OrderBy(entry => entry.Id).Select(entry => DescribeItem(entry.Create(1))));
                    break;
                case "3":
                    ShowEntries("地形", EnvironmentCatalog.All.Where(entry => profile.DiscoveredEnvironments.Contains(entry.Type))
                        .Select(entry => entry.Name));
                    break;
                default:
                    Console.WriteLine("请选择 0–3。");
                    break;
            }
        }
    }

    private static string RankName(string rank) => rank switch
    {
        "Boss" => "首领",
        "Elite" => "精英",
        _ => "普通"
    };

    private static string DescribeItem(Item item)
    {
        string description = $"{item.Id}. {item.Name} · 堆叠上限 {item.MaxStack}";
        if (item is IEquippable equipment) return $"{description} · {equipment.DescribePassive()}";
        if (item is IOutsideBattleUsable) return $"{description} · 战斗外可使用";
        if (item is IUseable) return $"{description} · 战斗中可使用";
        return description;
    }

    private static void ShowEntries(string title, IEnumerable<string> entries)
    {
        Console.WriteLine($"=== {title} ===");
        string[] lines = entries.ToArray();
        if (lines.Length == 0) Console.WriteLine("尚无发现。");
        foreach (string line in lines) Console.WriteLine(line);
        Console.WriteLine("按回车返回图鉴。");
        TerminalPlay.ReadLine(TerminalPlay.InputMode.ZeroBack);
    }
}
