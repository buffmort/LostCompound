// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Capabilities;

namespace LostCompound.Items.Consumables
{
    public sealed class IodineTablet(int count) : Item(ItemIds.IodineTablet, "碘片", 5, true, count), IChangeable, IItemState
    {
        private const int UsesPerTablet = 3;
        private const string StateKeyDurability = "durability";

        public override ItemType? Type => ItemType.IodineTablet;
        public int Durability { get; private set; } = UsesPerTablet;
        internal int RemainingUses => Count > 0 ? (Count - 1) * UsesPerTablet + Durability : 0;

        internal bool ConsumeForRadiation()
        {
            if (Count <= 0) return false;

            if (--Durability == 0)
            {
                Count--;
                Durability = UsesPerTablet;
            }
            return true;
        }

        public bool ShouldRemove() => Count <= 0;
        public Item Become() => null;

        public Dictionary<string, int> SaveState() => new() { [StateKeyDurability] = Durability };

        public void LoadState(IReadOnlyDictionary<string, int> state)
        {
            if (!state.TryGetValue(StateKeyDurability, out int durability)) return;

            // Older saves can contain a spent tablet that still occupies the first slot in the stack.
            Durability = Math.Clamp(durability, 0, UsesPerTablet);
            if (Durability == 0)
            {
                Count = Math.Max(0, Count - 1);
                Durability = UsesPerTablet;
            }
        }
    }
}
