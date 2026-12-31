// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables
{
    /// <summary>
    /// 普通药每片可用三次，只恢复当前生命。
    /// </summary>
    public sealed class Medicine(int count) : Item(ItemIds.Medicine, "药", 5, true, count), IUseable, IChangeable, IItemState, IOutsideBattleUsable
    {
        public override ItemType? Type => ItemType.Medicine;

        /// <summary>一颗药的可用次数。</summary>
        public const int UsesPerTablet = 3;

        /// <summary>每次使用回复的血量。</summary>
        public const double HealAmount = 15;

        /// <summary>当前这颗药剩下的可用次数。</summary>
        public int Durability { get; private set; } = UsesPerTablet;

        public bool Use(Player p, List<Monster> m)
        {
            if (Durability <= 0)
            {
                // 防御：正常路径下耐久归零时 ShouldRemove 已经把它移出背包，
                // 走到这里说明有别的调用点绕过了收尸 —— 提示而不是白扣次数。
                Console.WriteLine("这颗药已经用完了。");
                return false;
            }

            double previousHp = p.Hp;

            p.Heal(HealAmount);
            // ⚠️ 这里**不能**顺手刷新状态栏：Player.RefreshStatus() 是 private，
            //   而本项目没有「给道具用的公开刷新入口」。加一个 public 方法属于改 public API
            //   （CONVENTIONS 1.2「先问」），所以不做。
            //   影响：本回合左侧状态栏的血量要等下一次刷新才更新 —— 下一回合开头的
            //   OnTurnStart（RecomputeStats + RefreshStatus）、或怪物打中你时的 TakeDamage
            //   都会刷到新值，所以最多滞后一个动作，且下面这行日志已经把新血量打出来了。

            Durability -= 1;
            Console.WriteLine($"服下药片：恢复 {p.Hp - previousHp:F1}" +
                              " 点生命（当前 " + p.Hp.ToString("F1") + "/" + p.BaseHp.ToString("F1") +
                              "，本片还可用 " + Durability + " 次）");

            if (Durability <= 0)
            {
                // 这一颗用完了：从堆叠里扣掉一颗，并把耐久重置给下一颗。
                // 继续用 Count 计价（而不是直接整叠移除）是为了让「堆叠 5」真的等于「5 颗药」。
                Count -= 1;
                Durability = UsesPerTablet;
            }
            return true;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("药只能在战斗中使用！");
        }

        /// <summary>整叠用光才移出背包；耐久归零在 <see cref="Use"/> 里已经换成「扣掉一颗」。</summary>
        public bool ShouldRemove() => Count == 0;

        public Item Become() => null;

        /// <summary>存档键名。**发布后不能改**。</summary>
        private const string StateKeyDurability = "durability";

        /// <summary>
        /// 药要存的是「当前这颗还剩几次」（<see cref="Durability"/>）。
        /// 注意 `Count`（还剩几颗）由 <see cref="Item"/> 基类统一保存，这里不重复存 ——
        /// 两处都存就会出现「当前颗的耐久与颗数互相矛盾」的存档。
        /// </summary>
        public Dictionary<string, int> SaveState() => new() { [StateKeyDurability] = Durability };

        public void LoadState(IReadOnlyDictionary<string, int> state)
        {
            // 缺键 = 旧存档没这一项，保持构造时的默认值（<see cref="UsesPerTablet"/>）
            if (state.TryGetValue(StateKeyDurability, out int durability))
            {
                // 夹到 [0, UsesPerTablet]：改过的存档能写进负数或 99 次
                Durability = Math.Clamp(durability, 0, UsesPerTablet);
            }
        }
    }
}
