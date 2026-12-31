using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Buffs.Types;

// 每格记录未来一个回合应扣的总量。新伤害不会延长旧伤的分摊周期。
public sealed class ChainArmorDelay : Buff
{
    public const double ImmediateRatio = 0.3;
    private const int Duration = 4;
    private readonly double[] _due = new double[Duration];
    public override int Id => BuffIds.ChainArmorDelay;
    public override string Name => "锁子甲·缓伤";

    public ChainArmorDelay(double deferred) : base(1, Duration)
    {
        Array.Fill(_due, deferred / Duration);
    }

    public override void MergeFrom(Buff other)
    {
        var incoming = (ChainArmorDelay)other;
        for (int i = 0; i < Duration; i++) _due[i] += incoming._due[i];
        AddTurns(Duration - RemainingTurns);
    }

    public override string Describe() => $"下回合扣 {_due[0]:F1}，待扣 {_due.Sum():F1}，{RemainingTurnsText}";

    public override void OnTurnTick(Player owner)
    {
        double damage = _due[0];
        Array.Copy(_due, 1, _due, 0, Duration - 1);
        _due[^1] = 0;
        ConsumeTurn();
        Console.WriteLine("锁子甲结算缓伤。");
        owner.TakeMechanicDamage(damage);
    }

    public override void OnTurnTick(Monster owner) { }
}
