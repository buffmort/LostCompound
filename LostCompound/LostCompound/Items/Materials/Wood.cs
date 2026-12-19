// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.MapEnvironment;
using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Materials
{
    public sealed class Wood(int count) : Item(ItemIds.Wood, "木头", 99, true, count), IItemState
    {
        public int Change { get; set; } = 3;

        public override ItemType? Type => ItemType.Wood;

        public bool HeatOneTurn()
        {
            if (--Change > 0)
            {
                Console.WriteLine($"再过 {Change} 个高温回合，1 个木头会变成木炭。");
                return false;
            }
            Count--;
            Change = 3;
            Console.WriteLine("1 个木头变成了木炭！");
            return true;
        }

        /// <summary>存档键名。**发布后不能改**（改了等于把旧存档里的倒计时清零）。</summary>
        private const string StateKeyChange = "change";

        /// <summary>木头要存的是「还有几回合被烤成炭」（<see cref="Change"/>）。</summary>
        public Dictionary<string, int> SaveState() => new() { [StateKeyChange] = Change };

        public void LoadState(IReadOnlyDictionary<string, int> state)
        {
            // 缺键 = 旧存档没这一项，保持构造时的默认值 3，不要当成 0
            // （当成 0 会让读档瞬间「木头变炭」）。
            if (state.TryGetValue(StateKeyChange, out int change))
            {
                // 夹到 [0, 3]：默认值 3 是寿命上限。
                // 负数会让 ShouldRemove 立刻成立（读档瞬间「木头变炭」），
                // 超过 3 则等于白送回合。
                Change = Math.Clamp(change, 0, 3);
            }
        }
    }
}
