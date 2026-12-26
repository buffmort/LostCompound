using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Buffs.Types;

public sealed class SuddenDeathRisk(int stacks) : Buff(stacks, Permanent, survivesBattleEnd: true)
{
    public const double ChancePerStack = 0.005;
    public override string Name => "猝死风险";
    public override int Id => BuffIds.SuddenDeathRisk;
    public override int MaxStacks => 10;
    public override bool IsDebuff => true;
    public override bool IsExpired => false;
    public double Chance => Math.Max(0, Stacks) * ChancePerStack;

    public override void OnBattleStart(Player owner)
    {
        AddStacks(1);
        Console.WriteLine($"你的心跳漏了一拍。（猝死概率 {Chance:P1}）");
        owner.RefreshBuffBoxPublic();
        if (Random.Shared.NextDouble() >= Chance) return;

        Console.WriteLine("你的心脏骤然停跳。你猝死了。");
        owner.Hp = 0;
    }

    public override string Describe() => $"{Chance:P1} / 5% · 永久";
    public override void OnTurnTick(Player owner) { }
    public override void OnTurnTick(Monster owner) { }
}
