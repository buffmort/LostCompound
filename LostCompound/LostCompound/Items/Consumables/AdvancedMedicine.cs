// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Materials;
using LostCompound.Tools;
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
    private const int UsesPerTablet = 2;
    private int _usesLeft = UsesPerTablet;
    internal int UsesLeft => _usesLeft;
    private const double Recovery = Medicine.HealAmount * Medicine.UsesPerTablet * 0.6;
    internal double PreviewHeal(Player player) =>
        Math.Min(Recovery, player.BaseHp + (_usesLeft == UsesPerTablet ? 10 : 0) - player.Hp);
    public override ItemType? Type => ItemType.UniversalMedicine;

    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        if (_usesLeft == UsesPerTablet)
            player.GrowBaseHp(10, increaseCurrentHp: false);

        double healed = player.Heal(Recovery);
        int blocks = player.AddMedicineRadiationBlocks();
        Sulphur.ReduceDebuff(player, 1);
        if (--_usesLeft == 0)
        {
            Count--;
            _usesLeft = UsesPerTablet;
        }
        Console.WriteLine($"万能药恢复了 {healed:F1} 点生命，可再抵挡 {blocks} 次辐射。");
        return true;
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("万能药可以在战斗中使用。");
    public Dictionary<string, int> SaveState() => new() { ["usesLeft"] = _usesLeft, ["capacity"] = UsesPerTablet };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("usesLeft", out int uses))
            _usesLeft = uses == state.GetValueOrDefault("capacity", 3) ? UsesPerTablet : 1;
    }
}

public sealed class GoldenMedicine(int count) : Item(ItemIds.GoldenMedicine, "金药", 1, false, count), IUseable, IChangeable
{
    public const int Duration = 5;
    public const int HealPerTurn = 25;
    public static readonly int MaxHealthGrowthPerTurn = MedicineGrowth.MaxHp(2);
    public override ItemType? Type => ItemType.GoldenMedicine;

    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        Count--;
        player.GoldenMedicineTurns = Duration;
        Console.WriteLine($"金药将在接下来的 {Duration} 回合恢复生命。");
        return true;
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("金药可以在战斗中使用。");
}

public sealed class ReverseMedicine(int count) : Item(ItemIds.ReverseMedicine, "反药", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.ReverseMedicine;

    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        Count--;
        player.GrowBaseHp(-5);
        player.Hp = Math.Max(0, player.Hp * 0.8);
        player.ReverseMedicineTurns = 3;
        player.ReverseMedicinePending = true;
        Console.WriteLine($"反药生效，接下来 3 回合攻击伤害提高 {70 + GameProgress.Layer}%。");
        return true;
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("反药可以在战斗中使用。");
}

public sealed class GodPotion(int count) : Item(ItemIds.GodPotion, "神药", 99, true, count), IUseable, IChangeable
{
    public override ItemType? Type => ItemType.GodPotion;

    public bool Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return false;
        Count--;
        player.ApplyGodPotion();
        return true;
    }

    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("神药可以在战斗中使用。");
}
