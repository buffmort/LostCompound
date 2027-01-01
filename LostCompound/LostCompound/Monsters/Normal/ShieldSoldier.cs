// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Normal
{
    /// <summary>
    /// 盾兵（DESIGN §6.2）—— 纯辅助单位。
    ///
    /// 生命 10 × 当前层数，防御 0，出现层数 1–5。
    /// 每回合给当前生命最低的同伴加盾，同血按站位顺序。
    /// 掉落：1 金属（权重 0.5，见 <see cref="MonsterLootTable"/>）。
    ///
    /// 三条口径（Hyberty裁定，见 DESIGN §6.2）：
    ///   ① 掉落里的「铁」= 金属（项目里没有「铁」这个道具）；
    ///   ② **不包括自己** —— 它只保护同伴；
    ///   ③ **每只盾兵各自独立触发** —— 场上两只就每回合给两次盾，
    ///      两次的目标可以相同，护盾取较高值。
    ///
    /// 「仅在多怪物时出现」这一条**不在本类里判断**：单只出场的过滤在
    /// `MobSpawner.SpawnMany` 做（抽完一只发现是盾兵就重抽）——
    /// 因为「场上还有没有别的怪」只有生成侧知道，怪物自己看不到生成过程。
    /// </summary>
    public sealed class ShieldSoldier : Monster
    {
        /// <summary>每层血量。文档：`10 × 当前层数`。</summary>
        public const double HpPerLayer = 10;

        /// <summary>每层给盾量。文档：`4 × 当前层数`。</summary>
        public const double ShieldPerLayer = 4;

        /// <summary>本场战斗的层数（由 <see cref="OnSpawn"/> 注入，默认按第 1 层算）。</summary>
        private int _layer = 1;

        public ShieldSoldier()
        {
            Type = MonsterType.ShieldSoldier;
            Name = "盾兵";

            // 构造函数里只写「第 1 层」的数值：真正的血量在 OnSpawn 里按层数重算。
            // 为什么不在构造函数里写死：池子里存的是无参工厂，构造函数拿不到层数；
            // 写死会把「第 1 层」固化进去，第 5 层也还是 10 血。
            Hp = HpPerLayer;
            Def = 0;
            Shield = 0;
            SkipTurn = 0;
        }

        public override MonsterRank Rank => MonsterRank.Normal;

        /// <summary>按层数缩放血量。由 `MobSpawner.SpawnOne` 在 `Create()` 之后调用。</summary>
        public override void OnSpawn(int layer)
        {
            _layer = Math.Max(layer, 1);
            Hp = HpPerLayer * _layer;
        }

        /// <summary>
        /// 行动时给队友加盾。
        ///
        /// 目标在出手时重新判定。
        /// 没有任何队友时（理论上生成侧已经排除了单只出场，但调试/手工构造仍可能遇到）
        /// 就什么都不做 —— 不能因此崩，也不能去给玩家加盾。
        /// </summary>
        public override void Attack(Player p)
        {
            Monster target = Protectee;
            if (target == null)
            {
                Console.WriteLine(Name + " 举着盾，但身边没有可以保护的同伴。");
                return;
            }

            double amount = ShieldPerLayer * _layer;
            target.AddShield(amount);
            Console.WriteLine($"{Name}保护了{target.Name}（护盾 {target.Shield:F1}）。");
        }

        /// <summary>
        /// 意图：盾兵**从不攻击玩家** —— 它只给同伴加盾。
        /// 所以这里只有「盾 N」和「0」（场上没有活着的同伴时它举着盾发呆）。
        /// </summary>
        public override string IntentText() => Protectee is { } target
            ? $"盾 {ShieldPerLayer * _layer:F0} → {target.Name}" : "0";

        private Monster Protectee => BattleAllies.Where(m => m != this && m.IsAlive).MinBy(m => m.Hp);
        public override void OnMonsterTurn(Player p)
        {
            // 跳过检查与其它怪同一套（被热硫/压缩沙瓶跳过时不该还能加盾）
            // 跳过检查**不在这里做**：战斗循环（Tools.RunBattle）在调用 OnMonsterTurn 之前
            // 已经统一调过一次 m.TryConsumeSkipTurn() 并 continue 掉了。
            // 这里再调一次会把「跳过 1 回合」扣成 2 点库存 —— 热硫的 1 回合、压缩沙瓶的 2 回合
            // 都会因此缩水一半（探针 probe_skip 抓到过）。

            Attack(p);
        }

        public override void TakeDamage(double dmg)
        {
            // 与其它普通怪同一条骨架：DEF → 日志 → 死亡判定都在基类里
            TakeDamageWithDefaultLog(dmg);
        }

        protected override int RollIndex(int count) => Random.Shared.Next(count);
    }
}
