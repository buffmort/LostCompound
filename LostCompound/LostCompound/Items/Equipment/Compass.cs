using LostCompound.Items.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class Compass(int count) : Item(ItemIds.Compass, "罗盘", 1, false, count), IEquippable, IMapRevealSource
{
    public override ItemType? Type => ItemType.Compass;
    public void ApplyPassive(Player player) { }
    public string DescribePassive() => "背包或饰品栏：揭示整张地图";
}
