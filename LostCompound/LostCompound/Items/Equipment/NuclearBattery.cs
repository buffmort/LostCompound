// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;
using LostCompound.Monsters;
using LostCompound.Tools.Players;

namespace LostCompound.Items.Equipment;

public sealed class NuclearBattery(int count) : Item(ItemIds.NuclearBattery, "核电池", 1, false, count), IEquippable, IUseable, IChangeable, IItemState
{
    internal bool Charged { get; private set; } = true;
    public override ItemType? Type => ItemType.NuclearBattery;
    public void ApplyPassive(Player player) { }
    public string DescribePassive() => Charged ? "已充电：力量 +2，抵消力量降低，抵挡一次致命伤害" : "未充电：消耗金属和硫酸各 1 份充电";

    public void Use(Player player, List<Monster> monsters)
    {
        if (Count <= 0) return;
        if (!Charged)
        {
            if (player.CountItemById(ItemIds.Metal) < 1 || player.CountItemById(ItemIds.SulfuricAcid) < 1)
            {
                Console.WriteLine("充电需要 1 金属和 1 硫酸。");
                return;
            }
            player.ConsumeItem(ItemIds.Metal, 1);
            player.ConsumeItem(ItemIds.SulfuricAcid, 1);
            Charged = true;
            player.RecomputeStats();
            Console.WriteLine("核电池充满了。");
            return;
        }
        if (player.NuclearImmunityTurns > 0) return;
        Charged = false;
        player.NuclearImmunityTurns = 5;
        player.RecomputeStats();
        Console.WriteLine("核电池启动，接下来 5 回合免疫伤害。");
    }

    internal void Drain() => Charged = false;
    public bool ShouldRemove() => Count <= 0;
    public Item Become() => null;
    public void ExplainBattleOnly(Player player) => Console.WriteLine("核电池可以在战斗中启动或充电。");
    public Dictionary<string, int> SaveState() => new() { ["charged"] = Charged ? 1 : 0 };
    public void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("charged", out int charged)) Charged = charged != 0;
    }
}
