// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables;

public sealed class Coffee(int count) : Item(ItemIds.Coffee, "咖啡", 99, true, count), IUseable, IChangeable, IConfirmableUse
{
    public override ItemType? Type => ItemType.Coffee;

    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        Count--;
        player.DrinkCoffee();
        return true;
    }

    public string ConfirmationMessage(Player player) => player.HasDrunkCoffee
        ? "警告：再次饮用会使当前生命减半，并留下永久猝死风险（每次开战前增加 0.5 个百分点，上限 5%）。确定饮用？"
        : null;

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("咖啡可以在战斗中饮用。");
}
