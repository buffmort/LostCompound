// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class RadiationSword(int count) : Sword(ItemIds.RadiationSword, "辐射剑", count, 20)
{
    internal int ExposureTurns { get; set; }
    public override ItemType? Type => ItemType.RadiationSword;
    public override void ApplyPassive(PassiveStats stats)
    {
        base.ApplyPassive(stats);
        stats.Str += 3;
    }
    public override string DescribePassive() => "武器槽 +20 ATK、+3 STR，持续辐射伤害";
    public override Dictionary<string, int> SaveState()
    {
        var state = base.SaveState();
        state["exposureTurns"] = ExposureTurns;
        return state;
    }
    public override void LoadState(IReadOnlyDictionary<string, int> state)
    {
        base.LoadState(state);
        if (state.TryGetValue("exposureTurns", out int turns)) ExposureTurns = Math.Clamp(turns, 0, 1);
    }
}

public sealed class HybertyVariable(int count) : Item(ItemIds.HybertyVariable, "Hyberty 变量", 1, false, count), IEquippable, IItemState, IDamageReduction
{
    internal int BonusDefense { get; private set; }
    internal void GrowDefense() => BonusDefense = Math.Min(30, BonusDefense + 1);
    internal int Turns { get; set; }
    public override ItemType? Type => ItemType.HybertyVariable;
    public bool IsActive(Player player) => player.Accessories.Contains(this);
    public void ApplyPassive(PassiveStats stats) => stats.Def += 10 + BonusDefense;
    public double DamageReductionRatio(Player player) => Reduction(player);
    internal double Reduction(Player player) =>
        Math.Clamp(0.05 + Math.Floor(Math.Max(0, player.BaseHp - 100) / 10) * 0.01, 0, 0.5);
    public string DescribePassive() => $"饰品栏 +{10 + BonusDefense} DEF，随击杀与回合成长";
    public string DescribeTacticalInfo(Player player) =>
        $"Hyberty 变量：DEF +{10 + BonusDefense}\n减伤 {Reduction(player):P0} · 成长 {Turns}/3";
    public Dictionary<string, int> SaveState() => new() { ["defense"] = BonusDefense, ["turns"] = Turns };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("defense", out int defense)) BonusDefense = Math.Clamp(defense, 0, 30);
        if (state.TryGetValue("turns", out int turns)) Turns = Math.Clamp(turns, 0, 2);
    }
}

public sealed class RhythmString(int count) : Item(ItemIds.RhythmString, "节奏琴弦", 1, false, count), IEquippable
{
    public override ItemType? Type => ItemType.RhythmString;
    public string DescribePassive() => "饰品栏：连续攻击和受伤提高攻击伤害，每回合承受斐波那契真伤";
}
