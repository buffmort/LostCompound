// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Consumables;

namespace LostCompound.Items.Containers
{
    /// <summary>罐装热硫与散装热硫共用战斗效果，密封保存时不会冷却。</summary>
    public sealed class HeatSulphurCan(int count)
        : HotSulphurItem(ItemIds.HeatSulphurCan, "热硫罐", 5, count)
    {
        public override ItemType? Type => ItemType.HeatSulphurCan;

        public override bool ShouldRemove() => Count <= 0;
    }
}
