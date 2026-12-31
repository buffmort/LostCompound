// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment
{
    /// <summary>
    /// 铁剑（配方 1，ID 21）：装入武器槽时 +7 ATK。
    /// 合成材料：2 木头 + 2 金属。
    /// </summary>
    public sealed class IronSword(int count) : Sword(ItemIds.IronSword, "铁剑", count, IronSword.AtkBonus)
    {
        public override ItemType? Type => ItemType.IronSword;

        /// <summary>装备时提供的攻击力加成。</summary>
        public const double AtkBonus = 7;


        public override string DescribePassive() => "武器槽 +" + AtkBonus + " ATK";
    }
}
