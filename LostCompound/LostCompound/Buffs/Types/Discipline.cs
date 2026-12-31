using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Buffs.Types;

public sealed class Discipline(int layer) : Buff(1, Buff.Permanent)
{
    public override int Id => BuffIds.Discipline;
    public override string Name => "处分";
    public override bool IsDebuff => true;
    public override double DefenseFactor => 1 - layer / 10.0;
    public override double DamageFactor => 1 + 10 * Vulnerability.PerStack;
    public override string Describe() => $"本场受伤 ×{DamageFactor:0.00}，DEF ×{DefenseFactor:0.0}";
    public override void OnTurnTick(Player owner) { }
    public override void OnTurnTick(Monster owner) { }
}
