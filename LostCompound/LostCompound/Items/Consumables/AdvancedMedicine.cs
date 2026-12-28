// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Buffs.Types;
using LostCompound.Buffs;
using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Consumables;

internal static class MedicineGrowth
{
    internal static int MaxHp(int baseGain) => (int)Math.Ceiling(baseGain * 0.75);
}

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
            player.GrowBaseStr(0.25);
            player.GrowBaseAtk(5);
            player.GrowBaseHp(MedicineGrowth.MaxHp(5));
        }

        double previousHp = player.Hp;
        player.Heal(player.BaseHp * 0.5);
        foreach (BleedBuff bleed in player.Buffs.OfType<BleedBuff>()) bleed.RemoveStacks(3);
        player.AddSkipTurn(1);
        if (--_usesLeft == 0)
        {
            Count--;
            _usesLeft = UsesPerTablet;
        }
        Console.WriteLine($"万能药恢复了 {player.Hp - previousHp:F1} 点生命。下回合无法行动。");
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
    public const int Duration = 5;
    public const int HealPerTurn = 20;
    public static readonly int MaxHealthGrowthPerTurn = MedicineGrowth.MaxHp(2);
    public override ItemType? Type => ItemType.GoldenMedicine;

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        Count--;
        player.GoldenMedicineTurns = Duration;
        Console.WriteLine($"金药将在接下来的 {Duration} 回合恢复生命。");
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("金药可以在战斗中使用。");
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
        player.ApplyGodPotion();
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("神药可以在战斗中使用。");
}
