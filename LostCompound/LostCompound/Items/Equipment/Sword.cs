using LostCompound.Items.Capabilities;

namespace LostCompound.Items.Equipment;

public enum Enchantment { None, 白磷化, 放射化, 致命节奏, 易伤, 玻璃化 }

public abstract class Sword(int id, string name, int count, double attack)
    : Item(id, name, 1, false, count), IItemState, IEquippable
{
    public virtual void ApplyPassive(PassiveStats stats) => stats.Atk += AttackBonus;
    internal double AttackBonus => attack;
    internal bool SelectedAsMain { get; private set; } // 仅用于迁移旧档。
    public abstract string DescribePassive();
    public Enchantment Enchantment { get; internal set; }
    public override string Name => Enchantment == Enchantment.None ? base.Name : $"{base.Name}·{Enchantment}";

    public virtual Dictionary<string, int> SaveState() => new()
    {
        ["enchantment"] = (int)Enchantment
    };
    public virtual void LoadState(IReadOnlyDictionary<string, int> state)
    {
        SelectedAsMain = state.TryGetValue("mainWeapon", out int selected) && selected == 1;
        Enchantment = state.TryGetValue("enchantment", out int value) && Enum.IsDefined((Enchantment)value)
            ? (Enchantment)value : Enchantment.None;
    }
}
