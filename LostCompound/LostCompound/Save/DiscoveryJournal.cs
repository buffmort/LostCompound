using LostCompound.Items;
using LostCompound.MapEnvironment;
using LostCompound.Monsters;
using LostCompound.Tools.Debug;
using LostCompound.Tools.Players;

namespace LostCompound.Save;

public sealed class BestiaryEntry
{
    public string Name { get; set; } = "";
    public string Rank { get; set; } = "";
    public int FirstLayer { get; set; }
    public double Hp { get; set; }
    public double Atk { get; set; }
    public double Str { get; set; }
    public double Def { get; set; }
}

internal static class DiscoveryJournal
{
    private static bool CanDiscover(Player player) => SaveSession.IsActiveFor(player) && !DebugState.Enabled;

    internal static void DiscoverItem(Player player, Item item)
    {
        if (CanDiscover(player) && Profile.Current.DiscoveredItems.Add(item.Id)) Profile.Save();
    }

    internal static void DiscoverPlayerState(Player player)
    {
        if (!CanDiscover(player)) return;

        bool changed = false;
        if (player.CurrentEnvironment is { Type: not EnvType.None } environment)
            changed |= Profile.Current.DiscoveredEnvironments.Add(environment.Type);
        foreach (Item item in player.Inventory.Concat(player.Accessories))
            changed |= Profile.Current.DiscoveredItems.Add(item.Id);
        if (changed) Profile.Save();
    }

    internal static void DiscoverMonsters(Player player, IEnumerable<Monster> monsters)
    {
        if (!CanDiscover(player)) return;

        bool changed = false;
        foreach (Monster monster in monsters)
        {
            changed |= Profile.Current.DiscoveredMonsters.TryAdd(monster.GetType().Name, new BestiaryEntry
            {
                Name = monster.Name, Rank = monster.Rank.ToString(),
                FirstLayer = Tools.GameProgress.Layer,
                Hp = monster.Hp, Atk = monster.Atk, Str = monster.Str, Def = monster.Def
            });
        }
        if (changed) Profile.Save();
    }
}
