using LostCompound.Items;
using LostCompound.MapEnvironment;
using LostCompound.Tools;
using LostCompound.Tools.Players;
using static LostCompound.Items.ItemIds;

namespace LostCompound.Rooms;

internal sealed record SupplyPack(string Name, Item[] Items, SupplyCost Cost = null)
{
    public override string ToString() => Name + "  " +
        string.Join(" ", Items.Select(i => $"{i.Name}×{i.Count}")) +
        (Cost == null ? "" : $"  ·  {Cost.Label}");

    internal static SupplyPack[] Draw(EnvType env, Player player)
    {
        static Item Make(int id, int count = 1) => ItemFactory.Create(id, count);
        int[] materials = [Metal, Wood, Sand, Sulphur, WhitePhosphorus, RedPhosphorus, Charcoal];
        Random.Shared.Shuffle(materials);
        List<SupplyPack> pool = env == EnvType.Desert ?
        [
            new("储沙", [Make(Sand, 10)]),
            new("盛装", [Make(Sand, 4), Make(GlassJar)]),
            new("解渴", [Make(Sand, 2), Make(WaterBottle)])
        ] :
        [
            new("冶金", [Make(Metal, 4), Make(Wood, 3), Make(WhitePhosphorus, 2)]),
            new("医疗", [Make(Medicine, 2), Make(WaterBottle, 2), Make(RedPhosphorus, 2)]),
            new("爆破", [Make(FushionSluphur, 2), Make(GlassJar, 2), Make(Sulphur, 3)]),
            new("生存", [Make(Cloak), Make(Cloth, 2)]),
            new("炼金", [Make(IodineTablet, 2), Make(SulfuricAcid), Make(Medicine)]),
            new("赌博", [Make(Coffee), Make(VariableI)]),
            new("储备", materials.Take(4).Select(id => Make(id, 5)).ToArray())
        ];
        string favored = env switch
        {
            EnvType.LavaWaterfall => "医疗",
            EnvType.RadioactiveArea => "炼金",
            EnvType.Cemetery => "爆破",
            EnvType.FoggedCity => "赌博",
            _ => null
        };
        bool paid = Difficulty.Current == GameDifficulty.Fatal ||
            (Difficulty.Current == GameDifficulty.Hard && GameProgress.Layer > GameProgress.FirstLayer);
        var prices = SupplyCost.Draw(player);
        int bonus = env != EnvType.Desert && Difficulty.Current != GameDifficulty.Fatal &&
            Random.Shared.Next(4) == 0 ? Random.Shared.Next(3) : -1;
        SupplyPack[] result = new SupplyPack[3];
        for (int i = 0; i < result.Length; i++)
        {
            int preferred = pool.FindIndex(p => p.Name == favored);
            int pick = Random.Shared.Next(pool.Count + (preferred >= 0 ? 2 : 0));
            if (pick >= pool.Count) pick = preferred;
            var pack = pool[pick];
            pool.RemoveAt(pick);
            if (i == bonus)
            {
                int[] extras = [HeatSulphurCan, GasBomb, CompressedSandBottle, IodineTablet];
                int id = extras[Random.Shared.Next(extras.Length)];
                var existing = pack.Items.FirstOrDefault(item => item.Id == id);
                if (existing != null) existing.Count++;
                else pack = pack with { Items = [.. pack.Items, Make(id)] };
                pack = pack with { Name = "高级" + pack.Name };
            }
            result[i] = paid || (i == bonus && Difficulty.Current == GameDifficulty.Normal)
                ? pack with { Cost = prices[i] } : pack;
        }
        return result;
    }
}
