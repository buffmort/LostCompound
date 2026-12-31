// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Buffs;
using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Items;
using LostCompound.Items.Capabilities;
using LostCompound.Buffs.Types;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables
{
    public sealed class GasBomb(int count) : Item(ItemIds.GasBomb, "毒气弹", 10, true, count), IUseable, IChangeable
    {
        public override ItemType? Type => ItemType.GasBomb;

        public static int BleedDamage => DifficultyValues.GasBombBleedDamage;
        public static int BleedTurns => DifficultyValues.GasBombBleedTurns;
        public static double SelfDamage => DifficultyValues.GasBombSelfDamage;

        public bool Use(Player p, List<Monster> m)
        {
            Console.WriteLine("毒气弹炸开了。");

            foreach (Monster monster in m)
            {
                if (!monster.IsAlive) continue;
                monster.TakeAoeDamage(DifficultyValues.GasBombHit);
                if (monster.IsAlive) monster.AddBuff(new BleedBuff(BleedDamage, BleedTurns));
            }

            p.TakeMechanicDamage(SelfDamage);
            Count -= 1;
            return true;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("毒气弹只能在战斗中使用！");
        }

        /// <summary>用光即移出背包（CONVENTIONS 2.4：Use 里扣了 Count 就必须实现 IChangeable）。</summary>
        public bool ShouldRemove() => Count == 0;

        public Item Become() => null;
    }
}
