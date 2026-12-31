using LostCompound.Buffs;
using LostCompound.Buffs.Types;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Boss;

public sealed class DirectorCui : Monster
{
    internal override StrikePreview PreviewStrike(Player p) =>
        PlannedOption is 0 or 1 ? new(Damage) : default;

    private readonly int _layer;
    private bool _disciplined;
    private readonly Sharpen _sharpen = new(0, Buff.Permanent);
    public override MonsterRank Rank => MonsterRank.Boss;

    public DirectorCui(int layer)
    {
        _layer = layer;
        Name = "崔主任";
        Type = MonsterType.DirectorCui;
        Hp = Difficulty.IsHard ? 200 : 150;
        Def = 5 + 0.5 * layer;
        Damage = 10;
    }

    public override void PlanIntent(Player p)
    {
        int option = RollIndex(6);
        SetPlannedOption(option == 2 && _disciplined ? 6 : option);
        Damage = (option == 1 ? 15 : 10) + _sharpen.AtkBonus;
    }

    public override string IntentText() => PlannedOption switch
    {
        0 or 1 => $"打 {Damage:0}",
        2 => "处分",
        3 => "防 10",
        4 => "防 15",
        5 => "锐化 +2",
        _ => "0"
    };

    public override void OnMonsterTurn(Player p)
    {
        switch (TakePlannedOption(6))
        {
            case 0:
            case 1:
                Attack(p);
                break;
            case 2 when !_disciplined:
                _disciplined = true;
                Console.WriteLine("崔主任：我不管别人学校怎么样，反正在我这里不允许。");
                p.AddBuff(new Discipline(_layer));
                break;
            case 3:
                AddShield(10);
                break;
            case 4:
                AddShield(15);
                break;
            case 5:
                _sharpen.AddStacks(1);
                if (!Buffs.Contains(_sharpen)) AddBuff(_sharpen);
                Console.WriteLine($"崔主任锐化，当前伤害 +{_sharpen.AtkBonus}。");
                break;
        }
    }

    public override void Attack(Player p) => p.TakeDamage(Damage);
    public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);
    protected override void LogDamageTaken(double loss) => Console.WriteLine($"崔主任受到 {loss:F1} 点伤害。");
    protected override void LogShieldAbsorbed() => Console.WriteLine("崔主任挡下了攻击。");
    protected override int RollIndex(int count) => Random.Shared.Next(count);
}
