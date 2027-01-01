using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Boss;

public sealed class DragonKnight : Monster
{
    internal override StrikePreview PreviewStrike(Player p) =>
        _step is 2 or 3 ? default : new(Strike, _hits);

    internal Dragon Mount { get; }
    public override MonsterRank Rank => MonsterRank.Boss;
    private readonly double _healRatio;
    private int _step;
    private int _hits = 1;

    public DragonKnight(Dragon mount)
    {
        Mount = mount;
        Name = "龙骑士";
        Type = MonsterType.DragonKnight;
        Damage = Strike;
        Hp = mount.Hp * (Difficulty.IsHard ? 1.5 : 1.4);
        Def = Difficulty.IsHard ? 10 : 8;
        _healRatio = Difficulty.IsHard ? 0.20 : 0.10;
    }

    // 龙在玩家行动中死亡时，本轮剩余攻击和群伤就应按新状态结算。
    public override double Def
    {
        get => Mount.IsAlive ? base.Def : 0;
        set => base.Def = value;
    }

    private double Strike => (_step switch { 0 => 5, 1 => 15, 4 => 20, _ => 0 })
        * (Mount.IsAlive ? 1.0 : 0.5);

    public override void PlanIntent(Player p)
    {
        Damage = Strike;
        _hits = !Mount.IsAlive && _step is 0 or 1 or 4 && Random.Shared.Next(4) == 0 ? 2 : 1;
    }
    public override string IntentText() => _step switch
    {
        2 => "盾 10",
        3 => Mount.IsAlive ? $"治龙 {_healRatio * 100:0}%" : "哀悼",
        _ => $"打 {Strike:0.#}" + (_hits == 2 ? "×2" : "")
    };

    public override void Attack(Player p)
    {
        Damage = Strike;
        if (_hits == 2)
        {
            Console.WriteLine("龙骑士踉跄了一下，反手又刺了一枪。");
            p.TakeRepeatedDamage(Damage, 2);
        }
        else
        {
            Console.WriteLine("龙骑士挺枪刺向你！");
            p.TakeDamage(Damage);
        }
    }

    public override void OnMonsterTurn(Player p)
    {
        switch (_step)
        {
            case 2:
                AddShield(10);
                Console.WriteLine("龙骑士举盾格挡。");
                break;
            case 3 when Mount.IsAlive:
                if (Mount.Hp >= Mount.MaxHp)
                {
                    Console.WriteLine("龙骑士轻拍龙颈，确认它安然无恙。");
                    break;
                }
                double heal = Math.Min(Mount.Hp * _healRatio, Mount.MaxHp - Mount.Hp);
                Mount.Hp += heal;
                Console.WriteLine($"龙骑士：「再坚持一下。」龙恢复了 {heal:F1} 点生命。");
                break;
            case 3:
                Console.WriteLine("龙骑士下意识地伸出手，却什么也没有碰到。");
                break;
            default:
                Attack(p);
                break;
        }
        _step = (_step + 1) % 5;
        _hits = 1;
    }

    public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);
    protected override void LogDamageTaken(double hpLoss) => Console.WriteLine($"龙骑士受到 {hpLoss:F1} 点伤害。");
    protected override void LogShieldAbsorbed() => Console.WriteLine("龙骑士用盾挡下了攻击。");
    protected override int RollIndex(int count) => _step;
}
