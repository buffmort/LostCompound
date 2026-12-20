// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Tools
{
    /// <summary>
    /// 难度档位（设计文档 §2.3）。**普通是默认值**，困难在普通通关一次后可选。
    ///
    /// 为什么 Fatal 现在就列出来、哪怕一行实现都没有：
    /// 存档里存的是枚举名（字符串），以后真做 fatal 时旧档读进来不会因为「多了一个不认识的值」
    /// 而落到默认值上 —— 枚举成员可以提前占位，代价只是多两行注释。
    ///
    /// ⚠️ **数值不在这里**。每个被难度影响的数字都放在
    /// <see cref="DifficultyValues"/> 那张表里，一处改完全局生效 ——
    /// 理由见那个类的注释（散落在 30 多个调用点里的 `if (困难)` 是维护灾难）。
    /// </summary>
    public enum GameDifficulty
    {
        /// <summary>普通。所有数值取设计文档里「括号外」的那份。</summary>
        Normal = 0,

        /// <summary>
        /// 困难。所有数值取设计文档里「（困难 X）」那一份。
        /// 解锁条件：普通模式通关一次（`Profile.Clears >= 1`）。
        /// </summary>
        Hard = 1,

        /// <summary>
        /// fatal。设计文档 §2.3：困难通关后可选，怪物伤害 1.3 → 1.5 倍。
        /// **目前只占位不实现** —— 它依赖 Hyberty Boss 战（未做），而且只有 4 行规则。
        /// </summary>
        Fatal = 2,
    }

    /// <summary>
    /// 当前这一局的难度。
    ///
    /// 为什么放全局（和 <see cref="GameProgress"/> 一个理由）：难度不属于玩家、也不属于地图，
    /// 但被战斗、环境、道具、怪物四条线同时读。挂到 Player 上会让「环境读不到 Player 的难度」
    /// 这类问题反复出现（`Environment.OnBattleTurn` 只有一个 bool 参数）。
    ///
    /// ⚠️ 两条纪律，和 <see cref="GameProgress.Layer"/> 完全一样：
    ///   ① 只在**开新局**（<see cref="StartRun"/>）与**读档**（<see cref="Restore"/>）两处改；
    ///   ② 不给公开 setter —— 要改只能调那两个方法。
    ///      调试时用 <see cref="SetForDebug"/>，签名里带 debug 字样，一眼查得到。
    /// </summary>
    public static class Difficulty
    {
        /// <summary>本局难度。默认普通。</summary>
        public static GameDifficulty Current { get; private set; } = GameDifficulty.Normal;

        /// <summary>是不是困难或更高（以后 fatal 也算「难」的那一档）。</summary>
        public static bool FatalSecondStage { get; private set; }
        public static bool IsHard => Current == GameDifficulty.Hard || (Current == GameDifficulty.Fatal && FatalSecondStage);
        public static void EnterFatalSecondStage() => FatalSecondStage = true;
        internal static void RestoreFatalStage(bool secondStage) => FatalSecondStage = Current == GameDifficulty.Fatal && secondStage;
        public static double FatalMonsterDamageMultiplier => Current == GameDifficulty.Fatal && FatalSecondStage
            ? (GameProgress.Layer == GameProgress.LastLayer ? 1.5 : 1.3) : 1.0;

        /// <summary>开新局时定难度。</summary>
        public static void StartRun(GameDifficulty difficulty)
        {
            Current = difficulty;
            FatalSecondStage = false;
        }

        /// <summary>读档时照抄存档里的难度（不认识的值退回普通，不崩）。</summary>
        public static void Restore(GameDifficulty difficulty)
        {
            Current = Enum.IsDefined(difficulty) ? difficulty : GameDifficulty.Normal;
        }

        /// <summary>回到默认（探针 / 测试用）。</summary>
        public static void Reset() => StartRun(GameDifficulty.Normal);

        /// <summary>
        /// 切换难度（主菜单的「难度」那一行调这个）。
        ///
        /// 为什么它和 <see cref="SetForDebug"/> 分开：主菜单的难度选择是**正式功能**，
        /// 不是调试手段。两者行为一样，但命名决定了「谁能在 grep 里被认出来」——
        /// 调试入口出现的地方应当一眼可疑，正式入口不该背这个锅。
        ///
        /// ⚠️ 它只改**下一局**的规则：局中层数、环境秒数、矿脉数都是建图时定型的。
        /// </summary>
        public static void SwitchTo(GameDifficulty difficulty) => Current = difficulty;

        /// <summary>调试菜单切难度。正式流程里不该出现这个调用。</summary>
        public static void SetForDebug(GameDifficulty difficulty) => Current = difficulty;

        /// <summary>给菜单和状态栏显示用的名字。</summary>
        public static string NameOf(GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Hard => "困难",
            GameDifficulty.Fatal => "fatal",
            _ => "普通",
        };
    }
}
