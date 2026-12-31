// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Monsters;

using LostCompound.Tools.Players;

namespace LostCompound.Monsters.Boss
{
    public sealed class Dragon : Monster
    {
        internal override StrikePreview PreviewStrike(Player p) =>
            PlannedOption switch { 1 => new(Damage), 2 => new(3, 3), _ => default };

        /// <summary>
        /// 档位：**Boss**。
        ///
        /// 依据：设计文档把龙写在 **§6.1 Boss** 这一节里（「LavaWaterfall —— 1. Dragon 龙」），
        /// 所以取 Boss 而不是 Elite。
        /// ⚠️ 保留意见（供复核）：§6.1 的小标题是「Boss」，但**正文没有逐字再说一遍「龙是 Boss」**；
        ///   Hyberty裁定里对这一只也留了问号（「Dragon=精英还是Boss?」）。本次按「§6.1 就是 Boss 节」判为 Boss。
        ///   若Hyberty裁定龙是「精英」，把这一行改成 <c>MonsterRank.Elite</c> 即可 ——
        ///   唯一受影响的是「毒气弹 10% 秒杀非 Boss」是否对龙生效。
        /// </summary>
        public override MonsterRank Rank => MonsterRank.Boss;

        private const double ShieldPerTurn = 5;

        internal double MaxHp { get; private set; }

        public override void ApplyStartingHealthMultiplier(double multiplier)
        {
            base.ApplyStartingHealthMultiplier(multiplier);
            MaxHp = Hp;
        }

        public Dragon()
        {
            // 龙的基础属性：防御力 5，生命值高一些，攻击力等可以按需调整
            Type = MonsterType.Dragon;

            Damage = 10;
            Def = 5;       // 防御力 5
            Hp = 80;       // 龙的生命值
            MaxHp = Hp;
            Name = "龙";
        }

        public override void Attack(Player p)
        {
            // 默认普通攻击：造成 10 点伤害（对应第二种行动）
            Console.WriteLine(Name + "喷出烈焰！");
            p.TakeDamage(Damage);
        }

        public override void TakeDamage(double dmg)
        {
            // 先 DEF 减免，再吃盾，最后播报 —— 骨架在 Monster.TakeDamageWithDefaultLog 里，
            // 本类只提供自己那两句文案（龙的「鳞甲」措辞，其余怪物不一样）。
            TakeDamageWithDefaultLog(dmg);
        }

        /// <summary>护盾吃光整刀时的播报（文案与重构前逐字一致）。</summary>
        protected override void LogShieldAbsorbed()
        {
            // 全部被鳞甲护盾吸收：血量没掉，所以不播报「受到伤害」
            Console.WriteLine(Name + "用鳞甲挡下了攻击！（剩余护盾：" + Shield.ToString("F1") + "）");
        }

        /// <summary>实际扣血时的播报（文案与重构前逐字一致，含 {0}/{1:F1} 的写法与空格）。</summary>
        protected override void LogDamageTaken(double hpLoss)
        {
            Console.WriteLine("{0}受到 {1:F1} 点伤害。", Name, hpLoss);
        }

        /// <summary>回合开始摇：0 = 加盾、1 = 咬一口、2 = 连咬三次。</summary>
        public override void PlanIntent(Player p) => SetPlannedOption(RollIndex(3));

        /// <summary>
        /// 意图：三种技能都明着告诉玩家。
        /// 连咬三次是**三次独立伤害**（每次 3），所以写「打 3×3」而不是「打 9」——
        /// 玩家护盾只挡得住一下，数字写成 9 会让他做出错误的防御判断。
        /// </summary>
        public override string IntentText()
        {
            return PlannedOption switch
            {
                0 => "盾 " + ShieldPerTurn.ToString("F0"),
                1 => "打 " + Damage.ToString("F0"),
                _ => "打 3×3",
            };
        }

        public override void OnMonsterTurn(Player p)
        {
            // 回合头与跳过检查都移到 Tools.RunBattle 里统一处理了
            // （原先这里把回合头打了两遍，且跳过文案与其它怪物不一致）。
            int option = TakePlannedOption(3);

            switch (option)
            {
                case 0:
                    AddShield(ShieldPerTurn);
                    Console.WriteLine($"{Name}蜷起身躯，鳞甲闪烁（护盾 {Shield:F1}）！");
                    break;

                case 1:
                    // 第二种：攻击一次，造成 10 点伤害
                    Attack(p);
                    break;

                case 2:
                    // 第三种：攻击三次，每次造成 3 点伤害
                    Console.WriteLine(Name + "疯狂撕咬三次！");
                    p.TakeRepeatedDamage(3, 3);
                    break;
            }
        }

        protected override int RollIndex(int count) => Random.Shared.Next(count);
    }
}
