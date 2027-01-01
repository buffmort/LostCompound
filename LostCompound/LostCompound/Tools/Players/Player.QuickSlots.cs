using LostCompound.Items;
using LostCompound.Items.Capabilities;
using LostCompound.Items.Consumables;
using LostCompound.UI;

namespace LostCompound.Tools.Players;

public partial class Player
{
    internal int[] QuickSlots { get; } = new int[TerminalPlay.QuickKeys.Length];
    private int _bagCursor;

    internal void RestoreQuickSlots(int[] saved)
    {
        Array.Clear(QuickSlots);
        if (saved == null) return;
        for (int i = 0; i < Math.Min(saved.Length, QuickSlots.Length); i++)
            if (ItemFactory.IsKnown(saved[i])) QuickSlots[i] = saved[i];
    }

    private string SlotLabel(int slot)
    {
        int id = QuickSlots[slot];
        string key = $"[{TerminalPlay.QuickKeys[slot]}]";
        if (id == 0) return key + "—";
        int count = Inventory.Where(item => item.Id == id && !item.Contaminated).Sum(item => item.Count);
        return $"{key}{ItemFactory.NameOf(id)}×{count}";
    }

    private string QuickSlotLine() => TerminalPlay.Interactive && Save.Profile.Current.Settings.ShowQuickSlots
        ? string.Join("  ", Enumerable.Range(0, QuickSlots.Length)
            .Where(slot => QuickSlots[slot] != 0).Select(SlotLabel)) : "";

    private string ToggleQuickSlot(int slot, Item item)
    {
        if (item is not IUseable) return "只能绑定能直接使用的道具。";
        int old = Array.IndexOf(QuickSlots, item.Id);
        if (old >= 0) QuickSlots[old] = 0;
        if (old != slot) QuickSlots[slot] = item.Id;
        return SlotLabel(slot);
    }

    private int ReadBagNumber()
    {
        if (!TerminalPlay.Interactive) return ReadInt("选择道具");
        while (true)
        {
            Console.WriteLine("选择道具 · Q/F/G 加编号绑定或解绑");
            string input = TerminalPlay.ReadLine(TerminalPlay.InputMode.Back)?.Trim();
            if (input == null) { _inputClosed = true; return -1; }
            if (int.TryParse(input, out int choice)) return choice;
            int slot = input.Length > 1 ? TerminalPlay.QuickKeys.IndexOf(char.ToUpperInvariant(input[0])) : -1;
            if (slot >= 0 && int.TryParse(input[1..], out int index) && index >= 0 && index < Inventory.Count)
                Console.WriteLine(ToggleQuickSlot(slot, Inventory[index]));
            else Console.WriteLine("请从列表中选择道具。");
        }
    }

    private int QuickIndex(int slot)
    {
        int id = QuickSlots[slot];
        int index = Inventory.FindIndex(item => item.Id == id && item.Count > 0 && !item.Contaminated);
        if (index < 0)
            Console.WriteLine(id == 0 ? "在背包中选中道具，按 Q、F 或 G 绑定。" : $"{ItemFactory.NameOf(id)} 暂无可用库存。");
        return index;
    }

    private string BagDetail(Item item, bool battle)
    {
        if (item.Contaminated) return "被污染，战斗结束后可用";
        if (item is IEquippable gear) return gear.DescribePassive();
        if (item is not IUseable) return "不能直接使用";
        if (!battle && item is not IOutsideBattleUsable) return "仅限战斗中使用";
        if (item is Medicine medicine)
            return $"预计回复 {Math.Min(Medicine.HealAmount, BaseHp - Hp):0.#} HP · 本颗剩 {medicine.Durability}/{Medicine.UsesPerTablet} 次";
        if (item is UniversalMedicine pill)
            return $"预计回复 {pill.PreviewHeal(this):0.#} HP · 本颗剩 {pill.UsesLeft}/2 次";
        return "可使用";
    }

    private int BrowseBag(bool battle)
    {
        if (Inventory.Count == 0)
        {
            Console.WriteLine("背包是空的。");
            return -1;
        }
        string note = null;
        while (Inventory.Count > 0)
        {
            int count = Inventory.Count;
            _bagCursor = Math.Clamp(_bagCursor, 0, count - 1);
            int height = _screen?.LogRows ?? 15;
            int size = Math.Clamp(height - 5, 1, 10);
            int start = _bagCursor / size * size;
            var item = Inventory[_bagCursor];
            var rows = new List<string>();
            if (height >= 5) rows.Add($"容量  {count}/{InventoryCapacity}    页  {start / size + 1}/{(count + size - 1) / size}");
            for (int i = start; i < Math.Min(start + size, count); i++)
            {
                var entry = Inventory[i];
                int slot = Array.IndexOf(QuickSlots, entry.Id);
                string binding = slot < 0 ? "" : $" [{TerminalPlay.QuickKeys[slot]}]";
                string status = entry.Contaminated ? " 污染" : entry is not IUseable ? " ·" :
                    !battle && entry is not IOutsideBattleUsable ? " 仅战斗" : "";
                int gap = Math.Max(1, 14 - ConsoleScreen.DisplayWidth(entry.Name));
                rows.Add($"{(i == _bagCursor ? ">" : " ")} {i,2}  {entry.Name}{new string(' ', gap)}×{entry.Count,-3}{binding}{status}");
            }
            if (height >= 3) rows.Add(note ?? BagDetail(item, battle));
            if (height >= 4) rows.Add("↑↓ 选择  Z 使用  X 返回  Del 丢弃");
            string footer = height >= 4 ? "Q/F/G 绑定或解绑" : "↑↓ Z使用 X返回 Del丢弃 QFG绑定";
            if (height >= 4 && count > size) footer += "  ·  PgUp/PgDn 翻页";
            if (height == 1) { ClearLog(); Console.WriteLine(rows[0]); }
            else if (_screen != null) _screen.ShowRecordPage(rows.Select(ConsoleScreen.LogRow.Full), footer);
            else Console.WriteLine(string.Join("\n", rows) + "\n" + footer);
            note = null;
            var key = Console.ReadKey(intercept: true);
            int slotIndex = TerminalPlay.QuickKeys.IndexOf(char.ToUpperInvariant(key.KeyChar));
            if (slotIndex >= 0)
            {
                note = ToggleQuickSlot(slotIndex, item);
                continue;
            }
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: _bagCursor = (_bagCursor + count - 1) % count; break;
                case ConsoleKey.DownArrow: _bagCursor = (_bagCursor + 1) % count; break;
                case ConsoleKey.LeftArrow:
                case ConsoleKey.PageUp: _bagCursor = Math.Max(0, _bagCursor - size); break;
                case ConsoleKey.RightArrow:
                case ConsoleKey.PageDown: _bagCursor = Math.Min(count - 1, _bagCursor + size); break;
                case ConsoleKey.X:
                case ConsoleKey.Backspace:
                case ConsoleKey.Escape: ClearLog(); return -1;
                case ConsoleKey.Delete:
                    ClearLog();
                    Console.WriteLine($"丢弃 {item.Name} ×{item.Count}");
                    DiscardAt(_bagCursor);
                    return -1;
                case ConsoleKey.Z:
                case ConsoleKey.Spacebar:
                    if (item.Contaminated || item is not IUseable || (!battle && item is not IOutsideBattleUsable))
                    {
                        note = item.Contaminated ? "被污染，暂时无法使用。" :
                            item is IUseable ? "仅限战斗中使用。" : "该道具无法直接使用。";
                        break;
                    }
                    return _bagCursor;
            }
        }
        return -1;
    }
}
