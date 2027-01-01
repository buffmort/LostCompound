using LostCompound.Items;
using LostCompound.Items.Equipment;
using LostCompound.Monsters;

namespace LostCompound.Tools.Players;

public partial class Player
{
    private static readonly (Enchantment Kind, string Effect, (int Id, int Count)[] Cost)[] Enchantments =
    [
        (Enchantment.白磷化, "每击叠 1 层，每回合按层数扣血", [(ItemIds.WhitePhosphorus, 3)]),
        (Enchantment.放射化, "免疫矿石辐射，命中后目标受伤 ×1.35", [(ItemIds.RadioactiveOre, 1)]),
        (Enchantment.致命节奏, "连续攻击每次 +10%，整回合不攻击清零", [(ItemIds.Wood, 5), (ItemIds.Metal, 3)]),
        (Enchantment.易伤, "武器攻击加成产生的伤害翻倍，无视目标 50% 防御", [(ItemIds.Metal, 2)]),
        (Enchantment.玻璃化, "下一击伤害 ×10，随后剑永久碎裂", [(ItemIds.Sand, 3), (ItemIds.WhitePhosphorus, 1)])
    ];

    private void EnchantSword()
    {
        var swords = OwnedSwords.ToArray();
        if (swords.Length == 0)
        {
            Console.WriteLine("你需要一把铁剑、磷化剑或辐射剑。");
            return;
        }
        Console.WriteLine("每把剑只能附魔一次。合成新剑时不会保留附魔。");
        Sword active = ActiveMagicSword;
        for (int i = 0; i < swords.Length; i++)
        {
            string slot = MainWeapon == swords[i] ? "武器槽" : "背包";
            string status = swords[i] == active ? " · 生效中" :
                swords[i].Enchantment != Enchantment.None ? " · 未生效" : "";
            Console.WriteLine($"{i + 1}. {swords[i].Name}（{slot}）{status}");
        }
        int pick = PickMenu("选择剑（0 返回）", 0, swords.Select((s, i) => (i + 1, s.Name)).ToArray());
        if (pick < 1 || pick > swords.Length) return;
        Sword sword = swords[pick - 1];
        if (sword.Enchantment != Enchantment.None)
        {
            Console.WriteLine("这把剑已经附过魔了。");
            return;
        }
        for (int i = 0; i < Enchantments.Length; i++)
        {
            var option = Enchantments[i];
            string cost = string.Join("、", option.Cost.Select(c =>
                $"{ItemFactory.NameOf(c.Id)} {CountItemById(c.Id)}/{c.Count}"));
            Console.WriteLine($"{i + 1}. {option.Kind}（{cost}）{option.Effect}");
        }
        int choice = PickMenu("材料为持有/所需。选择后立即附魔（0 返回）", 0,
            Enchantments.Select((e, i) => (i + 1, e.Kind.ToString())).ToArray());
        if (choice < 1 || choice > Enchantments.Length) return;
        var recipe = Enchantments[choice - 1];
        if (recipe.Cost.Any(c => CountItemById(c.Id) < c.Count))
        {
            Console.WriteLine("材料不够。");
            return;
        }
        foreach (var cost in recipe.Cost) ConsumeItem(cost.Id, cost.Count);
        sword.Enchantment = recipe.Kind;
        Console.WriteLine($"剑身上浮现出新的纹路。{sword.Name}附魔完成。");
        if (ActiveMagicSword != sword)
            Console.WriteLine($"按 {UI.TerminalPlay.WeaponKey} 将这把剑装入武器槽后，附魔才会生效。");
    }

    public Sword MainWeapon { get; private set; }
    internal Sword ActiveMagicSword => MainWeapon is { Enchantment: not Enchantment.None } sword ? sword : null;
    private IEnumerable<Sword> OwnedSwords
    {
        get
        {
            if (MainWeapon != null) yield return MainWeapon;
            foreach (var item in Inventory)
                if (item is Sword sword) yield return sword;
        }
    }

    internal void RestoreWeapon(Sword saved, bool legacy)
    {
        MainWeapon = saved;
        if (!legacy) return;
        var old = Accessories.Concat(Inventory).OfType<Sword>().ToArray();
        MainWeapon = old.FirstOrDefault(s => s.SelectedAsMain)
            ?? old.FirstOrDefault(s => s.Enchantment != Enchantment.None && (s is not RadiationSword || Accessories.Contains(s)))
            ?? old.FirstOrDefault(s => s is not RadiationSword || Accessories.Contains(s));
        if (MainWeapon != null) Inventory.Remove(MainWeapon);
        // 旧档饰品栏可能有多把剑。即使背包已满，也保留迁移的物品。
        Inventory.AddRange(Accessories.OfType<Sword>().Where(s => s != MainWeapon));
        Accessories.RemoveAll(i => i is Sword);
    }

    private bool ChooseMainWeapon()
    {
        Console.WriteLine($"武器槽：{MainWeapon?.Name ?? "空手"}");
        var swords = Inventory.OfType<Sword>().ToArray();
        for (int i = 0; i < swords.Length; i++)
            Console.WriteLine($"{i + 1}. {swords[i].Name}  {swords[i].DescribePassive()}");
        if (swords.Length == 0 && MainWeapon == null)
        {
            Console.WriteLine("背包里没有武器。");
            return false;
        }
        var options = swords.Select((s, i) => (Code: i + 1, Label: s.Name)).ToList();
        if (MainWeapon != null) options.Add((-1, "卸下"));
        int choice = PickMenu("选择武器（-1 卸下，0 返回）", 0, options.ToArray());
        if (_inputClosed || choice == 0 || choice < -1 || choice > swords.Length) return false;
        return ChangeWeapon(choice == -1 ? null : swords[choice - 1]);
    }

    internal bool ChangeWeapon(Sword next)
    {
        if (next == MainWeapon) return false;
        lock (_radiationGate)
        {
            if (next == null)
            {
                if (Inventory.Count >= InventoryCapacity)
                {
                    Console.WriteLine("背包已满，请先腾出一格或直接换剑。");
                    return false;
                }
                Inventory.Add(MainWeapon);
            }
            else
            {
                int index = Inventory.IndexOf(next);
                if (index < 0) return false;
                if (MainWeapon == null) Inventory.RemoveAt(index);
                else Inventory[index] = MainWeapon;
            }
            MainWeapon = next;
        }
        _tempoHits = 0;
        _tempoAttacked = false;
        RecomputeStats();
        RefreshStatus();
        if (_inBattle) ClearLog();
        Console.WriteLine($"武器槽：{MainWeapon?.Name ?? "空手"}");
        return true;
    }

    private int _tempoHits;
    private bool _tempoAttacked;

    internal void FinishTempoRound()
    {
        if (!_tempoAttacked) _tempoHits = 0;
        _tempoAttacked = false;
    }

    private double EnchantedDamage(Sword sword, double damage)
    {
        switch (sword?.Enchantment)
        {
            case Enchantment.玻璃化: return damage * 10;
            case Enchantment.致命节奏:
                return damage * (1 + 0.1 * _tempoHits);
            case Enchantment.易伤:
                double withoutSword = Calculator.CalculateAttack(Str, Math.Max(0, Atk - sword.AttackBonus));
                return damage + (damage - withoutSword);
            default: return damage;
        }
    }

    private void FinishEnchantedHit(Sword sword, Monster target)
    {
        switch (sword?.Enchantment)
        {
            case Enchantment.白磷化 when target.IsAlive:
                Console.WriteLine($"{target.Name}身上的白磷还在燃烧（{++target.PhosphorusStacks} 层）。");
                break;
            case Enchantment.放射化 when target.IsAlive && !target.Irradiated:
                target.Irradiated = true;
                Console.WriteLine($"{target.Name}患上了辐射病，受到的伤害增加 50%。");
                break;
            case Enchantment.玻璃化:
                MainWeapon = null;
                _loopPumpSnapshot?.RemoveAll(entry => ReferenceEquals(entry.Original, sword));
                RecomputeStats();
                SyncRadiationBuff();
                Console.WriteLine($"{sword.Name}碎成了一地玻璃。");
                break;
        }
    }
}
