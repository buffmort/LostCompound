// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables
{
    /// <summary>硫酸在可采矿处提取金属，产量由当前地图管理。</summary>
    public sealed class SulfuricAcid(int count) : Item(ItemIds.SulfuricAcid, "硫酸", 10, true, count), IUseable, IChangeable, IOutsideBattleUsable
    {
        public override ItemType? Type => ItemType.SulfuricAcid;

        public bool Use(Player p, List<Monster> m)
        {
            Item ore = p.CurrentEnvironment?.MineOreWithAcid(p);
            if (ore == null)
            {
                Console.WriteLine("这里没有可供硫酸提取的金属。");
                return false;
            }

            Console.WriteLine("你将硫酸倒进岩缝，提取出金属。");
            p.AddItem(ore);
            Count--;
            return true;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("在可采矿的位置使用硫酸，可以提取金属。");
        }

        public bool ShouldRemove() => Count == 0;

        public Item Become() => null;
    }
}
