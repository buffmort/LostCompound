// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Save;
using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables
{
    /// <summary>
    /// 镜子（ID 45，消耗品，堆叠 1）。
    ///
    /// 文档依据（DESIGN §9 第 45 行，Hyberty原话）：
    ///   「45 镜子 消耗 1 | 5 压缩沙瓶 + 白磷 + 玻璃罐 + 2 金属
    ///     使用效果：将自己的属性进行下列轮换(base轮换) str与atk / def与hp；
    ///     记录当前道具位置 将第 n 个道具数量变成第 n+1 个道具数量 最后一个与第一个交换；
    ///     提示: 你照了照镜子 你现在变成了(左旋或右旋各占1/2)-玩家名！」
    ///
    /// 三处裁定（DESIGN §11 第 7 条）：
    ///   ① 「左旋/右旋」**只是文案随机** —— 效果完全相同（两组对换没有方向之分，
    ///      所以那句左右旋不影响任何数值，只是让提示语读起来像在转身）。
    ///   ② 数量轮换超过堆叠上限时**夹到上限**（见 <see cref="Player.RotateInventoryCounts"/>），
    ///      这样非堆叠道具「Count 恒为 1」的不变量不会被破坏。
    ///   ③ 镜子**先把自己从背包移除，再轮换** —— 它不占位、也不会把数量转给别人。
    ///
    /// 为什么直接从背包移除自身，而不走 IChangeable 的收尸通路：
    ///   收尸发生在 Use 返回**之后**（OpenItems 里那句 RemoveConsumedItems），
    ///   而轮换必须发生在它之前 —— 否则镜子还占着格子，轮换会把别的道具的数量搬到镜子上，
    ///   然后镜子连同那个数量一起消失（数量凭空少了）。所以这里当场移除。
    /// </summary>
    public sealed class Mirror(int count) : Item(ItemIds.Mirror, "镜子", 1, false, count), IUseable, IOutsideBattleUsable
    {
        public override ItemType? Type => ItemType.Mirror;

        /// <summary>提示语里的「左旋 / 右旋」由 <see cref="Player.NextMirrorSide"/> 决定（Hyberty裁定交替）。</summary>
        public bool Use(Player p, List<Monster> m)
        {
            // ① 先把自己拿走（裁定③）。不从背包里移除的话，它会参与下面的数量轮换。
            p.RemoveInventoryItem(this);

            // ② 两组基础属性对换（裁定：只动 Base，Hp 超上限就夹住）。
            p.SwapBaseStats();

            // ③ 背包数量轮换（先快照再写，超上限夹住）。
            p.RotateInventoryCounts();

            // ④ 朝向：第一次随机，之后与上次相反（Hyberty裁定「若已经变为左旋则固定打印右旋」）。
            //    朝向会改变玩家的**本局显示名**（RunDisplayName → 「左旋-张三」），
            //    状态栏和之后的提示都用那个名字，所以这里不自己拼名字，直接问玩家。
            p.NextMirrorSide();
            Console.WriteLine("镜中人转过身来。你现在是" + p.RunDisplayName + "！");
            return true;
        }

        /// <summary>
        /// 战斗外使用时的解释 —— 实际上**走不到这里**：镜子实现了
        /// <see cref="IOutsideBattleUsable"/>，地图上选中它会直接执行并消耗掉。
        /// 留着这个实现只是为了满足 IUseable 的接口约定，文案也写成与事实一致的说法。
        /// </summary>
        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("镜子随时可以用。");
        }
    }
}
