// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Monsters
{
    public enum MonsterType
    {
        Dragon,
        Dummy,
        LavaSlime,
        TwistedPair1,
        TwistedPair2,
        Zombie,
        Skeleton,
        ShieldSoldier,   // 只追加在末尾（enum 成员的值不落库，但仍按项目约定避免改动已有成员）

        // 水淹洞穴专属（DESIGN §6 地图 2）
        Piranha,
        DiverZombie,

        // 沙漠专属（DESIGN §6 地图 3）
        Camel,

        /// <summary>硫磺怪（熔岩瀑布专属，Hyberty 2026-11-08 定）。</summary>
        SulphurMonster,

        /// <summary>水蛭（水淹洞穴专属，Hyberty 2026-11-08 定）。</summary>
        Leech,

        /// <summary>沙虫（沙漠专属，Hyberty 2026-11-08 定）。</summary>
        Sandworm,

        /// <summary>木乃伊（沙漠精英，Hyberty 2026-11-08 定）。</summary>
        Mummy,

        /// <summary>锈铁傀儡（通用池，第 2~5 层，Hyberty 2026-11-08 由助手设计）。</summary>
        RustedGolem,

        /// <summary>沙葬者（沙漠层专属 Boss，Hyberty 2026-11-22 定）。</summary>
        SandBurial,

        /// <summary>涨潮者（水淹洞穴专属 Boss，Hyberty 2026-11-22 定）。</summary>
        Tidecaller,

        /// <summary>秒针虫（放射性区域专属，Hyberty 2026-11-22 定）。</summary>
        SecondHandWorm,

        /// <summary>放射僵尸（放射性区域专属精英，Hyberty 2026-11-22 定）。</summary>
        RadioactiveZombie,

        /// <summary>装甲（第 6-12 层通用普通怪，Hyberty 2026-11-22 定）。</summary>
        ArmoredHulk,

        /// <summary>寄生虫（第 6-12 层通用普通怪，Hyberty 2026-11-22 定）。</summary>
        Parasite,

        /// <summary>活棱镜（第 6-12 层通用普通怪，Hyberty 2026-11-22 定）。</summary>
        LivingPrism,
        DragonKnight,
        DirectorCui,
        ExamWorm,
    }
}
