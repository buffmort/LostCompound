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
    public sealed class RedPhosphorus(int count) : Item(ItemIds.RedPhosphorus, "红磷", 99, true, count), IUseable, IChangeable
    {
        public override ItemType? Type => ItemType.RedPhosphorus;

        public void Use(Player p, List<Monster> m)
        {
            int bleedDamage = DifficultyValues.RedPhosphorusBleedDamage;
            int bleedTurns = DifficultyValues.RedPhosphorusBleedTurns;
            Console.WriteLine("你点燃了红磷。");
            Console.WriteLine("烟雾弥漫开来。");
            foreach (Monster monsters in m)
            {
                if (!monsters.IsAlive) continue;
                monsters.AddBuff(new BleedBuff(bleedDamage, bleedTurns));
                monsters.OnElementalHit(DamageElement.Phosphorus);   // 红磷同属磷系
            }
            Console.WriteLine("所有敌人开始流血，持续 " + bleedTurns + " 回合，每回合 " + bleedDamage + " 点伤害。");
            p.AddShield(DifficultyValues.RedPhosphorusShield);
            Console.WriteLine($"烟雾掩护了你！你获得了 {DifficultyValues.RedPhosphorusShield} 点护盾");

            Count -= 1;
        }

        public void ExplainBattleOnly(Player p)
        {
            Console.WriteLine("红磷只能在战斗中使用。");
        }

        /// <summary>用光即移出背包。</summary>
        public bool ShouldRemove() => Count == 0;

        public Item Become() => null;
    }
}
