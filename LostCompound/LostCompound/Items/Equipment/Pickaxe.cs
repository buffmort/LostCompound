// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Monsters.Boss;
using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;

using LostCompound.Tools.Players;
using LostCompound.MapEnvironment;

namespace LostCompound.Items.Equipment
{
    /// <summary>
    /// 镐子（配方 1，ID 12）：工具，20 耐久。
    /// 用途（文档）：逃离(1) / 采掘(2) / 打破二叉树（直接损坏，地图重置）。
    ///
    /// 现状：采掘(2) 已接上 —— 在可开采的环境（<see cref="LostCompound.MapEnvironment.Environment.CanMine"/>）
    /// 走 <see cref="Mining.Mine"/>，不在可开采环境里不消耗耐久。
    /// 破窗阶段连续两回合使用，成功时消耗 1 点耐久。
    /// TODO 打破二叉树：需要二叉树地图（尚未实现），届时本道具要能直接损坏并触发地图重置。
    /// </summary>
    public sealed class Pickaxe(int count) : Item(ItemIds.Pickaxe, "镐子", 1, false, count), IUseable, IChangeable, IItemState, IOutsideBattleUsable
    {
        public override ItemType? Type => ItemType.Pickaxe;

        /// <summary>剩余耐久（文档：20 耐久）。</summary>
        public int Durability { get; private set; } = 20;

        /// <summary>采掘一次消耗的耐久（设计文档第九章：采掘(2)）。</summary>
        private const int MineDurabilityCost = 2;
        private const int WindowDurabilityCost = 1;

        public bool Use(Player p, List<Monster> m)
        {
            if (Durability <= 0)
            {
                Console.WriteLine("镐子已经损坏了。");
                return false;
            }

            Hyberty hyberty = m.OfType<Hyberty>().FirstOrDefault(boss => boss.IsAlive);
            if (hyberty != null)
            {
                if (hyberty.TryBreakWindow(p, out bool acted)) Durability -= WindowDurabilityCost;
                return acted;
            }

            // 可开采的环境才动手：这里问的是环境自己的能力（CanMine），不是写死的类型判断 ——
            // 将来矿洞(5.4) 的矿道、放射性区域(5.6) 覆写 CanMine 之后，本方法不用改
            if (p.CurrentEnvironment?.CanMine(p) != true)
            {
                Console.WriteLine("这里没有可开采的矿脉。");
                // 没东西可挖：不扣耐久，玩家可以留着到矿洞/水淹洞穴再用
                return false;
            }

            Durability -= MineDurabilityCost;
            Console.WriteLine("你挥镐开采。剩余耐久 " + Durability);

            // 产物规则集中在 Tools.Mining（文档 5.4：3-5 个矿物，全类别随机，10% 放射矿；
            // 放射性区域 §5.6 困难档 1-3 个 —— 由 DifficultyValues 控制），
            // 这里只负责「谁挖」和「代价是多少」。
            List<Item> ores = p.CurrentEnvironment.Type == EnvType.Mine
                ? Mining.Mine()
                : Mining.Mine(DifficultyValues.MineMinCount, DifficultyValues.MineMaxCount);
            foreach (Item ore in ores)
            {
                p.AddItem(ore);
            }

            // 挖完让环境消耗掉这一次的矿源（放射性区域：一间房一条矿脉，挖完就没了）。
            // 放在产出之后：万一 AddItem 抛异常，矿脉不会被白白吃掉。
            p.CurrentEnvironment?.ConsumeOreVein(p);
            return true;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("镐子只能在战斗中使用！");
        }

        /// <summary>耐久归零即损坏。</summary>
        public bool ShouldRemove() => Durability <= 0;

        public Item Become() => null;

        /// <summary>存档键名。**发布后不能改**。</summary>
        private const string StateKeyDurability = "durability";

        /// <summary>镐子要存的是剩余耐久（否则读档后一把快坏的镐子会变回满耐久）。</summary>
        public Dictionary<string, int> SaveState() => new() { [StateKeyDurability] = Durability };

        public void LoadState(IReadOnlyDictionary<string, int> state)
        {
            // 缺键 = 旧存档没这一项，保持构造时的默认值（20），不要当成 0
            // （当成 0 会让读档瞬间「镐子坏了」）。
            if (state.TryGetValue(StateKeyDurability, out int durability))
            {
                // 夹到 [0, 20]（构造时的默认值）：改过的存档能写进 999 耐久
                Durability = Math.Clamp(durability, 0, 20);
            }
        }
    }
}
