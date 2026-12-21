// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class ElectronCloud(int count) : Item(ItemIds.ElectronCloud, "电子云", 1, false, count), IEquippable, IItemState
{
    internal int Electrons { get; set; }
    internal int Protons { get; set; }
    internal int Hybrid { get; set; }
    internal int LockTurns { get; set; }
    internal double CisHp { get; set; }
    internal int Charge => Protons - Electrons;
    internal bool IsTrans => Hybrid == 5;
    internal bool IsCis => Hybrid == 4;
    public override ItemType? Type => ItemType.ElectronCloud;
    public void ApplyPassive(Player player)
    {
        if (!player.Accessories.Contains(this)) return;
        player.Atk += Math.Max(0, Charge) * 2 + (Hybrid == 1 ? Electrons / 2 * 2 : 0);
        player.Def += Math.Max(0, -Charge) + (Hybrid == 3 ? Electrons / 2.0 : IsTrans ? Electrons : 0);
        if (IsCis) player.Atk += Electrons;
    }
    public string DescribePassive() => $"电子 {Electrons} / 质子 {Protons} / 价态 {Charge}，杂化 {HybridName}";
    public string DescribeTacticalInfo(Player player) =>
        $"电子云：电子 {Electrons} / 质子 {Protons}\n价态 {Charge} · 杂化 {HybridName}";
    internal string HybridName => Hybrid switch { 1 => "sp", 2 => "sp²", 3 => "sp³", 4 => "dsp² 顺", 5 => "dsp² 反", 6 => "dsp³", _ => "未杂化" };
    internal void SetHybrid(int choice, double hp)
    {
        if (LockTurns > 0) return;
        Hybrid = choice == 4 && IsCis ? 5 : choice;
        if (IsCis) CisHp = hp;
        if (IsTrans) LockTurns = 3;
    }
    internal void UpdateCis(double hp)
    {
        if (IsCis && hp < CisHp * 2 / 3)
        {
            Hybrid = 5;
            LockTurns = 3;
        }
    }
    public Dictionary<string, int> SaveState() => new()
    {
        ["electrons"] = Electrons, ["protons"] = Protons, ["hybrid"] = Hybrid,
        ["lock"] = LockTurns, ["cisHp"] = (int)Math.Clamp(Math.Round(CisHp * 100), 0, int.MaxValue)
    };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        Electrons = Math.Max(0, state.GetValueOrDefault("electrons"));
        Protons = Math.Max(0, state.GetValueOrDefault("protons"));
        Hybrid = Math.Clamp(state.GetValueOrDefault("hybrid"), 0, 6);
        LockTurns = Math.Clamp(state.GetValueOrDefault("lock"), 0, 3);
        CisHp = Math.Max(0, state.GetValueOrDefault("cisHp")) / 100.0;
    }
}
