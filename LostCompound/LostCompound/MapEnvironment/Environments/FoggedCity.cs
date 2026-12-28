// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Items.Consumables;
using LostCompound.Items.Materials;
using LostCompound.Rooms.Types;
using LostCompound.Tools.Players;

namespace LostCompound.MapEnvironment.Environments;

public sealed class FoggedCity() : Environment(EnvType.FoggedCity)
{
    public override double MonsterHealthMultiplier => 1.0;
    private bool _furnaceOff;
    private static double Reduction => Difficulty.IsHard ? 0.05 : 0.10;
    public override double IncomingDamageMultiplier =>
        DifficultyValues.FoggedCityDamageMultiplier * (_furnaceOff ? 1 - Reduction : 1);
    public override int ExtraActionsPerTurn => 1;

    public override void OnBattleTurn(bool hotRoom) { }

    public override EmptyRoomEvent RollEmptyRoomEvent() =>
        Random.Shared.NextDouble() < DifficultyValues.CityCoffeeChance
            ? new EmptyRoomEvent { Items = [new Coffee(1)] }
            : new EmptyRoomEvent { Message = "你搜了一圈，没找到东西。" };

    private string DamageStatus => $"受伤倍率 {IncomingDamageMultiplier:P0}" + (_furnaceOff ? "（燃煤机已停）" : "");
    public override string DescribeStatus() => $"雾都城市：每回合多一次行动，{DamageStatus}";
    public override string DescribeTacticalInfo(Player player) =>
        $"额外行动：{ExtraActionsPerTurn} 次\n{DamageStatus}";

    public override Dictionary<string, int> SaveState()
    {
        var state = base.SaveState();
        state["cityFurnaceOff"] = _furnaceOff ? 1 : 0;
        return state;
    }

    public override void LoadState(IReadOnlyDictionary<string, int> state)
    {
        base.LoadState(state);
        _furnaceOff = state.TryGetValue("cityFurnaceOff", out int value) && value == 1;
    }

    internal bool ResolveEvent(CityEvent encounter, Player p)
    {
        switch (encounter)
        {
            case CityEvent.School:
                return School(p);
            case CityEvent.Furnace when !_furnaceOff:
                Console.WriteLine("大型无用燃煤机");
                Console.WriteLine("铭牌上写着：本机所发的电，全部用于维持本机运转。");
                int choice = Choose(p, $"1. 关机（本层受伤降低 {Reduction:P0}）  2. 让它继续转", 2);
                if (p.InputClosed) return false;
                _furnaceOff = choice == 1;
                Console.WriteLine(_furnaceOff ? $"烟囱停了。你终于看清了街对面。{DamageStatus}。" : "本月的发电指标又完成了。");
                return true;
            case CityEvent.Furnace:
                Console.WriteLine("这台燃煤机已经停了。你从废料堆里捡到一块金属。");
                p.AddItem(new Metal(1));
                return true;
            case CityEvent.Tram:
                Console.WriteLine("末班电车");
                Console.WriteLine("终点站的牌子上写着「恒水中学」。司机趴在方向盘上，只剩一套制服。");
                int seat = Choose(p, "1. 在后排睡一会儿（恢复 15 HP）  2. 拆下扶手（获得 2 金属）", 2);
                if (p.InputClosed) return false;
                if (seat == 1) Console.WriteLine($"醒来时，车还在原地。恢复了 {p.Heal(15):0.#} 点生命。");
                else p.AddItem(new Metal(2));
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(encounter));
        }
    }

    private static int Choose(Player p, string prompt, int count)
    {
        while (!p.InputClosed)
        {
            int answer = p.ReadEventNumber(prompt);
            if (answer >= 1 && answer <= count) return answer;
        }
        return 0;
    }

    private bool School(Player p)
    {
        Console.WriteLine("恒水中学");
        Console.WriteLine("校门口的倒计时还剩 100 天。落款是三百年前。");
        Console.WriteLine("「因世界末日耽误的课程，周日补回。」");
        Console.WriteLine("你刚走进校门，身后的铁闸就落了下来。");
        Console.WriteLine("1. 参加早读（失去 10 HP，本局 ATK +3，咖啡 ×1）");
        Console.WriteLine("2. 模拟考试（三道题，每答对一题 ATK +1，答错失去 5 HP）");
        Console.WriteLine("3. 申请休息（进入战斗）");
        switch (Choose(p, "请选择校内活动（1～3）", 3))
        {
            case 1:
                p.TakeMechanicDamage(10);
                if (p.IsAlive)
                {
                    p.GrowBaseAtk(3);
                    p.AddItem(new Coffee(1));
                    Console.WriteLine("你读了两个小时，却记不起读了什么。ATK +3。");
                }
                return true;
            case 2:
                int correct = 0;
                for (int i = 1; i <= 3; i++)
                {
                    int a = Random.Shared.Next(2, 13), b = Random.Shared.Next(2, 13), c = Random.Shared.Next(1, 50);
                    int answer = p.ReadEventNumber($"第 {i} 题：{a} × {b} + {c} = ?");
                    if (p.InputClosed) return false;
                    if (answer == a * b + c) correct++;
                }
                Console.WriteLine($"答对 {correct} 题。你的排名上升了三位。今天有三个人退学。");
                for (int i = correct; i < 3 && p.IsAlive; i++) p.TakeMechanicDamage(5);
                if (p.IsAlive && correct > 0)
                {
                    p.GrowBaseAtk(correct);
                    Console.WriteLine($"ATK +{correct}。");
                }
                return true;
            case 3:
                Console.WriteLine("「别人都能坚持，为什么你不能？」");
                var fight = new FightRoom(this);
                fight.OnEnter(p);
                return fight.IsCleaned;
            default:
                return false;
        }
    }
}
