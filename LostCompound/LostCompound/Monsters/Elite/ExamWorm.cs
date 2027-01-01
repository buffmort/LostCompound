using LostCompound.Buffs;
using LostCompound.Buffs.Types;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Elite;

public sealed class ExamWorm : Monster
{
    internal override StrikePreview PreviewStrike(Player p) =>
        PlannedOption is 0 or 2 ? new(Damage) : default;

    private readonly Sharpen _sharpen = new(0, Buff.Permanent);
    public override MonsterRank Rank => MonsterRank.Elite;
    public override double EliteGrowthPerLayer => Difficulty.IsHard ? 0.05 : 0.10;
    protected override string DeathMessage => $"{Name}倒下了。手里的笔还在动。";

    public ExamWorm()
    {
        Type = MonsterType.ExamWorm;
        Name = "做题蠕虫";
        Hp = Difficulty.IsHard ? 20 : 30;
        Def = 5;
        Damage = 10;
    }

    public override void PlanIntent(Player p)
    {
        SetPlannedOption(RollIndex(4));
        Damage = (PlannedOption == 2 ? 5 : 10) + _sharpen.AtkBonus;
    }

    public override string IntentText() => PlannedOption switch
    {
        0 => $"打 {Damage:0}",
        1 => "做题",
        2 => $"打 {Damage:0} + 盾 5",
        _ => "0"
    };

    public override void OnMonsterTurn(Player p)
    {
        switch (TakePlannedOption(4))
        {
            case 0:
                Console.WriteLine($"{Name}把试卷甩到了你的脸上！");
                Attack(p);
                break;
            case 1:
                Study();
                break;
            case 2:
                Console.WriteLine($"{Name}一边做题，一边用书包挡住了自己。");
                Attack(p);
                AddShield(5);
                break;
            case 3:
                Console.WriteLine($"{Name}他累的昏倒了。");
                if (BattleAllies.Any(m => m is Boss.DirectorCui && m.CanReact))
                {
                    Console.WriteLine("崔主任：睡醒了？那把剩下两道也写了。");
                    Hp -= 5;
                    Console.WriteLine($"{Name}被拍醒了，失去 5 点生命。");
                    if (IsAlive) Study();
                }
                break;
        }
    }

    private void Study()
    {
        _sharpen.AddStacks(2);
        if (!Buffs.Contains(_sharpen)) AddBuff(_sharpen);
        Console.WriteLine($"{Name}又刷完了一套卷子，获得 2 层锐化。");
    }

    public override void Attack(Player p) => p.TakeDamage(Damage);
    public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);
    protected override void LogDamageTaken(double loss) => Console.WriteLine($"{Name}受到 {loss:F1} 点伤害。");
    protected override void LogShieldAbsorbed() => Console.WriteLine($"{Name}用书包挡下了攻击。");
    protected override int RollIndex(int count) => Random.Shared.Next(count);
}
