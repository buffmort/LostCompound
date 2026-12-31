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

        public bool Use(Player p, List<Monster> m)
        {
            int choice = p.SelectTarget(m);
            if (choice == -1) return false;
            Console.WriteLine("你掷出白磷。");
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
            return true;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("白磷只能在战斗中使用。");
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
