// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Equipment;
using LostCompound.Save;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Boss
{
    public sealed class Hyberty : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            PlannedOption switch
        {
            0 => new(NormalHitDamage(p)),
            1 => new(p.Hp * DifficultyValues.HybertyLifeDrainRatio, Mechanic: true),
            6 => new(DifficultyValues.HybertyTripleHitDamage, 3),
            _ => default
        };

        private readonly Player _player;
        private double _maxHp;
        private readonly bool _hasWindow;
        private readonly bool _debugEncounter;
        private int _turnsTaken;
        private int _fibonacciPrevious;
        private int _fibonacciNext = 1;
        private bool _defenseRaised;

        public Hyberty(Player player, bool hasWindow, bool debugEncounter = false)
        {
            _player = player;
            _hasWindow = hasWindow;
            _debugEncounter = debugEncounter;
            double entryHp = player.Hp;
            _maxHp = hasWindow
                ? (entryHp * 20 + 7810.8) * Math.Max(entryHp / player.BaseHp, 0.4)
                : DifficultyValues.HybertyDuelHp;
            Name = "Hyberty";
            Hp = _maxHp;
            Damage = hasWindow ? 37 : DifficultyValues.HybertyDuelDamage;
        }

        public override MonsterRank Rank => MonsterRank.Boss;

        public override void ApplyStartingHealthMultiplier(double multiplier)
        {
            base.ApplyStartingHealthMultiplier(multiplier);
            _maxHp *= multiplier;
        }

        internal static bool CanUseWindowEnding =>
            Difficulty.Current == GameDifficulty.Normal && Profile.Clears == 0
            && GameProgress.Layer == GameProgress.LastLayer;

        internal bool PlayerEscaped { get; private set; }
        internal bool WindowCanBeBroken => _hasWindow && IsAlive && !PlayerEscaped;

        internal static bool HasUsablePickaxe(Player player) =>
            player.Inventory.OfType<Pickaxe>().Any(pickaxe => pickaxe.Durability > 0);

        internal void AnnounceEncounter(Player player)
        {
            player.LimitHybertyInventory();
            if (_hasWindow && !_debugEncounter)
                player.WriteRoomDialogue(Profile.Current.HasEncounteredWindowHyberty
                    ? HybertyDialogue.RetryEncounter : HybertyDialogue.FirstEncounter);
            else
                player.WriteRoomDialogue([HybertyDialogue.Encounter]);
            if (!_hasWindow) return;

            if (!_debugEncounter && !Profile.Current.HasEncounteredWindowHyberty)
            {
                Profile.Current.HasEncounteredWindowHyberty = true;
                Profile.Save();
                return;
            }

            if (HasUsablePickaxe(player))
            {
                Console.WriteLine(HybertyDialogue.PickaxeHint);
            }
            else
            {
                Console.WriteLine(HybertyDialogue.WindowHint);
            }
        }

        private int _windowRound;
        private int? _lastWindowHit;

        internal void BeginWindowRound(int round)
        {
            _windowRound = round;
        }

        internal bool TryBreakWindow(Player player, out bool acted)
        {
            acted = false;
            if (!ReferenceEquals(player, _player) || !player.IsAlive || !IsAlive || PlayerEscaped) return false;
            if (!_hasWindow)
            {
                player.WriteRoomDialogue(HybertyDialogue.RepairedWindow);
                player.AddSkipTurn(1);
                acted = true;
                return false;
            }

            if (_lastWindowHit == _windowRound)
            {
                Console.WriteLine(HybertyDialogue.WindowWait);
                return false;
            }
            acted = true;
            if (_lastWindowHit != _windowRound - 1)
            {
                _lastWindowHit = _windowRound;
                Console.WriteLine(HybertyDialogue.WindowCracked);
                return false;
            }

            BattleEnvironment?.OnLeaveLayer();
            if (!player.IsAlive) return false;

            PlayerEscaped = true;
            Console.WriteLine(HybertyDialogue.WindowEscape);
            return true;
        }

        public override void PlanIntent(Player player)
        {
            if (!_hasWindow)
            {
                _turnsTaken++;
                int period = player.EquippedHybertyVariable != null ? 7 : DifficultyValues.HybertyGrowthPeriod;
                if (_turnsTaken % period == 0)
                {
                    Damage += _fibonacciNext;
                    (_fibonacciPrevious, _fibonacciNext) = (_fibonacciNext, Math.Min(127, _fibonacciPrevious + _fibonacciNext));
                    Console.WriteLine($"Hyberty 的攻击伤害提高到 {Damage:F0}。");
                }
            }
            SetPlannedOption(_hasWindow ? _turnsTaken % 2 : RollIndex(9));
            if (!_hasWindow && Hp < 30) SetPlannedOption(9);
        }

        public override string IntentText(Player player) => PlannedOption switch
        {
            1 => "生命扣除",
            2 => "盾 100",
            3 => "升级",
            4 => "燃烧背包",
            5 => "流血",
            6 => $"打 {DifficultyValues.HybertyTripleHitDamage:F1}×3",
            7 => "净化",
            8 => "跳过玩家回合",
            9 => "处决",
            _ => $"打 {NormalHitDamage(player):0.#}"
        };
        private double NormalHitDamage(Player player) =>
            Damage * (player.EquippedHybertyVariable != null ? 0.6 : 1);

        public override void Attack(Player player)
        {
            if (player.EquippedHybertyVariable != null && Random.Shared.NextDouble() < 0.1)
            {
                Console.WriteLine("Hyberty 变量挡下了这次攻击！");
                return;
            }
            player.TakeDamage(NormalHitDamage(player));
        }

        public override void OnMonsterTurn(Player player)
        {
            int option = TakePlannedOption(_hasWindow ? 2 : 9);
            if (_hasWindow) _turnsTaken++;
            if (!_hasWindow)
            {
                if (Hp < 30) option = 9;
                else if (option == 9) option = 0;
            }
            switch (option)
            {
                case 0: Attack(player); break;
                case 1: player.TakeMechanicDamage(player.Hp * DifficultyValues.HybertyLifeDrainRatio); break;
                case 2: AddShield(100); SkipTurn = 2; Console.WriteLine("Hyberty 获得 100 点护盾，暂停行动 2 回合。"); break;
                case 3: if (!_defenseRaised) { Def += 10; _defenseRaised = true; Console.WriteLine("Hyberty 的防御提高了 10 点。"); } else Attack(player); break;
                case 4: player.BurnHybertyInventory(DifficultyValues.HybertyBurnCount); break;
                case 5: player.AddBuff(new LostCompound.Buffs.Types.BleedBuff(DifficultyValues.HybertyBleedDamage, LostCompound.Buffs.Buff.Permanent)); break;
                case 6:
                    for (int i = 0; i < 3 && player.IsAlive; i++) player.TakeDamage(DifficultyValues.HybertyTripleHitDamage);
                    break;
                case 7: Buffs.RemoveAll(buff => buff.IsDebuff); Hp = Math.Min(_maxHp, Hp + _maxHp * 0.05); Console.WriteLine("Hyberty 净化了负面状态并恢复生命。"); break;
                case 8: player.AddSkipTurn(1); Console.WriteLine("Hyberty 干扰了你的下一回合。"); break;
                case 9: player.Hp = 0; Console.WriteLine("Hyberty 发动了处决。"); break;
            }
        }
        public override void TakeDamage(double damage) => TakeDamageWithDefaultLog(damage);

        protected override void LogDamageTaken(double hpLoss) =>
            Console.WriteLine($"{Name}受到了 {hpLoss:F1} 点伤害。");

        protected override double ProcessIncomingDamage(double damage)
        {
            if (Difficulty.Current == GameDifficulty.Fatal && Difficulty.FatalSecondStage) damage *= 0.95;
            return _player.Hp < _player.BaseHp * DifficultyValues.HybertyDamageCapBypassRatio
                ? damage
                : Math.Min(damage, (Hp + _maxHp) * 0.10);
        }

        protected override int RollIndex(int count)
        {
            if (_hasWindow) return _turnsTaken % count;
            int option = Random.Shared.Next(count);
            return option == 3 && _defenseRaised ? 0 : option;
        }
    }
}
