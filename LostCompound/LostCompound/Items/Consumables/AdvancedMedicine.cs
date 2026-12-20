// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Buffs.Types;
using LostCompound.Buffs;
using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables;

public sealed class UniversalMedicine(int count) : Item(ItemIds.UniversalMedicine, "万能药", 5, true, count), IUseable, IChangeable, IItemState
{
    private const int UsesPerTablet = 3;
    private int _usesLeft = UsesPerTablet;
    public override ItemType? Type => ItemType.UniversalMedicine;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        if (_usesLeft == UsesPerTablet)
        {
            player.GrowBaseStr(0.5);
            player.GrowBaseAtk(10);
            player.GrowBaseHp(10);
        }

        player.Heal(player.BaseHp);
        foreach (BleedBuff bleed in player.Buffs.OfType<BleedBuff>()) bleed.RemoveStacks(5);
        player.AddSkipTurn(1);
        if (--_usesLeft == 0)
        {
            Count--;
            _usesLeft = UsesPerTablet;
        }
        Console.WriteLine("万能药让你恢复了全部生命。下一回合需要休息。");
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("万能药可以在战斗中使用。");
    public Dictionary<string, int> SaveState() => new() { ["usesLeft"] = _usesLeft };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("usesLeft", out int uses)) _usesLeft = Math.Clamp(uses, 1, UsesPerTablet);
    }
}

public sealed class GoldenMedicine(int count) : Item(ItemIds.GoldenMedicine, "金药", 1, false, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.GoldenMedicine;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        Count--;
        player.GoldenMedicineTurns = 10;
        Console.WriteLine("金药将在接下来的 10 回合恢复生命。");
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("金药可以在战斗中使用。");
}

public sealed class DivisionOperator(int count) : Item(ItemIds.DivisionOperator, "除法运算符", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.DivisionOperator;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        var targets = monsters.Where(monster => monster.IsAlive && monster.Rank != MonsterRank.Boss).ToList();
        if (targets.Count == 0)
        {
            Console.WriteLine("场上没有可以被除法运算符影响的敌人。");
            return;
        }
        Count--;
        foreach (Monster monster in targets)
        {
            monster.Hp /= 2;
            Console.WriteLine($"{monster.Name} 的生命减半，剩余 {monster.Hp:F1}。");
        }
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("除法运算符可以在战斗中使用。");
}

public sealed class ReverseMedicine(int count) : Item(ItemIds.ReverseMedicine, "反药", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.ReverseMedicine;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        Count--;
        player.GrowBaseHp(-5);
        player.Hp = Math.Max(0, player.Hp * 0.8);
        player.ReverseMedicineActive = true;
        Console.WriteLine("反药降低了你的生命，但之后的攻击会更强。");
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("反药可以在战斗中使用。");
}

public sealed class GodPotion(int count) : Item(ItemIds.GodPotion, "神药", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.GodPotion;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        Count--;
        player.GrowBaseStr(3);
        player.GrowBaseAtk(10);
        player.GrowBaseHp(15);
        player.Heal(30);
        player.AddBuff(new Sharpen(1, Buff.Permanent));
        player.AddBuff(new ExtraTurn(1, Buff.Permanent));
        Console.WriteLine("神药提升了你的属性，并给予锐化和额外行动。");
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("神药可以在战斗中使用。");
}
