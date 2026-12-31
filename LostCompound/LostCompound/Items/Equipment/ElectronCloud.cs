// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class ElectronCloud(int count) : Item(ItemIds.ElectronCloud, "电子云", 1, false, count), IEquippable, IItemState, IDamageReduction
{
    internal int Electrons { get; set; } = 3;
    internal int Protons { get; set; } = 3;
    internal int Hybrid { get; set; }
    internal int LockTurns { get; set; }
    internal double CisHp { get; set; }
    internal int Charge => Protons - Electrons;
    internal bool IsTrans => Hybrid == 5;
    internal bool IsCis => Hybrid == 4;
    public override ItemType? Type => ItemType.ElectronCloud;
    public bool IsActive(Player player) => player.Accessories.Contains(this);
    public double DamageReductionRatio(Player player) => Electrons * 0.20 / ParticleLimit;
    public void ApplyPassive(PassiveStats stats)
    {
        stats.Atk += Math.Max(0, Charge) * 2 + (Hybrid == 1 ? Electrons * 2 : 0);
        stats.Def += Math.Max(0, -Charge) + (Hybrid == 3 ? Electrons : IsTrans ? Electrons / 2.0 : 0);
        if (IsCis)
        {
            stats.Atk += Electrons / 2.0;
            stats.FinalStrengthBonus += Electrons / 10.0;
        }
    }
    public string DescribePassive() => $"电子 {Electrons} / 质子 {Protons} / 价态 {Charge}，杂化 {HybridName}";
    public string DescribeTacticalInfo(Player player) =>
        $"电子云：电子 {Electrons} / 质子 {Protons}\n价态 {Charge} · 杂化 {HybridName}";
    internal string HybridName => Hybrid switch { 1 => "sp", 2 => "sp²", 3 => "sp³", 4 => "dsp² 顺", 5 => "dsp² 反", 6 => "dsp³", _ => "未杂化" };
    private const int ParticleLimit = 30;
    internal bool CanCollect => Electrons < ParticleLimit || Protons < ParticleLimit;

    internal void Collect()
    {
        Electrons = Math.Min(ParticleLimit, Electrons + 1);
        Protons = Math.Min(ParticleLimit, Protons + 1);
    }

    internal void ApplyTurn(Player player, List<LostCompound.Monsters.Monster> monsters)
    {
        if (LockTurns > 0) LockTurns--;
        UpdateCis(player.Hp);
        switch (Hybrid)
        {
            case 2: player.AddShield(0.6 * Electrons); break;
            case 5: player.Heal(0.3 * Electrons); break;
            case 6 when Electrons > 0 && Protons > 0:
                double damage = 1.5 * Electrons;
                Electrons--;
                Protons--;
                foreach (var monster in monsters.Where(m => m.IsAlive))
                    monster.TakePenetratingDamage(damage);
                break;
        }
    }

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
        Electrons = Math.Clamp(state.GetValueOrDefault("electrons"), 0, ParticleLimit);
        Protons = Math.Clamp(state.GetValueOrDefault("protons"), 0, ParticleLimit);
        Hybrid = Math.Clamp(state.GetValueOrDefault("hybrid"), 0, 6);
        LockTurns = Math.Clamp(state.GetValueOrDefault("lock"), 0, 3);
        CisHp = Math.Max(0, state.GetValueOrDefault("cisHp")) / 100.0;
    }
}
