// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment;
using LostCompound.Rooms;
using LostCompound.Items;
using LostCompound.Monsters;
using LostCompound.Monsters.Capabilities;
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

namespace LostCompound.Tools.Players
{
    public partial class Player
    {

        /// <summary>
        /// 护盾值（本次改动：整套替换掉原来的 `public int Block` 次数制）。
        ///
        /// 语义：护盾 = 「额外的血量」。受伤时**先扣盾，盾不够扣的部分才扣血**。
        /// 与旧 Block 的区别：旧机制 1 点 Block 完全免疫一次伤害（哪怕 999 点），
        /// Hyberty裁定「太超模」，所以改成按点数消耗的护盾值制。
        ///
        /// 为什么是 double：与 Hp / Def / Atk 一致，将来做「按比例给盾」的装备不用再改类型。
        /// </summary>
        public double Shield { get; set; }

        /// <summary>
        /// 只保留较高的护盾值，重复施加不会累加。
        /// </summary>
        public void AddShield(double amount) => Shield = Math.Max(Shield, amount);

        private double DefenseShield => DifficultyValues.DefenseShield(Def);
        private int _defenseTurns;
        private double _defenseRemaining;

        private void Defend()
        {
            double amount = DefenseShield;
            AddShield(amount);
            _defenseTurns = 2;
            _defenseRemaining = Math.Max(_defenseRemaining, amount);
            if (PlaytestRecorder.Enabled)
                PlaytestRecorder.Record("DEFEND", new { amount, remaining = _defenseRemaining, shield = Shield });
            Console.WriteLine($"护盾 {Shield:0.#}");
            RefreshStatus();
        }

        /// <summary>
        /// 本局累计的战斗次数（设计：每进入一场战斗 +1）。
        ///
        /// 用于对局统计。怪物数量由地图层数决定。
        ///
        /// 语义与生命周期：
        ///   · **累加**语义（CONVENTIONS 2.3），所以出口是 <see cref="AddFightCount"/>，
        ///     不在外部直接赋值；
        ///   · 新局从 0 开始，续玩时恢复存档计数；
        ///   · 计数点在 <see cref="SetInBattle(bool)"/> 的 `true` 分支 ——
        ///     Tools.RunBattle 每场战斗只调用一次 SetInBattle(true)（见那里的 try/finally），
        ///     所以不会重复计数；调试战斗同样算一场。
        ///   · 水淹洞穴的假人战斗也计数：它就是一场真实战斗，只是怪是占位实现。
        /// </summary>
        public int FightCount { get; private set; }

        /// <summary>战斗计数 +1，见 <see cref="FightCount"/>（累加语义用方法，CONVENTIONS 2.3）。</summary>
        public void AddFightCount() => FightCount++;

        /// <summary>
        /// 玩家受伤。
        ///
        /// 结算顺序（本次裁定）：**先 DEF 减免 →（装备减伤）→ 再吃盾**。
        /// 括号里那一步是后加的 <see cref="IDamageReduction"/> 通道（斗篷 20% 免伤），
        /// 为什么排在这里见方法体里的注释；**「DEF 先于盾」这条既有顺序没有改动**。
        /// 理由：若反过来「先吃盾再 DEF 减免」，盾会被防御白吃一部分 ——
        ///   例：打来 10 点、DEF = 5（系数 0.5，即减免 2.5）、盾 = 5。
        ///     先 DEF：10 - 2.5 = 7.5 最终伤害 → 盾抵 5 → 掉血 2.5（盾刚好用完）
        ///     先吃盾：盾 5 全吃掉 10 里的 5 → 剩 5 再过 DEF → 掉血 2.5
        ///   两者这里看似一样，但换成「盾 = 20」就露馅了：
        ///     先 DEF：10 - 2.5 = 7.5，盾剩 12.5，这刀盾只花了 7.5
        ///     先吃盾：盾按原始伤害吃满 10（盾剩 10），DEF 那 2.5 完全没轮到 ——
        ///            等于盾替 DEF 垫了钱，盾越多、DEF 越白拿
        ///   即「先吃盾」时 DEF 的减免会被盾挡住而作废；
        ///   「先 DEF」则让盾按最终伤害 1:1 抵扣，数值直观、可预期。
        ///
        /// 盾与血的关系：盾就是额外血量，扣完盾才动 Hp（见下面 AbsorbWithShield 的逻辑）。
        /// </summary>
        /// <returns>玩家**实际掉的血量**（被盾全挡下时为 0）。吸血类怪物要用这个数，
        ///          拿名义攻击力去算会让「盾挡住也照样吸血」——见 <see cref="TakeDamageIgnoringDefenseAndShield"/>。</returns>
        public double TakeDamage(double dmg)
        {
            return ApplyIncomingDamage(dmg, ignoreDefenseAndShield: false);
        }

        /// <summary>
        /// **无视 DEF 与护盾**的伤害（硫磺怪在高温房间里的攻击，Hyberty 2026-11-08 裁定）。
        ///
        /// 「无视」的范围严格按裁定来，只跳过两样：
        ///   · **DEF 减免**（<see cref="Calculator.ApplyDefense"/> 不做）；
        ///   · **护盾抵扣**（盾值不动，伤害直接落到 Hp）。
        /// 装备的减伤（<see cref="IDamageReduction"/>，如斗篷 20%）**仍然生效** ——
        /// 它是「另一条独立的减免通道」，裁定里没有点名要跳过它。
        /// 如果以后要让这招连减伤一起无视，改一个实参即可（见 <see cref="ApplyIncomingDamage"/>）。
        ///
        /// 仍然算「受伤」：血真掉了就通知 <see cref="IOnDamaged"/>（斗篷按次数记耐久的口径不变），
        /// 状态栏照常刷新。
        /// </summary>
        public double TakeDamageIgnoringDefenseAndShield(double dmg)
        {
            return ApplyIncomingDamage(dmg, ignoreDefenseAndShield: true);
        }

        /// <summary>
        /// **机制伤**：无视 DEF、无视护盾、**也不触发「受伤」通知**（斗篷不计数），只扣血 + 播报。
        ///
        /// 为什么不能拿 <see cref="TakeDamageIgnoringDefenseAndShield"/> 顶替：
        /// 那条路的尾巴上有 <c>NotifyDamaged()</c>，会把这一跳算进斗篷的「受伤 50 次」里。
        /// 活棱镜的反弹伤害按设计（Hyberty 2026-11-22 设计书）明确要求「不触发受伤判定」——
        /// 玩家是被自己的刀弹了一下，不是被怪物打到，斗篷不该因此磨损。
        ///
        /// 与 <see cref="ApplyRadiationDamage"/> 的区别：那条是给后台线程用的、连播报都不打；
        /// 这条在主线程的战斗流程里跑，**要播报**（玩家得知道自己为什么掉血）。
        ///
        /// 状态栏与 Buff 框照常刷新：血变了就得看得见，这一点和别的受伤通路一致。
        /// </summary>
        /// <returns>实际扣掉的血量。</returns>
        public double TakeMechanicDamage(double dmg)
        {
            if (InMonsterTurn) dmg *= Difficulty.FatalMonsterDamageMultiplier;
            if (dmg <= 0) return 0;
            if (NuclearProtected) return 0;

            // ⚠️ 扣血必须进同一把锁（与 ApplyRadiationDamage 共用 _radiationGate）。
            //    `Hp = Math.Max(0, Hp - dmg)` 是读-改-写，不是原子操作：
            //    放射性区域有一个后台线程每 100ms 也在减 Hp，两边同时改就会丢一次扣血。
            //    打印与刷新留在锁外 —— 那些操作会往控制台写，圈进锁里没有意义还容易死锁。
            lock (_radiationGate)
            {
                Hp = Math.Max(0, Hp - dmg);
                if (Hp <= 0) TryNuclearDeathSave();
            }

            Console.WriteLine("你受到 {0:F1} 点伤害。", dmg);

            RefreshStatus();
            RefreshBuffBox();
            return dmg;
        }

        /// <summary>
        /// 放射性区域的后台计时线程专用：**只扣血，别的什么都不做**。
        ///
        /// 为什么不能直接调 <see cref="TakeDamageIgnoringDefenseAndShield"/>：
        /// 那条路会走完整的受伤结算 —— 打印伤害明细、通知斗篷（<c>IOnDamaged</c>）、
        /// 刷新状态栏、可能触发死亡文案。这些全都会**往控制台写**，而这里是从
        /// 后台线程调用的：两处同时写光标位置会让画面串行、把你正在输入的那一行糊掉。
        ///
        /// 所以这里只做一件事：在锁里把 Hp 减掉，返回扣完之后的血量。
        /// 播报由调用方塞进线程安全的队列，等主线程下次刷屏时再画进信息框。
        ///
        /// 放射线**无视 DEF 与护盾**（它不是"攻击"，躲不掉也挡不住），
        /// 这也顺带避开了「盾被后台线程改掉」的竞态。
        ///
        ///   ⚠️ **扣血前先问碘片**（<see cref="TryBlockRadiation"/>）：连挡下也算在
        ///      这把锁里，否则「后台线程已经决定扣血、主线程同时把碘片吃了」会两件事都发生。
        /// </summary>
        internal (double RemainingHp, int? IodineUsesLeft, bool Damaged) ApplyRadiationDamage(double amount)
        {
            lock (_radiationGate)
            {
                if (Hp <= 0) return (Hp, null, false);
                if (NuclearProtected) return (Hp, null, false);

                // 碘片免疫：吃掉一次耐久，这次就不扣了。
                if (TryBlockRadiation())
                {
                    int usesLeft = MedicineRadiationBlocks + Inventory.OfType<IodineTablet>().Sum(tablet => tablet.RemainingUses);
                    return (Hp, usesLeft, false);
                }

                Hp = Math.Max(0, Hp - amount);
                if (Hp <= 0) TryNuclearDeathSave();
                return (Hp, null, true);
            }
        }

        /// <summary>
        /// 背包里有没有还没用完的碘片；有就吃掉一次耐久并返回 true。
        ///
        /// 为什么在**扣血那一刻**才消耗次数，而不是玩家吃碘片时：
        ///   文档写的是「免疫 3 次辐射扣血」，次数对应的是**扣血事件**。
        ///   吃下去就扣的话，玩家在安全区（30 秒房）白吃 3 次，等于浪费。
        ///   现在的语义是：吃碘片 = 挂一个「下次辐射免疫」的标记，标记用一次少一次。
        ///
        /// 为什么扫背包而不是挂一个 buff：
        ///   碘片是消耗品、耐久是**道具自己的**状态（`ItemState` 已经负责存档），
        ///   再做一个 buff 就要把耐久同步两份，读档/丢弃时容易对不上。
        /// </summary>
        private bool TryBlockRadiation()
        {
            if (MedicineRadiationBlocks > 0)
            {
                MedicineRadiationBlocks--;
                return true;
            }
            foreach (Item item in Inventory)
            {
                if (item is IodineTablet tablet && tablet.ConsumeForRadiation())
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>辐射扣血的锁。见 <see cref="ApplyRadiationDamage"/>。</summary>
        private readonly object _radiationGate = new();

        private void RemoveSpentIodine()
        {
            lock (_radiationGate)
            {
                Inventory.RemoveAll(item => item is IodineTablet && item.Count <= 0);
            }
        }

        internal double Heal(double amount)
        {
            lock (_radiationGate)
            {
                double before = Hp;
                if (before <= 0) return 0;
                Hp = Math.Min(BaseHp, before + amount);
                return Hp - before;
            }
        }

        /// <summary>
        /// 受伤的统一结算入口。<see cref="TakeDamage"/> 与
        /// <see cref="TakeDamageIgnoringDefenseAndShield"/> 只差一个开关，
        /// 所以两者必须共用这段代码 —— 各写一份的话，「盾挡下时不通知受伤」「减伤排在盾前」
        /// 这些口径早晚会在其中一条上走样。
        /// </summary>
        internal void TakeRepeatedDamage(double damage, int hits)
        {
            double total = 0;
            int resolved = 0;
            for (; resolved < hits && IsAlive; resolved++)
                total += ApplyIncomingDamage(damage, false, summarize: true);
            Console.WriteLine($"连续受到 {resolved} 次攻击，共 {total:F1} 点伤害。");
            RefreshStatus();
            RefreshBuffBox();
        }

        private double DamageBeforeShield(double dmg, bool pierce, out double defSave)
        {
            double result = pierce ? dmg : Math.Max(dmg * 0.5, Calculator.ApplyDefense(Def, dmg));
            defSave = dmg - result;
            result *= DamageReductionMultiplier() * (CurrentEnvironment?.IncomingDamageMultiplier ?? 1.0);
            foreach (var buff in Buffs)
                result *= buff.DamageFactor;
            return result;
        }

        private bool HasChainArmor => Inventory.Any(item => item is ChainArmor) ||
                                      Accessories.Any(item => item is ChainArmor);

        internal double PreviewHpLoss(Monster.StrikePreview strike, ref double shield)
        {
            double raw = strike.Damage * Difficulty.FatalMonsterDamageMultiplier;
            if (strike.Mechanic) return raw;
            if (NuclearProtected) return 0;
            double total = DamageBeforeShield(raw, strike.Pierce, out _) * strike.Hits;
            double absorbed = strike.Pierce ? 0 : Math.Min(shield, total);
            shield -= absorbed;
            return (total - absorbed) * (HasChainArmor ? ChainArmorDelay.ImmediateRatio : 1);
        }

        // 连击在界面合并显示，记录器仍按每一击保留减伤和延迟伤害。
        private static void RecordDamage(double raw, double defense, double afterModifiers, double blocked, double immediate)
        {
            if (!PlaytestRecorder.Enabled) return;
            PlaytestRecorder.Record("DAMAGE", new
            {
                raw, defense, otherReduction = raw - defense - afterModifiers,
                blocked, immediate, delayed = afterModifiers - blocked - immediate
            });
        }

        private double ApplyIncomingDamage(double dmg, bool ignoreDefenseAndShield, bool summarize = false)
        {
            if (InMonsterTurn) dmg *= Difficulty.FatalMonsterDamageMultiplier;
            if (NuclearProtected) return 0;
            double shieldAtEntry = Shield;
            double realDmg = DamageBeforeShield(dmg, ignoreDefenseAndShield, out double defSave);

            // 无视护盾时不进「盾挡下」那条分支，也不清盾 —— 盾原样留着
            if (!ignoreDefenseAndShield && Shield >= realDmg)
            {
                // 盾够厚：完全挡住，血量一点不掉
                Shield -= realDmg;
                UpdateDefenseRemaining(Math.Min(_defenseRemaining, Shield), "absorbed");
                RecordDamage(dmg, defSave, realDmg, realDmg, 0);
                if (!summarize && realDmg > 0)
                    Console.WriteLine($"护盾挡下 {realDmg:0.#}");
                // ⚠️ 这条提前 return 上**不**通知装备「受伤了」（IOnDamaged）：本项目的口径是
                //   「真的受伤 = 血被扣了」，被盾全挡下的一跳并没有打到身上，斗篷的耐久
                //   （受伤 50 次后破损）不该因为盾厚而被消耗。realDmg 为 0（如 100% 减伤）也走这里。
                if (!summarize) RefreshStatus();
                return 0;                  // 血一点没掉：吸血类怪物按这个数算，就吸不到血
            }

            // 盾不够（或没盾）：先清空盾，剩下的才扣血
            // 无视护盾时 Shield 原样不动，全额打在血上。
            double remaining = ignoreDefenseAndShield ? realDmg : realDmg - Shield;
            if (!ignoreDefenseAndShield)
            {
                Shield = 0;
                UpdateDefenseRemaining(0, "absorbed");
            }
            if (remaining > 0 && HasChainArmor)
            {
                double immediate = remaining * ChainArmorDelay.ImmediateRatio;
                AddBuff(new ChainArmorDelay(remaining - immediate));
                remaining = immediate;
            }
            lock (_radiationGate)
            {
                Hp -= remaining;
                if (Hp <= 0) TryNuclearDeathSave();
            }
            double shieldSave = ignoreDefenseAndShield ? 0 : shieldAtEntry;
            RecordDamage(dmg, defSave, realDmg, shieldSave, remaining);
            if (!summarize)
            {
                string blocked = shieldSave > 0 ? $"  盾 -{shieldSave:0.#}" : "";
                Console.WriteLine($"你 -{remaining:0.#} HP{blocked}");
            }

            // ── 装备的「受伤」通知（IOnDamaged，如斗篷按次数记耐久）──
            // 为什么只写在这一条分支里：这是「血真的掉了」唯一的分支 ——
            //   上面盾全挡下的那条提前 return 不发通知（口径见那里的注释）。
            //   于是「受伤一次」= 「Hp 被扣一次」，与这一跳多少点、来源是什么
            //   （普攻 / 流血 / 环境扣血 / 毒气弹自伤…）都无关：凡是最终扣到血的都算一次。
            // 为什么走能力位接口而不是 `is Cloak`：与 IDamageReduction / IShieldSource 同一思路，
            //   将来别的「挨打 N 次后爆掉 / 变身」的道具实现同一个接口即可，Player 不认识具体道具类。
            // 为什么排在 RefreshStatus 之前：通知可能让斗篷破损并被收走（装备少一件、DEF 会变），
            //   刷新放在它后面，状态栏显示的才是收走之后的防御值。
            NotifyDamaged();
            RegisterRhythmDamage();

            if (!summarize) RefreshStatus();
            // 玩家身上可能有 buff 在结算中（如流血每回合走 TakeDamage），
            // 这里顺手刷新一次 Buff 框，保证「结算完的那一跳」马上反映到框里。
            if (!summarize) RefreshBuffBox();

            return remaining;              // 实际掉的血量（吸血类怪物用这个数）
        }

        /// <summary>
        /// 通知所有生效中的装备「玩家这一跳真的受伤了（`Hp` 已被扣）」——
        /// 由 <see cref="TakeDamage"/> 在扣血分支里调用一次；被盾全挡下的那一跳不调用。
        ///
        /// 为什么需要这条通道：另外两条装备通道都拿不到「又挨了一下」这个**事件** ——
        ///   <see cref="IEquippable"/> 只在重算派生值时被调用（次数与挨打无关），
        ///   <see cref="IDamageReduction"/> 只回答「这一跳打几折」（可以被读很多次却一次伤害都没发生）。
        /// 斗篷(27) 的「受伤 50 次后破损」要的是次数，只能由受伤入口显式通知，见 <see cref="IOnDamaged"/>。
        ///
        /// 遍历哪批道具：走 <see cref="ForEachEquippedItem"/>（**背包 + 饰品栏**）——
        ///   与 IEquippable / IShieldSource / IDamageReduction 扫同一批，各写一遍早晚漏一处。
        ///
        /// 通知与收尸分两步：通知可能让道具把自己用坏（斗篷记满 50 次），
        ///   但**不能在遍历中改 Inventory / Accessories** —— 所以这里只记「有没有人坏掉」，
        ///   遍历结束再统一走 <see cref="RemoveBrokenEquippedItems"/>
        ///   （判定仍旧只走 IChangeable.ShouldRemove，与另外两条收尸通路同源）。
        /// </summary>
        private void NotifyDamaged()
        {
            bool broke = false;
            ForEachEquippedItem(item =>
            {
                if (item is not IOnDamaged listener) return;
                listener.OnDamaged(this);
                if (item is IChangeable c && c.ShouldRemove()) broke = true;
            });

            if (broke) RemoveBrokenEquippedItems();
        }

        /// <summary>
        /// 玩家身上所有装备提供的**总减伤系数**（0.8 = 这一跳只吃 80%），
        /// 由 <see cref="TakeDamage"/> 在 DEF 之后、盾之前乘上去。
        ///
        /// 遍历哪批道具：走 <see cref="ForEachEquippedItem"/>（**背包 + 饰品栏**）——
        ///   与 IEquippable / IShieldSource 扫同一批。各写一遍遍历早晚会漏掉一处
        ///   （漏了饰品栏时「放进饰品栏的斗篷不减免」不报错、不崩溃，只是安静地失效）。
        ///
        /// 多件怎么叠加：**连乘** —— 系数 = Π(1 - ratio)。
        ///   项目里没有同类先例（怪物那边 <c>Monster.ApplyDamageImmunity</c> 是「开打前写进怪物的
        ///   单个免疫比例」，环境只给一份，压根不存在叠加问题），所以这条是本次新定的：
        ///     · 相加：2 件斗篷 = 40%，5 件 = 100% —— 直接无敌，一件饰品就能把数值打穿；
        ///     · 连乘：2 件 = 36%，5 件 = 67%，永远到不了 100%，且「第二件收益递减」符合直觉，
        ///       不必再额外加一个上限规则兜底。
        /// 每件的比例先夹到 0..1：道具误写越界值只会被当作 0% / 100%，不会变成负系数（加伤）。
        /// </summary>
        private double DamageReductionMultiplier()
        {
            double multiplier = 1.0;
            ForEachEquippedItem(item =>
            {
                if (item is IDamageReduction reduction)
                {
                    multiplier *= 1.0 - Math.Clamp(reduction.DamageReductionRatio(this), 0.0, 1.0);
                }
            });
            return multiplier;
        }

        /// <summary>
        /// 周期性伤害（DOT）的受伤入口 —— **只有明确的「每回合持续扣血」结算才走这里**。
        /// 目前唯一的调用点是 <see cref="LostCompound.Buffs.BleedBuff"/> 的玩家侧 OnTurnTick。
        ///
        /// 「怎么区分 DOT 和普通攻击伤害」就是本方法存在的全部理由，三种做法的取舍：
        ///   · **另开入口（本做法）**：信息由结算点自己声明 —— 流血知道自己是一跳 DOT。
        ///     普通攻击那条路一个字都不用改；将来漏了某条 DOT，最坏结果是「那个效果没被吸收」，
        ///     不会反过来污染普通伤害的判定。
        ///   · `TakeDamage(dmg, bool isDot = false)`：默认 false 意味着**任何漏改的调用点都静默
        ///     变成「非 DOT」**。现在 p.TakeDamage 有二十来处（6 只怪物的攻击、环境判负、
        ///     毒气弹自伤、放射性矿物…），而且怪物侧还得跟着改签名 —— 风险明显更大。
        ///   · 在 Player 上放「正在结算 DOT」的开关：隐式状态，嵌套调用
        ///     （如放射性矿物在回合头扣血）会把标记串台，事后极难查。
        ///
        /// 结算顺序：**先由 IDotAbsorber 吃，剩下的才走 <see cref="TakeDamage"/>**
        /// （DEF → 装备减伤 → 盾 → 血）。被吸收掉的部分不过 DEF、不动盾 ——
        /// 「吸收」的语义就是这些伤害根本没打到身上。
        /// 吸收判定用的是**原始 DOT 值**（还没过 DEF），理由：
        ///   DEF / 盾都在 TakeDamage 内部，想先算最终伤害就得把它整套拆出来；
        ///   而这条通道的账本记的是「DOT 这一跳打来多少点」，这个口径最直观、也最好向玩家解释。
        ///
        /// ⚠️ 现状：**目前没有任何道具实现 <see cref="IDotAbsorber"/>** ——
        ///   斗篷(27) 的破损机制已按Hyberty新裁定从「累计吸收 20 点 DOT」改成「受伤 50 次」
        ///   （走 <see cref="IOnDamaged"/>，那是**结算完之后**的事件通道，与本方法
        ///   「结算之前吃掉伤害」的口径正交，没有合并）。
        ///   所以本方法现在是一条**纯转发**（没有吸收者时 remaining 恒等于 dmg）。
        ///   它与 IDotAbsorber 的去留（保留作扩展点 / 整体删除）**待Hyberty裁定，先原样保留**。
        /// </summary>
        public void TakeDotDamage(double dmg)
        {
            double remaining = dmg;
            bool absorberBroke = false;

            ForEachEquippedItem(item =>
            {
                if (remaining <= 0) return;                       // 已经被前面的吸收者吃光
                if (item is not IDotAbsorber absorber) return;

                // 夹进 [0, remaining]：道具误返回越界值时既不会凭空多吸收、也不会把伤害变成负数
                double absorbed = Math.Clamp(absorber.AbsorbDot(this, remaining), 0.0, remaining);
                remaining -= absorbed;

                // 吸收过程中可能把自己用坏（道具自己的 ShouldRemove 说了算）。
                // 这里只记录、遍历结束再收走 —— 边遍历边改 Inventory / Accessories 会漏项。
                if (item is IChangeable c && c.ShouldRemove()) absorberBroke = true;
            });

            if (absorberBroke) RemoveBrokenEquippedItems();

            // 全被吸收时不用再走受伤管线：不扣血、不弹「你受到 X 点伤害」
            if (remaining > 0) TakeDamage(remaining);
        }

        private double NextAttackDamage()
        {
            double damage = EnchantedDamage(ActiveMagicSword, Calculator.CalculateAttack(Str, Atk));
            if (ReverseMedicineTurns > 0 && !ReverseMedicinePending)
                damage *= 1 + (70 + GameProgress.Layer) / 100.0;
            return damage * NextRhythmMultiplier;
        }

        internal double PreviewAttack(Monster target) =>
            target.PreviewMeleeLoss(NextAttackDamage(), ActiveMagicSword?.Enchantment == Enchantment.易伤);

        private void ShowAttackPreview(IEnumerable<Monster> monsters)
        {
            int index = 0;
            foreach (var target in monsters)
            {
                if (!target.IsAlive || target is ICannotBeTargeted) continue;
                double loss = PreviewAttack(target);
                string result = loss >= target.Hp ? " · 可击杀" : "";
                Console.WriteLine($"普攻 [{index++}] {target.Name} -{Math.Min(loss, target.Hp):0.#} HP{result}");
            }
        }

        public void Attack(List<Monster> monsters) => TryAttack(monsters);

        private bool TryAttack(List<Monster> monsters)
        {
            bool inline = _screen != null && _allTargetsVisible;
            if (_screen == null || TerminalPlay.Enabled) Console.WriteLine("攻击");

            // 单体攻击只能用「可以被选中」的目标 —— 食人鱼实现了 ICannotBeTargeted
            // （DESIGN §6：无法被攻击，可被 AOE 打）。这里筛一份列表出来，
            // 下面展示编号、校验编号、取目标全都用这份，**不再用 monsters 的下标** ——
            // 否则筛掉一只之后界面上的编号与实际目标会错位一格。
            List<Monster> targets = [];
            foreach (Monster m in monsters)
            {
                if (!m.IsAlive || m is ICannotBeTargeted) continue;
                targets.Add(m);
            }

            if (targets.Count == 0)
            {
                // 没有目标就不能进入重问循环，否则会死循环
                Console.WriteLine(monsters.Count > 0 ? "敌人藏起来了，试试范围攻击。" : "没有可攻击的目标。");
                return false;
            }

            int choice = 0;
            if (targets.Count > 1)
            {
                if (!inline)
                {
                    if (Save.Profile.Current.Settings.DamagePreview) ShowAttackPreview(targets);
                    else for (int i = 0; i < targets.Count; i++) Console.WriteLine($"[{i}] {targets[i]}");
                }
                while (true)
                {
                    choice = ReadTarget("选择攻击目标（退格返回）", targets.Count, inline);
                    if (choice >= 0 && choice < targets.Count) break;
                    if (_inputClosed || choice == -1) return false;
                    Console.WriteLine("请从列表中选择目标。");
                }
            }
            Monster target = targets[choice];
            var sword = ActiveMagicSword;
            double dmg = NextAttackDamage();
            if (sword?.Enchantment == Enchantment.致命节奏)
            {
                _tempoAttacked = true;
                _tempoHits++;
            }
            CommitRhythmAttack();

            // 记下挨打前的血量：这一刀**实际扣掉多少**要拿去喂 OnPlayerMeleeHit
            // （活棱镜按实际伤害反弹、装甲按「有没有打中」决定拆不拆甲）。
            // 用 Hp 的差而不是 CalculateAttack 的结果：DEF 减免和护盾都会吃掉一部分，
            // 设计书里这两只怪的机制都是按「真正打到身上的」算的。
            double hpBefore = target.Hp;
            long? beforeLog = _screen?.LogSequence;
            target.TakeMeleeDamage(dmg, sword?.Enchantment == Enchantment.易伤);
            if (_screen == null || TerminalPlay.Enabled)
                Console.WriteLine($"你攻向{target.ToString().TrimEnd()}。");
            else if (_screen.LogSequence == beforeLog)
                Console.WriteLine($"{target.Name}受到 {Math.Max(0, hpBefore - target.Hp):0.#} 点伤害。");
            if (CurrentEnvironment is LostCompound.MapEnvironment.Environments.Cemetery cemetery)
            {
                cemetery.OnPlayerAttack();
                RecomputeStats();
            }
            double hpLoss = Math.Max(0, hpBefore - target.Hp);

            // 武器命中特效：遍历身上（背包 + 饰品栏）所有 IOnHit 各触发一次。
            // 原先这里是 `if (target.IsAlive && HasPhosphorusSword()) { AddBuff(BleedBuff) + 播报 }`
            // —— 通用攻击流程里写着具体武器（磷化剑）的名字、数值和文案，加第二把带特效的
            // 武器就得再改这里。现在 Attack 只问「谁有命中特效」，对武器种类一无所知。
            // 目标已被这一击打死就不用挂了（挂上去也没人结算）。
            // 同一个类型只触发一次：原先的判定是「身上有没有这把剑」（HasPhosphorusSword），
            // 那是「有无」判断 —— 身上有两把磷化剑也只挂一次流血，这里保持同一口径。
            if (target.IsAlive)
            {
                List<Type> triggered = [];
                TriggerOnHit(MainWeapon, target, triggered);
                foreach (Item item in Inventory)
                {
                    if (item is Sword) continue;
                    TriggerOnHit(item, target, triggered);
                }
                foreach (Item item in Accessories)
                {
                    TriggerOnHit(item, target, triggered);
                }
            }

            // 「玩家单点砍了它一刀」的通用事件（活棱镜反弹 / 装甲拆甲反击）。
            // 为什么在 IOnHit 之后：先让武器特效把 buff 挂上、把播报打完，
            // 玩家的注意力顺序是「我打出了什么」→「它怎么反击我」，反过来的话
            // 中间夹着一条「你给敌人挂上了流血」会很突兀。
            // 目标已死也照样通知：装甲死前那一刀它还能反刺（设计书没排除这种情况，
            // 但从「甲碎的瞬间骨刺弹出」这个画面看，死了就不该再弹 —— 所以传 0 让
            // 那些怪自己判断；目前三只里只有装甲用 hpLoss，它内部会跳过已死的自己）。
            FinishEnchantedHit(sword, target);
            target.OnPlayerMeleeHit(this, target.IsAlive ? hpLoss : 0);
            return true;
        }

        /// <summary>
        /// 让一件道具的命中特效触发一次（若它有），并保证同一个道具类型在本回合只触发一次。
        /// </summary>
        private void TriggerOnHit(Item item, Monster target, List<Type> triggered)
        {
            if (item is not IOnHit onHit) return;
            if (triggered.Contains(item.GetType())) return;
            triggered.Add(item.GetType());
            onHit.OnHit(this, target);
        }

        /// <summary>
        /// 让玩家从 monsters 里选一个对象，返回其下标；没有可选对象时返回 -1。
        /// 输入非法不消耗回合，会一直重问。
        /// </summary>
        public int SelectTarget(List<Monster> monsters)
        {
            if (monsters.Count == 1) return 0;
            for (int i = 0; i < monsters.Count; i++)
                Console.WriteLine($"[{i}] {monsters[i]}");

            if (monsters.Count == 0)
            {
                // 没有目标就不能进入重问循环，否则会死循环
                Console.WriteLine("没有可选目标。");
                return -1;
            }

            // 越界不再直接放弃：重问直到选到合法编号（不消耗回合）
            while (true)
            {
                int choice = ReadTarget("选择目标（退格返回）", monsters.Count);
                if (choice == -1) return -1;
                if (choice >= 0 && choice < monsters.Count)
                {
                    return choice;
                }
                Console.WriteLine("请从列表中选择目标。");
            }
        }

        /// <summary>
        /// 防御只保留一次剩余量。装备刷新不推进回合，也不延长防御。
        /// </summary>
        private void ResetShieldForTurn()
        {
            if (_defenseTurns > 0) _defenseTurns--;
            if (_defenseTurns == 0) UpdateDefenseRemaining(0, "expired");
            RefreshEquipmentShield();
        }

        // 装备盾和主动防御取较高值，只统计实际扣掉的主动防御部分。
        private void UpdateDefenseRemaining(double remaining, string reason)
        {
            if (PlaytestRecorder.Enabled && remaining < _defenseRemaining)
                PlaytestRecorder.Record("DEFENSE_CHANGE", new { reason, amount = _defenseRemaining - remaining });
            _defenseRemaining = remaining;
        }

        private void RefreshEquipmentShield()
        {
            Shield = _defenseTurns > 0 ? _defenseRemaining : 0;
            ForEachEquippedItem(item =>
            {
                if (item is IShieldSource shieldSource) shieldSource.ApplyShield(this);
            });
        }
    }
}
