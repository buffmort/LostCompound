// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class UnfinishedScaleArmor(int count) : Item(ItemIds.UnfinishedScaleArmor, "未完成鳞甲", 1, false, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.UnfinishedScaleArmor;
    public bool Use(Player player, List<Monster> monsters)
    {
        Count = 0;
        Console.WriteLine("鳞甲加工完成。");
        return true;
    }
    public void ExplainBattleOnly(Player player) => Console.WriteLine("在战斗中加工一次，制成鳞甲。");
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => new ScaleArmor(1);
}

public sealed class ScaleArmor(int count) : Item(ItemIds.ScaleArmor, "鳞甲", 1, false, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.ScaleArmor;
    public bool Use(Player player, List<Monster> monsters)
    {
        var extra = player.Inventory.OfType<ScaleArmor>()
            .Where(item => item != this && item.Count > 0).Take(2).ToList();
        if (extra.Count < 2)
        {
            Console.WriteLine("还需要两件鳞甲才能制成锁链。");
            return false;
        }
        foreach (var scale in extra) player.RemoveInventoryItemAt(player.Inventory.IndexOf(scale));
        Count = 0;
        Console.WriteLine("三件鳞甲已连成锁链。");
        return true;
    }
    public void ExplainBattleOnly(Player player) => Console.WriteLine("在战斗中用三件鳞甲加工一次，制成锁链。");
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => new ChainLink(1);
}

public sealed class ChainLink(int count) : Item(ItemIds.ChainLink, "锁链", 1, false, count)
{
    public override ItemType? Type => ItemType.ChainLink;
}

public sealed class ChainArmor(int count) : Item(ItemIds.ChainArmor, "锁子甲", 1, false, count), IEquippable
{
    public override ItemType? Type => ItemType.ChainArmor;
    public void ApplyPassive(PassiveStats stats) => stats.Def += 20;
    public string DescribePassive() => "+20 DEF，盾后伤害立即承受 30%，其余 70% 分 4 回合承受，可叠加";
}
