// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Tools;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Capabilities
{
    public interface IUseable
    {
        /// <summary>已实际发动才返回 true。取消或条件不满足不扣行动，也不记录使用。</summary>
        bool Use(Player p, List<Monster> m);
        void ExplainBattleOnly(Player p);
    }
}
