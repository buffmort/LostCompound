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
        private readonly Player _player;
        private readonly double _maxHp;
        private readonly bool _hasWindow;
        private int _turnsTaken;

        public Hyberty(Player player, bool hasWindow)
        {
            _player = player;
            _hasWindow = hasWindow;
            double entryHp = player.Hp;
            _maxHp = hasWindow
                ? (entryHp * 20 + 7810.8) * Math.Max(entryHp / player.BaseHp, 0.4)
                : DifficultyValues.HybertyDuelHp;
            Name = "Hyberty";
            Hp = _maxHp;
            Atk = hasWindow ? 50 : 32;
            Str = AttackStrength(player);
        }

        public override MonsterRank Rank => MonsterRank.Boss;

        internal static bool CanUseWindowEnding =>
            Difficulty.Current == GameDifficulty.Normal && Profile.Clears == 0
            && GameProgress.Layer == GameProgress.LastLayer;

        internal bool PlayerEscaped { get; private set; }
        internal bool WindowCanBeBroken => _hasWindow && IsAlive && !PlayerEscaped;

        internal static bool HasUsablePickaxe(Player player) =>
            player.Inventory.OfType<Pickaxe>().Any(pickaxe => pickaxe.Durability > 0);

        internal void AnnounceEncounter(Player player)
        {
            Console.WriteLine("Hyberty：又有人走到这里了。");
            if (!_hasWindow) return;

            if (HasUsablePickaxe(player))
            {
                Console.WriteLine("背包里的镐子微微震动。窗框上的裂缝正对着你。");
            }
            else
            {
                Console.WriteLine("窗框上有一道裂缝。徒手掰不开它。");
            }
        }

        internal bool TryEscape(Player player)
        {
            if (!WindowCanBeBroken || !ReferenceEquals(player, _player) || !player.IsAlive) return false;

            BattleEnvironment?.OnLeaveLayer();
            if (!player.IsAlive) return false;

            PlayerEscaped = true;
            Console.WriteLine("你一镐砸穿窗框，翻出了房间。");
            Console.WriteLine("Hyberty：原来……还有窗户。");
            return true;
        }

        public override void PlanIntent(Player player) => SetPlannedOption(_turnsTaken % 2);

        public override string IntentText(Player player) => PlannedOption == 1
            ? "生命扣除"
            : "打 " + Calculator.CalculateAttack(AttackStrength(player), Atk).ToString("F0");

        private double AttackStrength(Player player) => _hasWindow
            ? 5
            : DifficultyValues.HybertyDuelStr(Math.Clamp(player.Hp / player.BaseHp, 0, 1));

        public override void Attack(Player player)
        {
            Str = AttackStrength(player);
            player.TakeDamage(Calculator.CalculateAttack(Str, Atk));
        }

        public override void OnMonsterTurn(Player player)
        {
            int option = TakePlannedOption(2);
            _turnsTaken++;
            if (option == 0) Attack(player);
            else player.TakeMechanicDamage(player.Hp * DifficultyValues.HybertyLifeDrainRatio);
        }

        public override void TakeDamage(double damage) => TakeDamageWithDefaultLog(damage);

        protected override void LogDamageTaken(double hpLoss) =>
            Console.WriteLine($"{Name}受到了 {hpLoss:F1} 点伤害。");

        protected override double ProcessIncomingDamage(double damage) =>
            _player.Hp < _player.BaseHp * DifficultyValues.HybertyDamageCapBypassRatio
                ? damage
                : Math.Min(damage, (Hp + _maxHp) * 0.10);

        protected override int RollIndex(int count) => _turnsTaken % count;
    }
}
