// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class RadiationSword(int count) : Item(ItemIds.RadiationSword, "辐射剑", 1, false, count), IEquippable, IItemState
{
    internal int ExposureTurns { get; set; }
    public override ItemType? Type => ItemType.RadiationSword;
    public void ApplyPassive(Player player)
    {
        if (!player.Accessories.Contains(this)) return;
        player.Atk += 20;
    }
    public string DescribePassive() => "饰品栏 +20 ATK、+3 STR，持续辐射伤害";
    public Dictionary<string, int> SaveState() => new() { ["exposureTurns"] = ExposureTurns };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("exposureTurns", out int turns)) ExposureTurns = Math.Clamp(turns, 0, 1);
    }
}

public sealed class HybertyVariable(int count) : Item(ItemIds.HybertyVariable, "Hyberty 变量", 1, false, count), IEquippable, IItemState
{
    internal int BonusDefense { get; set; }
    internal int Turns { get; set; }
    public override ItemType? Type => ItemType.HybertyVariable;
    public void ApplyPassive(Player player)
    {
        if (player.Accessories.Contains(this)) player.Def += 10 + BonusDefense;
    }
    internal double Reduction(Player player) =>
        Math.Clamp(0.05 + Math.Floor(Math.Max(0, player.BaseHp - 100) / 10) * 0.01, 0, 0.5);
    public string DescribePassive() => $"饰品栏 +{10 + BonusDefense} DEF，随击杀与回合成长";
    public string DescribeTacticalInfo(Player player) =>
        $"Hyberty 变量：DEF +{10 + BonusDefense}\n减伤 {Reduction(player):P0} · 成长 {Turns}/3";
    public Dictionary<string, int> SaveState() => new() { ["defense"] = BonusDefense, ["turns"] = Turns };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("defense", out int defense)) BonusDefense = Math.Max(0, defense);
        if (state.TryGetValue("turns", out int turns)) Turns = Math.Clamp(turns, 0, 2);
    }
}

public sealed class RhythmString(int count) : Item(ItemIds.RhythmString, "节奏琴弦", 1, false, count), IEquippable
{
    public override ItemType? Type => ItemType.RhythmString;
    public void ApplyPassive(Player player) { }
    public string DescribePassive() => "饰品栏：连续攻击和受伤提高攻击伤害，每回合承受斐波那契真伤";
}
