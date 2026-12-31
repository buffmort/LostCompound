// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables;

public sealed class HybertyDrop(int count) : Item(ItemIds.HybertyDrop, "Hyberty 掉落物", 99, true, count)
{
    public override ItemType? Type => ItemType.HybertyDrop;
}

public sealed class VariableI(int count) : Item(ItemIds.VariableI, "变量 i", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.VariableI;
    public bool Use(Player player, List<Monster> monsters) => player.TransformInventoryItem(this, false);
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("变量 i 可以在战斗中使用。");
}

public sealed class Dice(int count) : Item(ItemIds.Dice, "骰子", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.Dice;
    public bool Use(Player player, List<Monster> monsters) => player.TransformInventoryItem(this, true);
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("骰子可以在战斗中使用。");
}

public sealed class LoopPump(int count) : Item(ItemIds.LoopPump, "循环泵", 1, false, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.LoopPump;
    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        if (player.LoopPumpActive)
        {
            Console.WriteLine("循环泵已经启动。");
            return false;
        }
        Count--;
        player.LoopPumpActive = true;
        player.ClampLoopPumpInventory();
        Console.WriteLine("循环泵启动。战斗胜利后恢复基础道具及配方 0、1 的库存，高级道具照常消耗。");
        return true;
    }
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("循环泵可以在战斗中启动。");
}

public sealed class NullItem(int count) : Item(ItemIds.NullItem, "null", int.MaxValue, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.NullItem;
    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        Count--;
        player.ApplyNullEffect(monsters, Random.Shared.Next(8));
        return true;
    }
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("null 可以在战斗中使用。");
}
