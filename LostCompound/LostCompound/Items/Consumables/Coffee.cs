// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables;

public sealed class Coffee(int count) : Item(ItemIds.Coffee, "咖啡", 1, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.Coffee;

    public void Use(Player player, List<Monster> monsters)
    {
        Count--;
        player.DrinkCoffee();
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("咖啡可以在战斗中饮用。");
}
