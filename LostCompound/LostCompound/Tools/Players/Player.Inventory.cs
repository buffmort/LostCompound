// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment;
using LostCompound.Rooms;
using LostCompound.Items;
using LostCompound.Monsters;
using LostCompound.Maps;
using LostCompound.UI;
using LostCompound.Buffs;
using LostCompound.Items.Capabilities;
using LostCompound.Items.Materials;
using LostCompound.Items.Consumables;
using LostCompound.Items.Containers;
using LostCompound.Items.Equipment;
using LostCompound.Rooms.Types;
using LostCompound.Tools.Debug;
using LostCompound.Buffs.Types;
using LostCompound.Save;

namespace LostCompound.Tools.Players
{
    public partial class Player
    {
        internal void BurnHybertyInventory(int count)
        {
            lock (_radiationGate)
            {
                var sand = Inventory.OfType<Sand>().FirstOrDefault(item => item.Count > 0);
                if (sand != null)
                {
                    if (--sand.Count == 0) Inventory.Remove(sand);
                    Console.WriteLine("沙子挡住了背包的火焰。");
                }
                else
                {
                    var types = Inventory.Where(item => item.Count > 0).Select(item => item.Id).Distinct().ToList();
                    for (int i = 0; i < count && types.Count > 0; i++)
                    {
                        int index = Random.Shared.Next(types.Count);
                        int id = types[index];
                        Inventory.RemoveAll(item => item.Id == id);
                        types.RemoveAt(index);
                    }
                    Console.WriteLine("Hyberty 烧掉了背包里的道具。");
                }
            }
            SyncRadiationBuff();
            RecomputeStats();
        }

        internal bool LoopPumpActive { get; set; }
        internal int HybertyRewardCount { get; set; }
        internal void LimitHybertyInventory()
        {
            lock (_radiationGate)
                foreach (Item item in Inventory)
                    item.Count = Math.Min(item.Count, 10);
            SyncRadiationBuff();
            RecomputeStats();
        }
        // 保留原实例用于识别战斗中换位、碎裂的剑，副本只用于还原。
        private List<(Item Original, Item Copy)> _loopPumpSnapshot;

        private static bool CanRestoreWithLoopPump(Item item) => item.Id is
            ItemIds.Sulphur or ItemIds.Wood or ItemIds.Charcoal or ItemIds.FushionSluphur or
            ItemIds.WhitePhosphorus or ItemIds.Sand or ItemIds.GlassJar or ItemIds.WaterBottle or
            ItemIds.Metal or ItemIds.SulfuricAcid or ItemIds.RadioactiveOre or ItemIds.Pickaxe or
            ItemIds.Iodine or ItemIds.IodineTablet or ItemIds.MetalCan or ItemIds.RadioactiveMetalCan or
            ItemIds.HeatSulphurCan or ItemIds.Medicine or ItemIds.Coffee or ItemIds.IronSword or
            ItemIds.PhosphorusSword or ItemIds.Armor or ItemIds.GasBomb or ItemIds.Cloak or
            ItemIds.CompressedSandBottle or ItemIds.Shield or ItemIds.RedPhosphorus or ItemIds.Cloth or
            ItemIds.SulfuricSword or ItemIds.Mirror or ItemIds.Compass;

        internal void BeginLoopPumpBattle()
        {
            if (!LoopPumpActive && !Inventory.Any(item => item is LoopPump)) return;
            if (LoopPumpActive) ClampLoopPumpInventory();
            _loopPumpSnapshot = (MainWeapon == null ? Inventory.AsEnumerable() : Inventory.Append(MainWeapon))
                .Where(item => CanRestoreWithLoopPump(item) && item.Count > 0)
                .Select(item =>
                {
                    Item copy = ItemFactory.Create(item.Id, item.Count);
                    if (item is IItemState source && copy is IItemState target) target.LoadState(source.SaveState());
                    return (item, copy);
                }).ToList();
        }

        internal void ClampLoopPumpInventory()
        {
            if (!LoopPumpActive) return;
            lock (_radiationGate)
                foreach (Item item in Inventory) item.Count = Math.Min(item.Count, 3);
        }

        internal void FinishLoopPumpBattle(bool victory)
        {
            if (victory && LoopPumpActive && _loopPumpSnapshot != null)
            {
                lock (_radiationGate)
                {
                    Inventory.RemoveAll(CanRestoreWithLoopPump);
                    Inventory.AddRange(_loopPumpSnapshot
                        .Where(entry => entry.Original != MainWeapon && !Accessories.Contains(entry.Original))
                        .Take(Math.Max(0, InventoryCapacity - Inventory.Count))
                        .Select(entry => entry.Copy));
                }
                ClampLoopPumpInventory();
                SyncRadiationBuff();
                RecomputeStats();
            }
            _loopPumpSnapshot = null;
        }

        internal bool TransformInventoryItem(Item source, bool random)
        {
            for (int i = 0; i < Inventory.Count; i++)
                if (!ReferenceEquals(Inventory[i], source)) Console.WriteLine($"{i}. {Inventory[i]}");
            Console.WriteLine("-1. 返回");
            int index = ReadMenuInt("想转化哪个道具？");
            if (index < 0 || index >= Inventory.Count || ReferenceEquals(Inventory[index], source)) return false;
            if (source.Count <= 0) return false;
            Item original = Inventory[index];
            int id = random ? ItemFactory.All[Random.Shared.Next(ItemFactory.All.Count)].Id : original.Id + 1;
            int count = random ? Math.Max(original.Count / 2, 1) : original.Count;
            Item result;
            try
            {
                result = ItemFactory.Create(id, count) ?? new NullItem(count);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                Console.WriteLine($"道具 ID {id} 转化失败，得到 null。");
                result = new NullItem(count);
            }
            source.Count--;
            RemoveInventoryItemAt(index);
            AddItem(result);
            SyncRadiationBuff();
            RecomputeStats();
            return true;
        }

        internal void ApplyNullEffect(List<Monster> monsters, int effect)
        {
            switch (effect)
            {
                case 0: Hp = Random.Shared.NextDouble() * BaseHp; break;
                case 1:
                    if (monsters.Count > 0) monsters[Random.Shared.Next(monsters.Count)].Hp = Random.Shared.NextDouble() * 500;
                    break;
                case 2:
                    if (Inventory.Count > 0)
                    {
                        int index = Random.Shared.Next(Inventory.Count);
                        Item item = Inventory[index];
                        item.Count = (int)Random.Shared.NextInt64(0, (long)Math.Max(0, item.Count) + 1);
                        if (item.Count == 0) RemoveInventoryItemAt(index);
                    }
                    break;
                case 3: GrowBaseAtk(Random.Shared.NextDouble() * 100 - BaseAtk); break;
                case 4: SetBaseStr(Random.Shared.NextDouble() * 10); break;
                case 5: GrowBaseDef(Random.Shared.NextDouble() * 10 - BaseDef); break;
                case 6: Shield = Random.Shared.Next(0, 6); break;
                case 7: Tools.ApplyBuffs(this, monsters); OnTurnStart(CurrentEnvironment?.Type ?? EnvType.None); break;
            }
            Console.WriteLine($"null 改写了状态（效果 {effect + 1}）。");
            SyncRadiationBuff();
            RecomputeStats();
        }
        internal int LastHybertyConversationLayer { get; set; }
        private readonly ProfileData _debugDialogue = new();
        private ProfileData DialogueProfile => IsDebugExploration ? _debugDialogue : Profile.Current;
        internal bool FloodedCavernSulphurReceived { get; set; }
        private bool _warnedAboutSulphurSpace;

        private void OfferFloodedCavernSulphur()
        {
            if (FloodedCavernSulphurReceived || Difficulty.IsHard ||
                CurrentEnvironment?.Type != EnvType.FloodedCavern) return;

            int before = CountItemById(ItemIds.HeatSulphurCan);
            string speaker = Difficulty.Current == GameDifficulty.Normal &&
                DialogueProfile.HybertyEncounterCount == 0 ? "???" : "Hyberty";
            if (Inventory.Count >= InventoryCapacity &&
                !Inventory.Any(item => item is HeatSulphurCan && item.Count < item.MaxStack))
            {
                if (!_warnedAboutSulphurSpace)
                    WriteRoomDialogue([$"{speaker} 的留言：{HybertyDialogue.FloodedCavernInventoryFull}"]);
                _warnedAboutSulphurSpace = true;
                return;
            }

            AddItem(new HeatSulphurCan(1));
            if (CountItemById(ItemIds.HeatSulphurCan) <= before) return;

            FloodedCavernSulphurReceived = true;
            WriteRoomDialogue([$"{speaker} 的留言：{HybertyDialogue.FloodedCavernGift(DifficultyValues.FusionSulphurPlugTurns)}"]);
        }


        // 玩家背包 / 待入包 / 已解锁配方
        public List<Item> Inventory { get; } = [];

        internal void RemoveInventoryItemAt(int index)
        {
            lock (_radiationGate) Inventory.RemoveAt(index);
        }

        internal void RemoveInventoryItem(Item item)
        {
            lock (_radiationGate) Inventory.Remove(item);
        }
        public List<Item> PendingItems { get; } = [];

        /// <summary>
        /// 背包容量（设计文档 8.1）：初始 15 格。
        /// 一格 = 一个 Item 条目（可堆叠的道具多份共用一格）。
        /// 装不下时超出部分直接丢弃（Hyberty决定）。
        /// </summary>
        public int InventoryCapacity { get; private set; } = 15;

        /// <summary>背包容量上限（设计文档 8.1：最终 22）。</summary>
        public const int MaxInventoryCapacity = 22;

        /// <summary>
        /// 扩充背包容量。设计文档：第 2 次通关 +3（→18），第 4 次通关 +4（→22）。
        /// 通关系统尚未实现，先留接口。
        /// </summary>
        public void GrowInventoryCapacity(int amount)
        {
            int before = InventoryCapacity;
            InventoryCapacity = Math.Min(InventoryCapacity + amount, MaxInventoryCapacity);
            if (InventoryCapacity != before)
            {
                Console.WriteLine($"背包容量扩充至 {InventoryCapacity} 格！");
            }
        }

        internal int? PendingSupplyDebuff { get; set; }

        internal void ApplySupplyDebuff()
        {
            if (PendingSupplyDebuff is not int id) return;
            PendingSupplyDebuff = null;
            if (SupplyCost.Debuff(id) is not { } buff) return;
            // AddBuff 统一播报合并后的层数和持续时间。
            AddBuff(buff);
        }

        internal bool TryTakePack(Item[] items, SupplyCost cost)
        {
            bool paid = cost != null;
            cost ??= new SupplyCost();
            RemoveSpentIodine();
            lock (_radiationGate)
            {
                if (!IsAlive || Hp <= cost.Hp || BaseHp - cost.MaxHp < 1)
                {
                    Console.WriteLine("生命不足，换不了这件。");
                    return false;
                }
                int slots = items.Count(item => !item.IsStackable ||
                    Inventory.Where(i => i.Type == item.Type && i.IsStackable)
                        .Sum(i => i.MaxStack - i.Count) < item.Count);
                if (Inventory.Count + slots > InventoryCapacity)
                {
                    Console.WriteLine("背包放不下这份补给。");
                    return false;
                }
                if (cost.DebuffId != null && PendingSupplyDebuff != null)
                {
                    Console.WriteLine("上一份补给的代价还没结算。");
                    return false;
                }
                Hp -= cost.Hp;
                BaseHp -= cost.MaxHp;
                Hp = Math.Min(Hp, BaseHp);
                if (cost.DebuffId != null) PendingSupplyDebuff = cost.DebuffId;
            }
            foreach (var item in items) AddItem(item);
            if (paid) Console.WriteLine($"补给代价：{cost.Label}");
            RefreshStatus();
            RefreshBuffBox();
            return true;
        }

        public void AddItem(Item newItem)
        {
            RemoveSpentIodine();
            if (newItem == null || newItem.Count <= 0) return;
            Save.DiscoveryJournal.DiscoverItem(this, newItem);
            if (LoopPumpActive) newItem.Count = Math.Min(newItem.Count, 3);
            if (newItem is ElectronCloud && Inventory.Concat(Accessories).Any(item => item is ElectronCloud))
            {
                Console.WriteLine("多余的电子云消散了。");
                return;
            }

            if (!newItem.IsStackable)
            {
                // 不可堆叠 = 独占一格。背包满了就丢弃（按Hyberty决定：超过了直接删除）
                if (Inventory.Count >= InventoryCapacity)
                {
                    NotifyInfo($"背包已满，{newItem.Name} x{newItem.Count} 被丢弃了！");
                    return;
                }
                lock (_radiationGate) Inventory.Add(newItem);
                NotifyInfo($"获得 {newItem.Name} x{newItem.Count}");
                SyncRadiationBuff();
                return;
            }

            // 超过单格上限的，直接删
            if (newItem.Count > newItem.MaxStack)
            {
                newItem.Count = newItem.MaxStack;
            }

            int remaining = newItem.Count;
            int added = 0;   // 实际加进背包的数量（堆叠时可能小于 original count）

            foreach (Item existItem in Inventory)
            {
                if (remaining <= 0) break;
                if (existItem.Type != newItem.Type) continue;
                if (!existItem.IsStackable) continue;

                int space = existItem.MaxStack - existItem.Count;
                if (space <= 0) continue;

                int move = Math.Min(space, remaining);
                lock (_radiationGate) existItem.Count += move;
                remaining -= move;
                added += move;
            }

            if (remaining > 0)
            {
                // 现有堆叠都满了，需要新开一格；背包满则丢弃剩余部分
                if (Inventory.Count >= InventoryCapacity)
                {
                    NotifyInfo($"背包已满，{newItem.Name} x{remaining} 被丢弃了！");
                }
                else
                {
                    newItem.Count = remaining;
                    lock (_radiationGate) Inventory.Add(newItem);
                    added += remaining;
                }
            }

            // 统一在这里播报获得，调用方不要再重复打印
            if (added > 0)
            {
                NotifyInfo($"获得 {newItem.Name} x{added}");
            }

            SyncRadiationBuff();
            ClampLoopPumpInventory();
        }

        /// <summary>
        /// **不在战斗中**时打开背包（地图上按 5）。
        ///
        /// 两种结局，按道具自己声明来分：
        ///   · 实现了 <see cref="IOutsideBattleUsable"/> 的（目前只有一次性的镜子）——
        ///     **真的执行** <see cref="IUseable.Use"/>，用完照常收尸；
        ///   · 其余 <see cref="IUseable"/> —— 只调 <see cref="IUseable.ExplainBattleOnly"/>，
        ///     **不执行、不消耗**。因为大部分道具是 AOE / 需要目标 / 需要水源的，
        ///     在没有敌人的房间里硬执行会很荒谬（毒气弹白白消耗、水瓶在没有水源的地方"回满水量"）。
        ///
        /// 这个区分就是 <see cref="IOutsideBattleUsable"/> 存在的理由：
        /// 「战斗外能不能用」由道具自己声明，调用方不认识具体道具类。
        ///
        /// 为什么不在 OpenItems 里加一个 bool 参数：那样两套流程会绞在一起
        /// （列表要不要标 [可使用]、选完要不要收尸、要不要弹战斗提示…），
        /// 而这边的主线是「解释」。分成两个方法，各自读起来就是它该做的事。
        /// </summary>
        private void ExplainItemsOutsideBattle(int slot = -1)
        {
            ClearLog();
            if (Inventory.Count == 0)
            {
                Console.WriteLine("背包是空的。");
                return;
            }

            if (slot >= 0 || TerminalPlay.SingleKey)
            {
                int index = slot >= 0 ? QuickIndex(slot) : BrowseBag(false);
                if (index >= 0) UseOutside(Inventory[index]);
                return;
            }
            Console.WriteLine("背包");
            for (int i = 0; i < Inventory.Count; i++)
            {
                // 标一下「选它会真的生效」，否则玩家分不清「执行」和「得到一句解释」。
                bool usable = Inventory[i] is IUseable;
                bool outside = Inventory[i] is IOutsideBattleUsable;
                Console.WriteLine(i + "." + Inventory[i] + (outside ? "[可用]" : usable ? "[仅战斗中]" : ""));
            }
            Console.WriteLine("-2. 丢弃");
            Console.WriteLine("-1. 返回");

            while (true)
            {
                int choice = ReadBagNumber();
                if (choice == -2)
                {
                    DiscardItem();
                    return;
                }
                if (choice == -1)
                {
                    ClearLog();
                    // 两种来源都走这里：玩家自己输 -1（返回），或输入流结束（ReadInt 置了
                    // _inputClosed 并返回 -1）。后者不需要另判 —— 再问一遍也只会立刻返回 -1。
                    return;
                }
                if (choice < 0 || choice >= Inventory.Count)
                {
                    Console.WriteLine("请从列表中选择道具。");
                    continue;
                }

                UseOutside(Inventory[choice]);
                return;
            }
        }

        private void UseOutside(Item item)
        {
                ClearLog();
                if (item is IOutsideBattleUsable && item is IUseable outsideUseable)
                {
                    // 这件道具声明了「战斗外也能用」（如一次性的镜子）：
                    // 真的执行效果，并像战斗路径一样立刻收尸（用完即从背包消失）。
                    // 传空列表 = 场上没有敌人；实现方必须做到不依赖怪物列表
                    // （接口注释里写明了这条义务）。
                    if (!outsideUseable.Use(this, [])) return;
                    if (PlaytestRecorder.Enabled)
                        PlaytestRecorder.Record("ITEM_USE", new { item.Id, item.Name, hp = Hp });
                    RemoveConsumedItems();
                    RefreshAfterItemUse();
                    return;
                }
                if (item is IUseable useable)
                {
                    // 其余道具自己解释「为什么现在不能用」（文案在各自类里，这里不认识具体道具）
                    useable.ExplainBattleOnly(this);
                }
                else
                {
                    Console.WriteLine(item.Name + " 无法直接使用。");
                }
        }

        /// <summary>
        /// 背包面板。返回 **true = 真的用掉了某个道具**（算一次行动）；
        /// false = 取消 / 空背包 / 被封住 / 选了个不能用的 —— 那些都不该消耗回合
        /// （Hyberty 2026-11-21：查背包不应消耗回合）。
        /// </summary>
        private bool OpenItems(List<Monster> monsters, int slot = -1)
        {
            // ★ 打开背包 = GUI 里"弹出面板、藏起主界面"（Hyberty 2026-11-21）。
            //   清掉日志，玩家看到的是一屏干净的背包清单，不会和刚才的战斗日志混在一起。
            ClearLog();

            // 未绑定或已耗尽的快捷键不触发封包效果。
            int quickIndex = slot >= 0 ? QuickIndex(slot) : -1;
            if (slot >= 0 && quickIndex < 0) return false;

            // 「搅乱泥沙」这类 debuff 会封住背包（Buff.BlocksInventory）。
            // 口径：**尝试一次就消费一次** —— 挡下来的这一下算它生效，之后 buff 消失
            // （1 回合的效果因此在玩家真正动手时兑现，而不是在大回合开场就白掉，
            //  见 MuddyWater 的类注释）。
            for (int i = 0; i < Buffs.Count; i++)
            {
                if (!Buffs[i].BlocksInventory) continue;

                Console.WriteLine("泥沙堵住了背包，暂时打不开。");
                Buffs.RemoveAt(i);
                RefreshBuffBox();
                return false;
            }

            if (slot >= 0 || TerminalPlay.SingleKey)
            {
                int index = slot >= 0 ? quickIndex : BrowseBag(true);
                return index >= 0 && UseBattleItem(Inventory[index], monsters);
            }
            int count = 0;
            foreach (Item i in Inventory)
            {
                // 被污染的条目仍然占编号（它还在背包里、还能拿去合成），
                // 但标签说清楚「这个本场用不了」，否则玩家会以为是 bug。
                if (i.Contaminated)
                {
                    Console.WriteLine(count + "." + i + "[被污染]");
                    count++;
                }
                else if (i is IUseable)
                {
                    Console.WriteLine(count + "." + i + "[可使用]");
                    count++;
                }
                else
                {
                    Console.WriteLine(count + "." + i);
                    count++;
                }
            }

            if (Inventory.Count == 0)
            {
                // 空背包没有任何合法编号，重问会死循环
                Console.WriteLine("背包是空的。");
                return false;
            }

            Console.WriteLine("-2. 丢弃");
            Console.WriteLine("-1. 返回");

            // 选错道具不再结束回合：重问直到选到合法编号为止
            // -2 是丢弃入口（Hyberty 2026-11-22 要求）。丢弃**不消耗回合**：
            // 它不改变战局，只是把没用的东西扔掉，为此罚一个回合不合理
            // （与「查背包不消耗回合」同一个理由，见本文件 OpenItems 的注释）。
            int choice;
            while (true)
            {
                choice = ReadBagNumber();
                if (choice == -1)
                {
                    // 直接返回。原来是 break，但那样 choice 仍是 -1，
                    // 紧接着的 Inventory[choice] 就会越界访问。
                    // 输入流结束（EOF）也走这条：同样返回、不消耗回合，不会空转。
                    return false;
                }
                if (choice == -2)
                {
                    DiscardItem();
                    return false;   // 丢弃不算行动
                }
                if (choice >= 0 && choice < Inventory.Count && Inventory[choice].Contaminated)
                {
                    // 被污染的道具本场战斗不可使用。
                    // 不在提示里解释「还能拿去合成」之类的补救办法 —— Hyberty：直接一句拒绝就够了。
                    Console.WriteLine("道具已被污染，战斗结束后才能用。");
                    continue;
                }
                if (choice >= 0 && choice < Inventory.Count) break;
                Console.WriteLine("请从列表中选择道具。");
            }

            // ★ 面板"关闭"的这一刻再清一次：接下来要打的是**使用结果**（谁掉血、谁中了什么）。
            //   为什么清在这里而不是方法返回时：返回之后再清会把刚打出来的效果播报一起擦掉 ——
            //   那恰恰是玩家最需要看的一屏。清在"清单已选完、效果还没开始"的缝隙上正好。
            ClearLog();

            return UseBattleItem(Inventory[choice], monsters);
        }

        private bool UseBattleItem(Item item, List<Monster> monsters)
        {
            ClearLog();
            if (item.Contaminated)
            {
                Console.WriteLine("道具已被污染，战斗结束后才能用。");
                return false;
            }
            if (item is IUseable useable)
            {
                if (item is IConfirmableUse confirmable && confirmable.ConfirmationMessage(this) is { } warning &&
                    ReadMenuInt(warning + " 1. 确定  0. 取消", true) != 1)
                    return false;

                if (item.Count <= 0 || !useable.Use(this, monsters ?? [])) return false;
                if (PlaytestRecorder.Enabled)
                    PlaytestRecorder.Record("ITEM_USE", new { item.Id, item.Name, hp = Hp });

                // 用完立刻收尸：把「数量归零 / 该转变」的道具当场处理掉，别再等下一个玩家回合。
                //
                // 为什么必须在这里做：IUseable.Use() 只负责扣 Count（如硫酸 / 水瓶 / 金属 / 碘片），
                // 而移除的时机原先**只**挂在 OnTurnStart → HandleChangeableItems 上。
                // 于是「用掉最后一瓶水」之后，本回合剩下的所有显示（敌人框、状态栏、日志）
                // 都还在背包里挂着一条「水瓶 x0」—— 直到下一回合开头才消失。
                // 那不是显示延迟 0.5 秒的问题：道具列表是玩家下一次 OpenItems 要按编号选的，
                // x0 的条目占着一个编号、还能被再次选中，点下去只会得到一句「你已经没有…」。
                //
                // 为什么判定必须用 ShouldRemove()：不能写 `if (item.Count == 0)`。
                // IChangeable 的语义是「数量归零后移出背包 / 变成别的」（CONVENTIONS 2.4），
                // 具体条件由各道具自己声明（ShouldRemove），Become 决定是否留下替代品。
                // 把条件写死成「Count == 0」会漏掉「还没用光但应该移除」的道具
                // （如将来某个道具在耐久耗尽时就该消失），所以这里只调用 c.ShouldRemove()，
                // 与回合末那条通路**走同一个判定**，绝不在使用路径上另立一套规则。
                //
                // 注意：走到这里意味着上面的 while 已经校验过编号合法，且 branch 确实执行了 Use()。
                // Hyberty输入无效编号 / -1 退出 / 非 IUseable 时都不会到这里，不会被误删。
                RemoveConsumedItems();

                // 再刷一次界面：Use 可能直接改了玩家状态（镜子的 Base 对换 / Hp 夹取），
                // 不刷的话状态框要等到下次挨打或下一回合才更新（见 RefreshAfterItemUse 的注释）。
                RefreshAfterItemUse();
                return true;      // 真的用掉了 —— 这才算一次行动
            }

            Console.WriteLine("这个道具不能直接使用。");
            return false;
        }

        /// <summary>
        /// 探索和战斗共用的丢弃入口（背包面板里选 -2 进来）。
        ///
        /// 流程：列背包 → 选编号 → 必要时问数量 → 直接丢弃 → 刷新界面。
        /// 数量询问是 **C 方案**（Hyberty 2026-11-22 选的）：堆叠道具（硫磺 x5）
        /// 要丢几个由玩家当场决定，而不是固定丢 1 个或整格。
        ///
        /// 丢弃**不消耗回合**：它不改变战局，只是把没用的东西扔掉。
        /// 所以本方法返回 void，调用方 <see cref="OpenItems"/> 固定 return false。
        ///
        /// 装备中的道具不能丢（<see cref="Accessories"/> 里挂着的那件）：
        /// 饰品栏和背包是两个列表，删掉背包里的实例会让被动加成突然少一条，
        /// 而玩家在背包界面里看不到这件事 —— 所以直接拦住，让他先去饰品栏卸下。
        /// 判定按 <see cref="Item.Id"/> 而不是实例引用：某个类型只要有一件挂在饰品栏上，
        /// 背包里同 ID 的那堆也不许丢（现在同一 ID 的实例只有一份，将来不保证）。
        /// </summary>
        private void DiscardItem()
        {
            ClearLog();
            if (Inventory.Count == 0)
            {
                Console.WriteLine("背包是空的。");
                return;
            }

            Console.WriteLine("丢弃道具");
            for (int i = 0; i < Inventory.Count; i++)
            {
                Console.WriteLine(i + "." + Inventory[i]);
            }
            Console.WriteLine("-1. 返回");

            int choice;
            while (true)
            {
                choice = ReadMenuInt("选择要丢弃的道具");
                if (choice == -1) return;
                if (choice >= 0 && choice < Inventory.Count) break;
                Console.WriteLine("请从列表中选择道具。");
            }

            DiscardAt(choice);
        }

        private void DiscardAt(int choice)
        {
            Item item = Inventory[choice];
            if (IsEquipped(item))
            {
                Console.WriteLine(item.Name + " 已装备，先卸下再丢弃。");
                return;
            }

            // 问数量：非堆叠道具恒为 1，不用问。
            int amount = item.Count;
            if (item.IsStackable && item.Count > 1)
            {
                while (true)
                {
                    int input = ReadMenuInt("丢弃数量（最多 " + item.Count + " 个，-1 取消）");
                    if (input == -1) return;
                    if (input >= 1 && input <= item.Count)
                    {
                        amount = input;
                        break;
                    }
                    Console.WriteLine("请输入有效数量，或输入 -1 取消。");
                }
            }

            ClearLog();

            lock (_radiationGate)
            {
                item.Count = Math.Max(0, item.Count - amount);
                if (item.Count == 0) Inventory.RemoveAt(choice);
            }

            Console.WriteLine("丢弃了 " + item.Name + " x" + amount + "。");

            // 丢掉的可能是加成来源（虽然装备中的已经拦住了，但配方材料之类会影响
            // 合成表显示），重算一次派生值并与其它道具路径走同一套收尾。
            RefreshAfterItemUse();
        }

        /// <summary>
        /// 这件道具当前是否挂在饰品栏上。
        /// 按 <see cref="Item.Id"/> 比，不按实例引用 —— 理由见 <see cref="DiscardItem"/>。
        /// </summary>
        private bool IsEquipped(Item item)
        {
            foreach (Item equipped in Accessories)
            {
                if (equipped.Id == item.Id) return true;
            }
            return false;
        }

        /// <summary>
        /// 每个玩家回合结算一次「背包里所有与回合数有关的道具」：
        /// 高温房间每回合只推进第一组木头的计数器，烧成的木炭在遍历结束后入包。
        /// ITurnCount 道具先推进计数器，
        /// 再立刻判断 IChangeable 是否该转变/移除，需要转变的产物统一在遍历结束后入包，
        /// 避免边遍历边修改 Inventory。
        ///
        /// ⚠️ 「推进计数器」与「收尸」必须**逐项交替**（先推进、再收这一项），
        /// 不能拆成「全推进一轮、再收尸一轮」：某个道具的计数推进可能正好把自己用到 0
        /// 那种道具应当在**本轮**就被收走，而拆成两轮会让它多留一轮。
        /// 这里只把收尸那一步抽成 <see cref="TryRemoveIfConsumed"/>（与「用完立刻收尸」共用判定），
        /// 交替顺序逐字保留。
        /// </summary>
        private void HandleChangeableItems(EnvType envType)
        {
            List<Item> toAdd = [];
            bool heatWood = CurrentRoom?.IsHot == true;
            List<string> heating = heatWood ? [] : null;
            for (int i = 0; i < Inventory.Count; i++)
            {
                Item item = Inventory[i];
                if (heatWood && item is Wood { Count: > 0 } wood)
                {
                    heatWood = false;
                    lock (_radiationGate)
                    {
                        if (wood.HeatOneTurn())
                        {
                            toAdd.Add(new Charcoal(1));
                            if (wood.Count == 0) Inventory.RemoveAt(i--);
                        }
                        else heating.Add($"木炭 {wood.Change}");
                    }
                    continue;
                }
                if (item is ITurnCount turnCount)
                {
                    turnCount.OnBattleStart(this, envType);
                    if (item is Sulphur { Change: > 0 } sulphur)
                        heating?.Add($"热硫 {sulphur.Change}");
                }
                // 收尸后 i-- 让本次循环重看同一个下标（列表左移了一格）—— 与原先一致
                if (TryRemoveIfConsumed(Inventory, i, toAdd)) i--;
            }
            // 只合并倒计时，转化完成时由 AddItem 播报实际入包数量。
            if (heating is { Count: > 0 })
                Console.WriteLine($"高温剩余回合 · {string.Join("  ", heating.Distinct())}");
            foreach (Item newItem in toAdd)
            {
                AddItem(newItem);
            }
        }

        /// <summary>
        /// 若 <paramref name="list"/> 的 <paramref name="index"/> 处道具满足
        /// <see cref="IChangeable.ShouldRemove"/>（「数量归零后移出 / 变成别的」，
        /// 判定归各道具自己声明），就把它移出该列表，
        /// 产物（<see cref="IChangeable.Become"/>）收进 <paramref name="toAdd"/> 由调用方统一入包。
        /// 返回是否发生了移除（调用方据此决定要不要 `i--`）。
        ///
        /// 为什么收列表参数而不是写死 Inventory：收尸通路后来多了一条
        /// （饰品栏里的斗篷破损，见 <see cref="RemoveBrokenEquippedItems"/>），
        /// 而「怎么判断该走、走到哪去」只应该有一处实现 —— 抄第二份早晚会分叉。
        ///
        /// 为什么判定必须走 ShouldRemove()：不能写 `if (item.Count == 0)` —— 那会漏掉
        /// 「还没用光但应该移除」的道具，等于在使用路径上另立一套与回合末不同的规则。
        /// 三条收尸通路（回合末 / 用完一次 / 装备在受伤通知里用坏自己）走同一个判定，
        /// 正是因为收尸条件只有一处定义。
        /// </summary>
        private bool TryRemoveIfConsumed(List<Item> list, int index, List<Item> toAdd)
        {
            Item item = list[index];
            if (item is not IChangeable c || !c.ShouldRemove()) return false;

            Item replacement = c.Become();
            if (replacement != null)
            {
                toAdd.Add(replacement);
            }
            lock (_radiationGate) list.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 扫一个道具列表，收走所有满足 <see cref="IChangeable.ShouldRemove"/> 的道具。
        /// 产物（<c>Become()</c>）只收集、不入包 —— 由调用方在遍历结束后统一处理，
        /// 免得边遍历边改列表。返回是否收过东西（调用方据此决定要不要重算派生值）。
        /// </summary>
        private bool SweepConsumed(List<Item> list, List<Item> toAdd)
        {
            bool removed = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (TryRemoveIfConsumed(list, i, toAdd))
                {
                    removed = true;
                    i--;   // 列表左移了一格，重看同一个下标
                }
            }
            return removed;
        }

        /// <summary>
        /// 收走背包里所有「该走了」的道具 —— 两个使用入口（<see cref="OpenItems"/> 战斗内、
        /// <see cref="ExplainItemsOutsideBattle"/> 战斗外用掉一次性道具）之后都会调用它，
        /// 免得「用掉最后一瓶水」之后背包里还挂着一条可被重新选中的「水瓶 x0」，
        /// 一直等到下一个玩家回合的 <see cref="HandleChangeableItems"/> 才消失。
        ///
        /// 只做收尸，不推进 ITurnCount —— 那是「回合」的事，不是「用了一次」的事。
        /// </summary>
        private void RemoveConsumedItems()
        {
            List<Item> toAdd = [];
            SweepConsumed(Inventory, toAdd);
            foreach (Item newItem in toAdd)
            {
                AddItem(newItem);
            }

            // 收尸可能把「放射性矿物」整个移除了（它是材料，被合成吃掉时 Count 归零）——
            // 辐射账要跟着重建，否则 Buff 框里会挂着一个已经不发作的辐射。
            SyncRadiationBuff();
        }

        public int CountItemById(int id)
        {
            lock (_radiationGate)
            {
                long total = 0;
                foreach (Item item in Inventory)
                    if (item.Id == id) total += Math.Max(0, item.Count);
                return (int)Math.Min(int.MaxValue, total);
            }
        }

        /// <summary>
        /// 镜子(45) 的效果②：**背包里各道具的数量整体轮换一格**。
        ///
        /// 规则（Hyberty原话）：「记录当前道具位置 将第 n 个道具数量变成第 n+1 个道具数量，
        /// 最后一个与第一个交换（0→1→2→3…）」。
        ///
        /// 两个必须的细节：
        ///   ① **先拍快照再写**。直接一边读一边写会把同一个数量连续搬好几格
        ///      （第 1 格拿到第 2 格、第 2 格又拿到"已经被改过的第 3 格"之类），
        ///      结果不是轮换而是全变成同一个数。快照 = Hyberty说的「记录当前道具位置」。
        ///   ② **超过堆叠上限就夹到上限**（Hyberty裁定）。这样非堆叠道具
        ///      （`MaxStack` = 1，`Count` 恒为 1 的不变量，见 CONVENTIONS 2.4）
        ///      不会被赋成 20 这种值 —— 夹一下就不变量也不会破。
        ///
        /// 空背包 / 只有一个道具时轮换没有意义，直接返回（避免下面取模的边界讨论）。
        /// 镜子自己在调用前已经被移除（Hyberty裁定「镜子先移除再轮」），所以它不占位。
        /// </summary>
        public void RotateInventoryCounts()
        {
            int n = Inventory.Count;
            if (n < 2)
            {
                return;
            }

            int[] snapshot = new int[n];
            for (int i = 0; i < n; i++)
            {
                snapshot[i] = Inventory[i].Count;
            }

            for (int i = 0; i < n; i++)
            {
                int next = snapshot[(i + 1) % n];       // 最后一格取第 0 格 → 首尾相连
                Inventory[i].Count = Math.Min(next, RecipeBook.MirrorLimit(Inventory[i]));
            }
        }

        /// <summary>
        /// 从背包扣除指定 ID 的若干个道具（跨多个堆叠扣），数量归零的堆叠直接移除。
        /// 调用前先整体校验总量，避免扣到一半发现不够、留下「扣了一半」的状态。
        /// </summary>
        public void ConsumeItem(int id, int amount)
        {
            // 先检查总数量是否足够
            if (CountItemById(id) < amount)
            {
                Console.WriteLine("道具数量不足！");
                return;
            }
            int remaining = amount;
            for (int i = 0; i < Inventory.Count && remaining > 0; i++)
            {
                Item item = Inventory[i];
                if (item.Id == id)
                {
                    int deduct = Math.Min(item.Count, remaining);
                    item.Count -= deduct;
                    remaining -= deduct;
                    if (item.Count <= 0)
                    {
                        RemoveInventoryItemAt(i);
                        i--;
                    }
                }
            }
            SyncRadiationBuff();
            RecomputeStats();
        }

        /// <summary>
        /// 按道具 ID 取**显示名**（配方材料列表用的就是它）。
        ///
        /// 查找顺序：**背包里的实例** → <see cref="ItemFactory"/> 的表 → 「未知道具(ID n)」。
        ///
        /// ⚠️ 为什么必须有第二步（这是一个真 bug 的修复）：
        ///   原先只查背包，查不到就 `return "null"` —— 于是一份配方只要材料还没到手，
        ///   合成表就显示「(nullx3)」。那个 `"null"` 还是个**字符串**，
        ///   拼接不会崩、也不会报错，玩家只会以为是界面坏了（探针里全表都是 null）。
        ///   名字是道具的固有属性，跟玩家有没有它毫无关系 —— 所以应当问工厂，而不是问背包。
        ///
        /// 为什么先查背包：将来若允许改名/带词缀（"生锈的铁剑"），实例上的名字优先。
        /// </summary>
        public string GetItemNameById(int id)
        {
            foreach (Item item in Inventory)
            {
                if (item.Id == id)
                {
                    return item.Name;
                }
            }
            return ItemFactory.NameOf(id) ?? "未知道具(" + id + ")";
        }
    }
}
