// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Tools
{
    /// <summary>
    /// 本局进度里**不属于玩家、也不属于地图**的那部分状态 —— 目前只有「打到第几层」。
    ///
    /// 为什么要有它：层数原来是 <c>const int CurrentLayer = 1;</c>（见 FightRoom / BossRoom），
    /// <c>const</c> 是编译期烧死的数字，运行时**没有任何东西**叫 CurrentLayer，
    /// 所以「第 3 层的盾兵该有 30 血」在语法上就不可能实现。
    ///
    /// 为什么放全局而不是挂在 Map / Room 上：
    ///   · 地图就是 <c>Room[][]</c>（一个二维数组），数组没有地方挂属性；
    ///   · 挂到每个 Room 上等于同一层存 N 份副本，早晚有一份忘了更新
    ///     （见 CONVENTIONS 2.3「重算制」的那条教训：存副本会过期，问一手不会）。
    ///
    /// ⚠️ 这是**全局可变状态**，代价要知道：
    ///   ① 谁都能写，出问题时查不到是谁改的 —— 所以这里只暴露
    ///      <see cref="Reset"/> / <see cref="Restore"/> / <see cref="EnterNextLayer"/> 三个口子，
    ///      **不提供** `Layer = 5` 这样的 setter；
    ///   ② 改它只该发生在两个时机：**读档**（<see cref="Restore"/>）与
    ///      **打完 Boss 进入下一层**（<see cref="EnterNextLayer"/>）。
    ///      绝对不要写在 IsaacMazeGenerator 的构造函数里 —— 读档会重建地图，
    ///      那样「存一次读一次」层数就凭空涨一层。
    /// </summary>
    public static class GameProgress
    {
        /// <summary>第一层。层数从 1 开始（设计文档里「出现层数 [1, 5]」的写法同口径）。</summary>
        public const int FirstLayer = 1;

        /// <summary>
        /// 难度允许的最大层数（普通模式的上界）。**这是上限，不是本局真值** ——
        /// 本局到底几层由 <see cref="RollLastLayer"/> 开局摇出来，存在 <see cref="LastLayer"/>。
        ///
        /// 以前这里叫 <c>FinalLayer = 10</c>（const）。Hyberty 2026-12-05 裁定按设计文档走：
        /// 普通 10-12 张图、困难 7-11 —— 于是它必须变成运行时值，不能是编译期常量。
        /// </summary>
        public const int MaxLastLayer = 13;

        /// <summary>本局最后一层的下限（普通 10 / 困难 7，取两者更小的）。</summary>
        public const int MinLastLayer = 7;

        /// <summary>第 1 层的地图边长（Hyberty裁定：**7×7 起**，2026-11-01 从 5 放大）。</summary>
        public const int BaseMapSize = 7;

        /// <summary>
        /// 「每两层 +1」这条规则用到的最后一层。之后改成**每层 +1**（见 <see cref="MapSizeForLayer"/>）。
        /// </summary>
        public const int TwoLayerStepUntil = 6;

        /// <summary>
        /// 地图尺寸的**硬上限**（Hyberty 2026-12-05 裁定：「封顶即可 因为地图本来就不会填满」）。
        ///
        /// 为什么必须封顶：普通模式现在最多 12 层，按 <see cref="MapSizeForLayer"/> 的
        /// 「第 7 层起每层 +1」推下去，第 11、12 层会长到 14×14 / 15×15。
        /// 实测 13×13 要 56×21 个字符才能完整画出来，已是终端 100×40 的两屏极限；
        /// 再大下去 ConsoleScreen 会把地图底部截掉（不报错，玩家看不见下面的房间）。
        /// </summary>
        public const int MaxMapSize = 13;

        /// <summary>
        /// 第 N 层的地图尺寸（Hyberty裁定 2026-11-01）：
        ///
        ///   L1-2 7×7   L3-4 8×8   L5-6 9×9   L7 10×10   L8 11×11   L9 12×12   L10 13×13
        ///   L11 起**封顶 13×13**（Hyberty 2026-12-05：普通模式变成 10-12 层后仍用同一公式）
        ///
        /// 为什么不是「整局每两层 +1」：那只有 5 次 +1，7 + 5 只能到 11×11，
        /// 而Hyberty要的是「13×13 收」。所以前 6 层沿用每两层 +1（让玩家在开局四层里
        /// 有充裕的时间熟悉规则），第 7 层起改成**每层 +1** —— 后半程压迫感陡增，
        /// 也让「再打一层就到底了」这件事在尺寸上看得见。
        ///
        /// 为什么不用「行先行、列后列」：方图换层时「整体放大一圈」读起来更自然，
        /// 长条形（8×7、9×8）会让玩家觉得某个方向莫名其妙地短一截。
        ///
        /// ⚠️ **尺寸是绘制上的硬约束，但实际显示的是裁剪后的尺寸**：
        ///    <see cref="IsaacMazeGenerator.ToDisplayString"/> 会按「所有房间的包围盒」把外围空白行裁掉，
        ///    所以 13×13 的层实际画出来远没有 66×27。实测（每层 100 次取最坏）：
        ///      第 1 层 36×15、第 5 层 46×19、第 8 层 51×21、第 10 层 56×21。
        ///    结论：**终端 100×40 就能放下全部 10 层**（80×30 不行）。
        ///    终端更矮时 ConsoleScreen 会把 MapRows 压小，**地图底部会被截掉**（不报错）。
        /// ⚠️ 尺寸只影响「新生成」的地图；旧存档的 Rows/Cols 存在档里，读档仍按原尺寸重建。
        /// ⚠️ **放射性区域**固定 10×10，不吃这个公式。
        /// </summary>
        public static (int Rows, int Cols) MapSizeForLayer(int layer)
        {
            // 上下都夹：下界是第一层（防 0/负数），**上界是本局最后一层**。
            // 以前只夹下界，传 11 会算出 14×14 —— 而 11 在普通难度下是合法层数了
            // （普通 10-12 层），所以上界必须跟着 LastLayer 走。层数本身在
            // Restore/EnterNextLayer 里也夹过，这里是第二道闸。
            int l = Math.Clamp(layer, FirstLayer, LastLayer);

            // 最后一层（放射性区域）固定 10×10，不吃下面的成长公式（Hyberty 2026-11-22 确认）。
            // 为什么单独一个尺寸：这一层的玩法是「在毒气带之间找路」，房间一多就变成马拉松，
            // 而且辐射是按秒扣血的 —— 地图越大，绕路的时间成本越高，难度会失控。
            if (l >= LastLayer) return (RadioactiveMapSize, RadioactiveMapSize);

            int size = l <= TwoLayerStepUntil
                ? BaseMapSize + (l - 1) / 2                                       // 每两层 +1
                : BaseMapSize + (TwoLayerStepUntil - 1) / 2 + (l - TwoLayerStepUntil); // 每层 +1

            // 封顶（Hyberty 2026-12-05「封顶即可」）：普通 12 层时第 11、12 层会算到
            // 14×14 / 15×15，终端放不下。封顶后第 11-12 层与第 10 层同尺寸。
            size = Math.Min(size, MaxMapSize);
            return (size, size);
        }

        /// <summary>最后一层（放射性区域）的固定地图边长。</summary>
        public const int RadioactiveMapSize = 10;

        /// <summary>当前所在层数。改动请走本类的三个方法，不要直接赋值。</summary>
        public static int Layer { get; private set; } = FirstLayer;

        /// <summary>
        /// 本局的**最后一层**（打完它的 Boss 就通关）。Hyberty 2026-12-05 裁定按设计文档走：
        ///   普通 `Random(10, 13)` = 10-12 张图；困难 `Random(7, 12)` = 7-11 张图。
        ///
        /// 为什么不是 const：层数现在每局都不一样了（见 <see cref="RollLastLayer"/>）。
        /// 为什么存进存档：不存的话读档时**重摇一个**，第 11 层的档可能变成「只有 10 层」，
        /// 玩家当场通关；或者第 9 层的档变成「有 12 层」，凭空多出三层。
        ///
        /// ⚠️ 唯一该改它的地方是 <see cref="StartRun"/>（开局摇）与 <see cref="Restore"/>（读档照抄）。
        /// </summary>
        public static int LastLayer { get; private set; } = 10;

        /// <summary>
        /// 开局摇一次本局层数。普通 10-12、困难 7-11（设计文档 §2.1）。
        ///
        /// 为什么困难反而更短：设计文档原文如此（「10-12（困难 7-11）」）。
        /// 层数少 = 攒资源的机会少、升级少，等于另一种加压方式，而不是靠拉长局数。
        /// </summary>
        public static int RollLastLayer(GameDifficulty difficulty)
        {
            return difficulty == GameDifficulty.Hard
                ? Random.Shared.Next(MinLastLayer, HardLastLayerMax + 1)   // 7-11
                : Random.Shared.Next(NormalLastLayerMin, MaxLastLayer);    // 10-12
        }

        /// <summary>困难模式最后一层的上限（11）。</summary>
        private const int HardLastLayerMax = 11;

        /// <summary>普通模式最后一层的下限（10）。</summary>
        private const int NormalLastLayerMin = 10;

        /// <summary>
        /// 本局的**总种子**：开新局时摇一次（`Random.Shared.NextInt64()`），之后整局不变。
        ///
        /// 它的作用是「一层一层派生子种子」的来源 —— 每层地图仍然各自有自己的种子
        /// （<see cref="SeedForLayer"/>），而不是所有层共用同一个种子（那样每层迷宫长得一样）。
        /// 存档里也要存它：读档后玩家继续往下打时，第 N+1 层的种子还得能算出来。
        /// </summary>
        public static long RunSeed { get; private set; }

        /// <summary>当前层的种子（由 <see cref="RunSeed"/> 与 <see cref="Layer"/> 派生）。</summary>
        public static long LayerSeed => SeedForLayer(RunSeed, Layer);

        /// <summary>开新局：回到第一层，记下本局总种子与总层数。</summary>
        public static void StartRun(long runSeed, int lastLayer)
        {
            Layer = FirstLayer;
            RunSeed = runSeed;
            // 夹住：将来难度表写错（比如普通写 20）也不会生成一张终端画不下的图。
            LastLayer = Math.Clamp(lastLayer, MinLastLayer, MaxLastLayer);
        }

        /// <summary>
        /// 读档：用存档里记的层数、总层数与总种子覆盖当前值 —— **不是 +1，也不是重摇**。
        /// 存档本来就知道玩家在第几层（<see cref="Save.SaveData.Layer"/>），照抄即可。
        ///
        /// ⚠️ `lastLayer` 必须来自存档：不存的话读档时重摇，第 11 层的档可能变成
        ///    「只有 10 层」当场通关，或者第 9 层的档凭空多出三层。
        /// </summary>
        public static void Restore(int layer, int lastLayer, long runSeed)
        {
            // 先定 LastLayer 再夹 Layer —— 夹的上界是 LastLayer，顺序反了会用旧值夹。
            LastLayer = Math.Clamp(lastLayer, MinLastLayer, MaxLastLayer);
            // 上下都夹住：下界是第一层（存档写坏成 0/负数），上界是 LastLayer
            // （手改成 99 会生成一个设计上不存在的层）。见 EnterNextLayer 的注释。
            Layer = Math.Clamp(layer, FirstLayer, LastLayer);
            RunSeed = runSeed;
        }

        /// <summary>
        /// 由「总种子 + 层数」算出**这一层的种子**。
        ///
        /// 公式（Hyberty裁定）：**总种子 × 层数**。第 1 层就是总种子本身。
        ///
        /// 为什么是**纯函数**而不是「拿一个 Random 依次 NextInt64()」：后者依赖调用顺序。
        /// 玩家在第 3 层存档、退出、读档，然后下到第 4 层时，那个 Random 已经从头开始了 ——
        /// 第 4 层会拿到本该属于第 2 层的种子，两层地图重复。
        /// 纯函数没有状态：只要 (总种子, 层数) 一样，算出来就一样，读档多少次都一致。
        ///
        /// ⚠️ 乘法会**溢出**（long 只有 64 位，总种子 × 3 就可能越界）。这在 C# 里是
        ///   回绕（unchecked）而不是异常，结果仍是一个「看起来随机」的 64 位数 ——
        ///   而 <see cref="Maps.IsaacMazeGenerator"/> 本来就会把它折成 32 位种子，
        ///   所以回绕不影响可用性。唯一要挡的是**乘积恰好为 0**（总种子为 0、或低位的
        ///   2 的因子被乘光）：那会让该层与后续所有层的种子都变成 0，地图全部重复。
        ///   这一句兜底把它退回总种子。
        /// </summary>
        public static long SeedForLayer(long runSeed, int layer)
        {
            long seed = unchecked(runSeed * Math.Max(layer, FirstLayer));
            return seed == 0 ? runSeed : seed;
        }

        /// <summary>开新局：回到第一层（不改变总种子，供内部/测试使用）。</summary>
        public static void Reset()
        {
            Layer = FirstLayer;
        }

        /// <summary>
        /// 打完 Boss、进入下一层。**这是全项目唯一会让层数 +1 的地方。**
        /// 调用点必须在"真的要换一张图"的那一刻 —— 只加数不换图会让第 N 层的地图
        /// 里刷出第 N+1 层的怪（见 <see cref="Restore"/> 里那条警告）。
        ///
        /// ⚠️ **封顶到 <see cref="LastLayer"/>**（本局摇出来的层数，不再是固定 10）：
        /// 目前唯一的调用点（`BossRoom`）自己用 `>=` 挡着，但那只是一处判断。
        /// 若将来多一个换层调用点、或存档被手改，就会生成一层设计上不存在的层 ——
        /// 那种「多出来的一层」既没有设计数值也没有怪物区间。上限写在这里，不依赖调用方自觉。
        /// </summary>
        public static void EnterNextLayer()
        {
            Layer = Math.Min(Layer + 1, LastLayer);
        }

        /// <summary>
        /// 调试用：直接把层数改成指定值（debug 菜单 / 探针）。
        ///
        /// 为什么单独开一个方法而不是给 <see cref="Layer"/> 加 setter：
        /// setter 一旦存在，任何地方都能随手写 `Layer = 5`，出问题时查不到是谁改的。
        /// 这个方法的签名里带着 `debug` 字样，谁在正式流程里调用它一眼就看得到。
        /// </summary>
        public static void SetLayerForDebug(int layer)
        {
            Layer = Math.Clamp(layer, FirstLayer, LastLayer);
        }
    }
}
