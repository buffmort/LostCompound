// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Capabilities
{
    /// <summary>每次属性重算独立收集，最终结算顺序与饰品排列无关。</summary>
    public sealed class PassiveStats(double baseStrength)
    {
        public double BaseStrength { get; } = baseStrength;
        public double Atk { get; set; }
        public double Def { get; set; }
        public double Str { get; set; }
        public double StrengthFloor { get; set; } = double.NegativeInfinity;
        public double FinalStrengthBonus { get; set; }
    }

    public interface IEquippable : ITacticalInfoProvider
    {
        // 饰品栏优先，同类物品只有第一件有效实例参与结算。
        bool IsActive(Player player) => true;
        void ApplyPassive(PassiveStats stats) { }

        /// <summary>给玩家看的一行效果说明，用于列表展示。</summary>
        string DescribePassive();

        string ITacticalInfoProvider.DescribeTacticalInfo(Player player) =>
            this is Item item ? $"{item.Name}：{DescribePassive()}" : DescribePassive();
    }
}
