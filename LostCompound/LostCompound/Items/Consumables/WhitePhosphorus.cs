// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Buffs;
using LostCompound.Items;
using LostCompound.Items.Capabilities;
using LostCompound.Buffs.Types;

using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables
{
    public sealed class WhitePhosphorus(int count) : Item(ItemIds.WhitePhosphorus, "白磷", 99, true, count), IUseable, IChangeable
    {
        public override ItemType? Type => ItemType.WhitePhosphorus;

        public void Use(Player p, List<Monster> m)
        {
            Console.WriteLine("====你使用了白磷!====");
            int choice = p.SelectTarget(m);
            if (choice == -1)
            {
                Console.WriteLine("你输入了错误的序号 跳过");
                return;   // 修复：原先缺少 return，会继续执行下面的 m[-1] 导致越界崩溃
            }
            Monster target = m[choice];
            target.TakeDamage(DifficultyValues.WhitePhosphorusHit);
            if (target.IsAlive)
            {
                target.AddBuff(new BleedBuff(DifficultyValues.WhitePhosphorusDot, DifficultyValues.WhitePhosphorusDotTurns));
                target.OnElementalHit(DamageElement.Phosphorus);
            }

            foreach (Monster monster in m)
            {
                if (monster == target || !monster.IsAlive) continue;
                monster.TakeAoeDamage(DifficultyValues.WhitePhosphorusSplash);
                if (monster.IsAlive) monster.OnElementalHit(DamageElement.Phosphorus);
            }
            Count -= 1;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("你不能单独用他!");
        }

        public bool ShouldRemove()
        {
            return Count == 0;
        }

        public Item Become()
        {
            return null;
        }
    }
}
