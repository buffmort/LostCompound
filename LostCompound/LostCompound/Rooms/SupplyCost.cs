using LostCompound.Buffs;
using LostCompound.Buffs.Types;
using LostCompound.Tools.Players;

namespace LostCompound.Rooms;

internal sealed record SupplyCost(int Hp = 0, int MaxHp = 0, int? DebuffId = null)
{
    internal static Buff Debuff(int id) => id switch
    {
        BuffIds.Bleed => new BleedBuff(3, 2),
        BuffIds.Rusted => new Rusted(3),
        BuffIds.Hypoxia => new Hypoxia(3, 3),
        BuffIds.Vulnerability => new Vulnerability(3),
        _ => null
    };

    internal static SupplyCost[] Draw(Player player)
    {
        List<SupplyCost> options = [];
        if (player.Hp > 5) options.Add(new(Hp: 5));
        if (player.BaseHp >= 4) options.Add(new(MaxHp: 3));
        foreach (int id in new[] { BuffIds.Bleed, BuffIds.Rusted, BuffIds.Hypoxia, BuffIds.Vulnerability })
            options.Add(new(DebuffId: id));
        var costs = options.ToArray();
        Random.Shared.Shuffle(costs);
        return costs;
    }

    internal string Label
    {
        get
        {
            if (Hp > 0) return $"生命 -{Hp}";
            if (MaxHp > 0) return $"生命上限 -{MaxHp}";
            var buff = Debuff(DebuffId.Value);
            string duration = buff.IsPermanent ? "整场" : $"{buff.RemainingTurns} 回合";
            return $"下场战斗 {buff.Name} ×{buff.Stacks}（{duration}）";
        }
    }
}
