// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items;
using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Boss
{
    public sealed class SandBurial : Monster
    {
        public const double AttackDamage = 12;
        public const int MaxHealPerBattle = 20;
        public const int DevourEvery = 4;
        public const int MinLootSand = 20;
        public const int MaxLootSand = 40;

        private int _healedByDevour;
        private int _turnsTaken;
        private int _sandNeeded;
        private Monster _prey;
        internal Monster Prey => _prey;
        private bool _fed;

        public override MonsterRank Rank => MonsterRank.Boss;
        public bool IsDevourTurn => (_turnsTaken + 1) % DevourEvery == 0;

        public SandBurial()
        {
            Type = MonsterType.SandBurial;
            Name = "沙葬者";
            Hp = 80;
            Damage = AttackDamage;
            Def = 5;
        }

        public override string IntentText() => !IsDevourTurn ? $"打 {Damage:F0}" :
            _prey == null ? "吞噬" : _prey.IsAlive ? $"吞噬 → {_prey.Name}" : "扑空";

        public override void PlanIntent(Player p)
        {
            SetPlannedOption(0);
            _prey = null;
            if (!IsDevourTurn) return;
            PrepareDevour();
            // 锁定目标后不因玩家采沙或击杀目标而转攻玩家。
            if (!_fed && p.CountItemById(ItemIds.Sand) == 0)
                _prey = BattleAllies.Where(m => m.IsAlive && m.Rank != MonsterRank.Boss).MinBy(m => m.Hp);
        }

        // 一次吞噬只抽一次，刷新预览和实际行动共用。背包数量按当时状态读取。
        private void PrepareDevour()
        {
            if (_sandNeeded == 0)
                _sandNeeded = Difficulty.IsHard ? Random.Shared.Next(7, 10) : Random.Shared.Next(4, 7);
        }

        private double DevourDamage(int sand) => sand <= 0 ? DifficultyValues.EmptyDevourDamage
            : sand < _sandNeeded ? DifficultyValues.PartialDevourDamage : 0;

        internal override StrikePreview PreviewStrike(Player p)
        {
            if (!IsDevourTurn) return new(Damage);
            if (_prey != null) return default;
            double damage = DevourDamage(p.CountItemById(ItemIds.Sand));
            return damage > 0 ? new(damage) : default;
        }

        public override void Attack(Player p)
        {
            p.TakeDamage(Damage);
        }

        public override void OnMonsterTurn(Player p)
        {
            TakePlannedOption(1);
            if (++_turnsTaken % DevourEvery != 0)
            {
                Attack(p);
                return;
            }

            PrepareDevour();
            if (_prey is { IsAlive: true })
            {
                _prey.Hp = 0;
                _fed = true;
                Damage += 2;
                Console.WriteLine($"{Name}连同沙子一口吞了{_prey.Name}。之后每次攻击多打 2。");
            }
            else if (_prey != null) Console.WriteLine($"{Name}一口咬了个空。");
            else Devour(p);
            _prey = null;
            _sandNeeded = 0;
        }

        private void Devour(Player p)
        {
            int sand = p.CountItemById(ItemIds.Sand);
            int consumed = Math.Min(sand, _sandNeeded);
            if (consumed > 0)
            {
                p.ConsumeItem(ItemIds.Sand, consumed);
                p.RefreshAfterItemUse();
            }

            double damage = DevourDamage(sand);
            if (damage > 0)
            {
                Console.WriteLine(sand == 0 ? "背包里一粒沙也没有！" : $"{Name}吞沙 ×{consumed}，沙子不够！");
                p.TakeDamage(damage);
                if (sand == 0 && p.IsAlive)
                {
                    p.AddSkipTurn(1);
                    Console.WriteLine("你被埋进沙里，下一回合无法行动！");
                }
                return;
            }

            int heal = Math.Min(DifficultyValues.DevourHeal, MaxHealPerBattle - _healedByDevour);
            if (heal == 0)
            {
                Console.WriteLine($"{Name}吞沙 ×{consumed}，回血已达上限");
                return;
            }
            Hp += heal;
            _healedByDevour += heal;
            Console.WriteLine($"{Name}吞沙 ×{consumed}  回血 {heal}（{_healedByDevour}/{MaxHealPerBattle}）");
        }

        public override void TakeDamage(double dmg) => TakeDamageWithDefaultLog(dmg);

        protected override void LogShieldAbsorbed()
        {
            Console.WriteLine(Name + "的沙甲挡下了攻击！（剩余护盾：" + Shield.ToString("F1") + "）");
        }

        protected override void LogDamageTaken(double hpLoss)
        {
            Console.WriteLine($"{Name} -{hpLoss:0.#} HP");
        }

        protected override int RollIndex(int count) => count <= 0 ? 0 : Random.Shared.Next(count);
    }
}
