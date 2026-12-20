// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class UnfinishedScaleArmor(int count) : Item(ItemIds.UnfinishedScaleArmor, "未完成鳞甲", 1, false, count), IUseable, IOutsideBattleUsable, IChangeable, IItemState
{
    private int _progress;
    public override ItemType? Type => ItemType.UnfinishedScaleArmor;
    public override string ToString() => $"未完成鳞甲({_progress}/3)";
    public void Use(Player player, List<Monster> monsters)
    {
        if (_progress < 3) _progress++;
        Console.WriteLine($"鳞甲加工进度 {_progress}/3。");
    }
    public void ExplainBattleOnly(Player player) => Console.WriteLine("使用它可以加工鳞甲。");
    public bool ShouldRemove() => _progress >= 3;
    public Item Become() => new ScaleArmor(1);
    public Dictionary<string, int> SaveState() => new() { ["progress"] = _progress };
    public void LoadState(IReadOnlyDictionary<string, int> state) =>
        _progress = Math.Clamp(state.GetValueOrDefault("progress"), 0, 3);
}

public sealed class ScaleArmor(int count) : Item(ItemIds.ScaleArmor, "鳞甲", 1, false, count), IUseable, IOutsideBattleUsable, IChangeable, IItemState
{
    private int _progress;
    public override ItemType? Type => ItemType.ScaleArmor;
    public override string ToString() => $"鳞甲({_progress}/3)";
    public void Use(Player player, List<Monster> monsters)
    {
        if (_progress >= 3) return;
        if (_progress == 2)
        {
            List<Item> extraScales = player.Inventory.Where(item => item is ScaleArmor && !ReferenceEquals(item, this)).Take(2).ToList();
            if (extraScales.Count < 2)
            {
                Console.WriteLine("最后一步还需要另两件鳞甲，才能把鳞片连成锁链。");
                return;
            }
            foreach (Item scale in extraScales) player.RemoveInventoryItemAt(player.Inventory.IndexOf(scale));
        }
        _progress++;
        Console.WriteLine($"锁链加工进度 {_progress}/3。");
    }
    public void ExplainBattleOnly(Player player) => Console.WriteLine("使用它可以加工锁链。");
    public bool ShouldRemove() => _progress >= 3;
    public Item Become() => new ChainLink(1);
    public Dictionary<string, int> SaveState() => new() { ["progress"] = _progress };
    public void LoadState(IReadOnlyDictionary<string, int> state) =>
        _progress = Math.Clamp(state.GetValueOrDefault("progress"), 0, 3);
}

public sealed class ChainLink(int count) : Item(ItemIds.ChainLink, "锁链", 1, false, count)
{
    public override ItemType? Type => ItemType.ChainLink;
}

public sealed class ChainArmor(int count) : Item(ItemIds.ChainArmor, "锁子甲", 1, false, count), IEquippable
{
    public override ItemType? Type => ItemType.ChainArmor;
    public void ApplyPassive(Player player) => player.Def += 20;
    public string DescribePassive() => "+20 DEF，每回合恢复 5 HP";
}
