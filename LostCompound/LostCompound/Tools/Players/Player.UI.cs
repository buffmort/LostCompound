// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment;
using LostCompound.MapEnvironment.Environments;
using LostCompound.Rooms;
using LostCompound.Items;
using LostCompound.Monsters;
using LostCompound.Monsters.Boss;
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

        // 这里原先有一个 private bool _debug —— 它只在 255 里被写、只有 UnlockAllRecipes 读，
        // 与主菜单（GameLobby）里那个同名字段是两份互不相通的状态。
        // 现在调试开关统一为 DebugState.Enabled（见 DebugState 的说明）。

        /// <summary>
        /// 输入流是否已经结束（EOF）。
        ///
        /// 为什么需要它：<c>Console.ReadLine()</c> 在管道关闭 / 重定向读完 / Ctrl+Z 之后
        /// 会一直返回 null。这时任何「重问直到输入合法」的循环都不再读得到输入，
        /// 只会空转刷屏。ReadInt 读到 null 就置位本标志，让上层（战斗循环、开局方向循环）
        /// 能分辨「玩家输错了」（继续重问）和「输入已经没了」（必须收场）。
        /// </summary>
        private bool _inputClosed;

        /// <summary>
        /// 输入流是否已结束（EOF）。见 <see cref="_inputClosed"/>。
        /// 战斗循环用它决定「还要不要继续问玩家要操作」。
        /// </summary>
        public bool InputClosed => _inputClosed;

        // ---- TUI 状态栏联动 ----
        private ConsoleScreen _screen;          // 当前接管输出的分栏界面（不在游戏中时为 null）

        /// <summary>
        /// 状态栏第一行「当前房间:xxx」用的房间类型。
        ///
        /// 为什么存**类型**而不是像以前那样存拼好的整行字符串（原 `_statusHeader`）：
        /// 那行里还带着玩家名（镜子会把名字改成「左旋-张三」），拼好缓存起来之后，
        /// 名字一变、这行就永远是旧的 —— 战斗中整场显示旧名字，因为战斗中不会再调 DrawScreen。
        /// 现在改成每次 RefreshStatus 现拼，缓存只留房间类型（它不会在同一步里变）。
        /// </summary>
        private RoomType _lastRoomType = RoomType.Start;

        /// <summary>是否处于战斗中（决定状态栏是否追加血量等）。</summary>
        private bool _inBattle;

        /// <summary>
        /// 本场战斗的意图编排者（敌人框显示用）。开战时建、结束后清空。
        /// 由 Player 持有而不是每次 RefreshEnemyBox 现建：现建的话每次重绘都要分配新对象。
        /// </summary>
        private MonsterIntents _intents;

        /// <summary>
        /// 当前在场上的怪物（战斗外为 null / 空）。
        /// 存在的理由只有一个：环境辐射要在**秒**这一层读怪物
        /// （秒针虫只要活着就让辐射间隔减半，见 `RadioactiveArea.UpdateTracking`）。
        ///
        /// ⚠️ 它是**易变**的（每场战斗一份、战斗结束为 null），
        /// 读它的人必须自己判空 —— 不要换成「一直维护一份存活列表」那种缓存，
        /// 那会引入「怪打死了但列表没更新」的静默错值。
        /// </summary>
        internal IReadOnlyList<Monster> BattleMonsters => _intents?.Monsters;

        /// <summary>
        /// 「换层之后，等起点房的 OnEnter 走完再存一次档」的牌子。
        ///
        /// 为什么不在 <see cref="AdvanceLayer"/> 里直接存：那一刻新层的起点房还没进，
        /// `StartRoom.StartItemsGiven` 仍是 false。若此时存档、进程随即被杀，
        /// 读档会得到一个「开局三选一还没发」的状态 —— 而读档路径 pendingEnter=false，
        /// 不会补发，玩家就白白少了一轮开局道具（要离开再回起始房才会补）。
        /// </summary>
        private bool _saveAfterEnter;

        internal bool IsDebugExploration { get; private set; }

        internal void StartDebugFloor(Room[][] map, IsaacMazeGenerator tmg)
        {
            IsDebugExploration = true;
            JoinMap(map);
            RecomputeStats();
            RunMainLoop(map, tmg, pendingEnter: true, unlockRecipes: true);
        }

        /// <summary>
        /// 玩家的「行动」部分：展示战场与可选项、读取输入并执行。
        /// 回合开始的簿记放在 OnTurnStart，跳过检查由战斗循环统一做 ——
        /// 所以这里只管"没被跳过时该干什么"。
        /// </summary>
        public void OnPlayerTurn(List<Monster> monsters, EnvType envType)
        {
            if (!IsAlive)
            {
                Console.WriteLine("你死了。");
                IsDead = true;
                return;
            }
            // 注意：流血不在这里结算。大回合开场的 Tools.ApplyBuffs 已经统一
            // 结算过一次，原先在此再扣一次会让玩家每回合吃两次持续伤害、时长掉两倍快。
            // （DOT 机制删除前同样的坑就在这里，口径没变。）
            // 背包中的「可转变道具」（白磷 / 热硫 / 木头等）与耐久结算已经在
            // OnTurnStart → HandleChangeableItems 里处理完了；这里只做回合内的展示。

            // 注意：buff 的状态快照（每回合伤害 / 剩余回合）原先在这里往日志打两行，
            // 现已整段删除 —— 这些信息改由右列状态框下方的「Buff 框」常驻显示（见 RefreshBuffBox），
            // 日志省下这些空间给真正的事件流（谁打了谁、掉了多少血）。
            // 敌人列表不再写进日志区，改由左列顶部的「敌人框」常驻显示（见 ConsoleScreen.DrawEnemies）。
            // 为什么搬走：Attack / SelectTarget / OpenItems 的提示都要求玩家按编号选目标，
            // 编号必须一直挂在眼前；写进滚动日志的话，几行之后就被冲掉了。
            Console.WriteLine();

            // ★ 菜单放进循环（Hyberty 2026-11-21：查背包不应消耗回合）。
            //   打开背包/合成/饰品栏之后如果只是看了看就返回，要回到这个菜单重新选，
            //   而不是白白用掉一次行动。
            //   只有「真的做了事」（攻击/防御/采沙/用掉道具/合出东西/换了装备）才退出循环。
            bool turnConsumed = false;
            bool firstShow = true;
            string feedback = null;

            while (!turnConsumed)
            {
                RefreshMapReveal();
                if (!firstShow)
                {
                    // 关掉面板后，清掉里面的内容，再把战斗选项摆出来。
                    ClearLog();
                }
                firstShow = false;

                // 每次回到菜单都把标题恢复 —— 从面板退回来时标题会停在面板名上。
                SetLogTitle(BattleMenuTitle);
                RefreshEnemyBox(monsters);
                ShowAttackPreview(monsters);
                ShowQuickSlots();

                // ⚠️ 这里**不再**打「请选择操作」（Hyberty 2026-11-21 信息化简）：
                //     下面 ReadInt("请选择操作") 自己会打一次，原先连着打两遍。
                //     选项列表保留 —— 它不在别的固定区域显示。
                Console.WriteLine($"1.攻击  2.防御({DefenseShield:F1}盾)  3.打开背包  4.合成  5.饰品栏");
                Console.WriteLine($"8.快捷合成  {TerminalPlay.WeaponKey}.武器槽（{MainWeapon?.Name ?? "空手"}）");
                if (ActiveMagicSword is { } activeSword)
                {
                    string hint = activeSword.Enchantment switch
                    {
                        Items.Equipment.Enchantment.致命节奏 => $"（下一击 +{_tempoHits * 10}%）",
                        Items.Equipment.Enchantment.玻璃化 => "（下一击 ×10，剑会碎裂）",
                        _ => ""
                    };
                    if (hint.Length > 0) Console.WriteLine(hint);
                }
                if (monsters.Any(m => m is LostCompound.Monsters.Normal.LavaSlime && m.IsAlive))
                    Console.WriteLine("岩浆怪怕水，水瓶可削减其当前生命。");
                if (monsters.Any(m => m is SandBurial { IsAlive: true, IsDevourTurn: true }))
                    Console.WriteLine($"沙葬者会吞掉{(Difficulty.IsHard ? "7～9" : "4～6")}份沙子回血。沙子不足会受伤，没沙还会跳过下回合。");

                // 第 6 项只在「这里能采东西」时出现（目前只有沙漠，DESIGN §5.3 采沙）。
                // 问的是环境能力位，不是 `env is Desert` —— 将来再有能采的环境不用改这里。
                bool canDigSand = CurrentEnvironment?.CanDigSand == true;
                if (canDigSand)
                {
                    Console.WriteLine("6.采沙");
                }
                if (DebugState.Enabled)
                {
                    Console.WriteLine("127 超雄  128 全配方  129 拿道具  130 添加状态");
                    Console.WriteLine("132 行动次数  133 层数  134 难度");
                }
                if (feedback != null) Console.WriteLine(feedback);
                feedback = null;
                int option = ReadNumber(!TerminalPlay.SingleKey ? "请选择操作" : DebugState.Enabled
                    ? "空格攻击 · 1 加回车攻击 · 三位调试编号直接执行" : "单键操作 · / 输入完整编号",
                    TerminalPlay.InputMode.Battle);
                if (option == -1 && _inputClosed)
                {
                    // 输入流已结束：本回合没法行动，直接放弃这次行动返回。
                    // 不落到下面的 default —— 那句「你输入的类型不正确！」是给手输错的玩家看的，
                    // EOF 不是玩家输错。战斗循环会在这一回合之后看到 InputClosed 并收场（见 Tools.RunBattle）。
                    return;
                }
                // 玩家选好了，先清掉刚才的菜单，再显示接下来要做的事。
                ClearLog();
                switch (option)
                {
                    case 1:
                        if (!TryAttack(monsters)) break;
                        if (PlaytestRecorder.Enabled)
                            PlaytestRecorder.Record("ATTACK", new { hp = Hp });
                        turnConsumed = true;
                        break;
                    case 2:
                        Defend();
                        turnConsumed = true;
                        break;
                    case >= TerminalPlay.QuickStart and < TerminalPlay.QuickStart + 3:
                        turnConsumed = OpenPanel("快捷栏", () => OpenItems(monsters, option - TerminalPlay.QuickStart));
                        break;
                    case 3:
                        // 只有真的用掉道具才算一次行动；只是翻了翻就退出的话回到菜单重选
                        turnConsumed = OpenPanel("背包", () => OpenItems(monsters));
                        break;
                    case 4:
                        turnConsumed = OpenPanel("合成", () => CraftMenu());
                        break;
                    case 5:
                        turnConsumed = OpenPanel("饰品", () => OpenAccessoryMenu());
                        break;
                    case 12:
                        turnConsumed = OpenPanel("武器槽", ChooseMainWeapon);
                        break;
                    case 9:
                        _tacticalInfoPage++;
                        RefreshTacticalInfo(CurrentEnvironment);
                        break;
                    case 8:
                        turnConsumed = OpenPanel("快捷合成", () => CraftOne());
                        break;
                    case 6 when CurrentEnvironment?.CanDigSand == true:
                        // 采沙：一次行动换一堆沙子（DESIGN §5.3「花费 1 回合获得 5 沙子」）。
                        //
                        // 为什么**留在 switch 里**、不做成「环境自己提供一串动作」的通用槽位
                        // （Hyberty 2026-11-22 的裁定）：
                        //   菜单是靠**玩家输入固定数字**来选的，「6」这个编号就是协议的一部分。
                        //   一旦改成环境返回动作列表、编号由列表动态分配，同一局里换个房间
                        //   第 6 项就可能变成别的东西（甚至不存在）—— 玩家按的 6 到底指什么，
                        //   取决于他站在哪，那才是真正的歧义。编号写死、环境只决定「这一项显不显示」，
                        //   按 6 的含义在任何环境里都是同一个。
                        //   用 when 守卫而不是在 case 里 if：不满足时这条 case 不匹配，
                        //   与「乱输一个数字」走完全相同的 default 分支（不新增任何提示）。
                        foreach (Item dug in CurrentEnvironment.DigSand())
                        {
                            AddItem(dug);
                        }
                        Console.WriteLine("你花了些力气，从沙丘里筛出一堆沙子。");
                        // 采沙是「行动」不是「攻击」：它对怪物本身不造成伤害，
                        // 但它会把遁在沙里的怪（沙虫）翻出来 —— 通用循环只喊一声，
                        // 具体反应由怪物自己决定（见 Monster.OnSandDug）。
                        foreach (Monster monster in monsters)
                        {
                            monster.OnSandDug();
                        }
                        turnConsumed = true;
                        break;
                    // 127 / 128 / 129 / 130 是调试指令，必须**先开开关**（255）才可用。
                    //
                    // 为什么写成 case ... when 而不是在 case 里 if：
                    //   守卫不成立时这条 case 标签就不匹配，switch 会继续往下找，
                    //   最后落到 default —— 也就是和「乱输一个数字」走**完全相同**的分支
                    //   刻意不为这种情况新增任何提示：否则玩家一乱按就能发现「这里藏着东西」，
                    //   而改造前它们是无条件生效的（127/128/129 一个守卫生效都没有）。
                    case 127 when DebugState.Enabled:
                        // ⚠️ 时长必须传 Buff.Permanent（-1 这个哨兵），**不能传负数回合**：
                        //   Buff 构造函数里是 `turns == Permanent ? Permanent : Math.Max(turns, 0)`，
                        //   所以 -12 会被夹成 0 → IsExpired 立刻为真 → buff 挂上就被回合管线清掉。
                        //   原先这里写的是 -12，超雄模式其实一直是「挂上即消失」（Hyberty反馈「buff 没了」）。
                        //   SurvivesBattleEnd 仍然为 true：这个调试 buff 本来就是常驻的。
                        AddBuff(new SuperMaleBuff(1, Buff.Permanent, true));
                        Console.WriteLine($"超雄模式已开启（永久，跨战斗保留）。当前 STR {Str:G4}");
                        break;
                    case 128 when DebugState.Enabled:
                        UnlockAllRecipes();
                        break;
                    case 129 when DebugState.Enabled:
                        // 定量发放任意道具（ID → 名称 → 数量）。
                        // 复用 DebugMenu 的那张 ItemFactory 表，不在这里再抄一份 ID 列表。
                        DebugMenu.GiveItems(this);
                        break;
                    case 130 when DebugState.Enabled:
                        // 战斗内挂任意 buff（ID → 效果量 → 剩余回合）。
                        // 与 129 同一结构：清单、选择、容错全在 DebugMenu 里，这里只转发一行，
                        // 免得「主菜单能挂、战斗中不能挂」两套逻辑各写一遍（CONVENTIONS 2.5）。
                        DebugMenu.AddBuffTo(this);
                        break;
                    case 132 when DebugState.Enabled:
                        // 行为计数（1 = 一回合一次行动，2 = 城市双动）。
                        // 做成指令而不是只留一个属性：没有入口的机制没法验，
                        // 「计数 2 时额外回合还能不能叠加」这种问题只能靠实机打一遍。
                        Console.WriteLine("每回合行动几次？（1–3）");
                        int actions = ReadMenuInt("输入次数（退格取消）");
                        if (actions >= 1 && actions <= 3)
                        {
                            ActionCount = actions;
                            // 注意是**下一回合**起：本回合的次数已在「玩家行动」那一步开始时读走了，
                            // 这里改的是下一次进来时读到的值。
                            Console.WriteLine("每回合行动次数 = " + ActionCount + "（下一回合起生效）");
                        }
                        else
                        {
                            Console.WriteLine("已取消，每回合行动次数仍是 " + ActionCount + "。");
                        }
                        break;
                    case 133 when DebugState.Enabled:
                        // 层数现在是每局随机的（普通 10-12 / 困难 7-11），光靠打是测不到
                        // 「第 11 层会长到多大」「第 12 层还是不是放射地」这些事的。
                        //
                        // 注意它**只改 GameProgress.Layer**，不重建地图 —— 地图是建图时按层数
                        // 定型的。要真正跳到那一层看，得配合主循环的换层流程；
                        // 这里给的是「下一个换层动作从第 N 层开始」。
                        Console.WriteLine("当前：第 " + GameProgress.Layer + " / " + GameProgress.LastLayer + " 层"
                            + "（" + Difficulty.NameOf(Difficulty.Current) + "）");
                        Console.WriteLine("跳到第几层？");
                        int wantLayer = ReadMenuInt("（退格取消）");
                        if (wantLayer >= GameProgress.FirstLayer && wantLayer <= GameProgress.LastLayer)
                        {
                            GameProgress.SetLayerForDebug(wantLayer);
                            PlayerRow = 0;
                            PlayerCol = 0;
                            Console.WriteLine("层数已设为 " + GameProgress.Layer + "。");
                        }
                        else if (wantLayer != -1)
                        {
                            Console.WriteLine("只能填 " + GameProgress.FirstLayer + "-" + GameProgress.LastLayer + "。");
                        }
                        break;
                    case 134 when DebugState.Enabled:
                        // 难度：现在只有普通/困难两个真档（fatal 只占位）。
                        // 切完之后**要重新开一局才看得出区别** —— 环境秒数、矿脉数都是建图时定的。
                        Console.WriteLine("当前难度：" + Difficulty.NameOf(Difficulty.Current));
                        Console.WriteLine("1. 普通   2. 困难");
                        int wantDiff = ReadMenuInt("（退格取消）");
                        if (wantDiff == 1 || wantDiff == 2)
                        {
                            Difficulty.SetForDebug(wantDiff == 2 ? GameDifficulty.Hard : GameDifficulty.Normal);
                            Console.WriteLine("难度：" + Difficulty.NameOf(Difficulty.Current) + "（新游戏将应用全部难度规则）。");
                        }
                        else if (wantDiff != -1)
                        {
                            Console.WriteLine("已取消。");
                        }
                        break;
                    case 255:
                        // 255 只负责开开关（并打印提示）—— 现在它真的有意义了：
                        // 127/128/129/130 与主菜单的调试项都读同一个 DebugState。
                        DebugState.Enable();
                        Console.WriteLine("已开启调试模式。");
                        break;
                    default:
                        Console.WriteLine("当前没有这个操作，请重新选择。");
                        break;
                }
                // 失败提示不能随子菜单一起被下一次 ClearLog 擦掉。
                if (!turnConsumed && _screen?.CaptureLog() is [var message] && !string.IsNullOrWhiteSpace(message))
                    feedback = message;
            }   // while (!turnConsumed)
        }

        /// <summary>
        /// 读一个整数。输入非法时提示并重新读取，绝不抛异常。
        /// 替代原先裸用的 int.Parse(Console.ReadLine()) —— 那样在菜单里输入一个字母就会让整个游戏崩溃。
        /// prompt 会同时显示在右侧日志与输入框里（输入框是 TUI 的光标所在处）。
        ///
        /// 返回 <c>-1</c> 表示**输入流已结束（EOF）**，调用方按「取消」处理；
        /// 同时 <see cref="InputClosed"/> 会被置位，供上层（战斗循环 / 开局方向循环）收场。
        ///
        /// 为什么用 -1 当取消哨兵：各调用点的提示里本来就写着「-1取消」「-1即退出」
        /// （饰品栏、背包），-1 从来不是任何合法编号（编号一律从 0 起），所以不会与真实输入撞车，
        /// 也不需要给 5 个调用点各改一次签名。
        ///
        /// ⚠️ 空行（<c>""</c>）不是 EOF：空行按原来的「输入无效」重问 —— 那是玩家有意不选，
        /// 与「输入流没了」是两件事，不能混为一谈。
        /// </summary>
        internal int ReadEventNumber(string prompt) => ReadInt(prompt);

        private int ReadInt(string prompt) => ReadNumber(prompt, TerminalPlay.InputMode.Line);
        private int ReadMenuInt(string prompt, bool zeroBack = false) =>
            ReadNumber(prompt, zeroBack ? TerminalPlay.InputMode.ZeroBack : TerminalPlay.InputMode.Back);

        private int ReadTarget(string prompt, int count) => ReadNumber(prompt,
            count <= 10 ? TerminalPlay.InputMode.Target : TerminalPlay.InputMode.Back);

        private int ReadNumber(string prompt, TerminalPlay.InputMode mode)
        {
            while (true)
            {
                // 提示写进日志区，而不是输入框。
                // 输入框现在只画 ">"：提示文字 + 终端回显叠在同一个框里，输入次数一多就会错位
                // （提示与词条重叠 / 上一句的残影），详见 ConsoleScreen.RedrawInputBox。
                Console.WriteLine(prompt);
                string line = TerminalPlay.ReadLine(mode);
                if (line == null)
                {
                    // EOF：再循环一次 ReadLine 还是立刻返回 null，重问就是不读输入的 CPU 空转 + 刷屏。
                    // 所以这里不重问，直接把这当成「取消」交回调用方。
                    _inputClosed = true;
                    return -1;
                }
                if (int.TryParse(line, out int value))
                {
                    return value;
                }
                Console.WriteLine("请输入数字。");
            }
        }

        /// <summary>
        /// 道具用完之后刷新右侧两个框（状态框 + Buff 框）。
        ///
        /// 为什么需要它：道具的 <c>Use</c> 可以直接改玩家状态 —— 镜子(45) 就会对换
        /// Base 属性并夹低 Hp，而 <see cref="Player.OpenItems"/> 原先只做收尸（RemoveConsumedItems），
        /// 没有刷新界面。于是在战斗中用镜子，状态框里还是换之前的血量/防御/力量，
        /// 一直要等到怪物打中（TakeDamage 里会刷新）或下一回合才更新 —— 玩家会以为道具没生效。
        ///
        /// 为什么用 internal 而不是 public：这是**界面**的事，只有同程序集的道具使用路径
        /// 该调它；公开出去等于允许游戏逻辑在任何地方刷界面（CONVENTIONS 1.2 的可见性口径）。
        /// </summary>
        internal void RefreshAfterItemUse()
        {
            RefreshMapReveal();
            RefreshStatus();
            RefreshBuffBox();
        }

        /// <summary>
        /// 往**信息框**推一条状态变化（获得物品 / 装备变化 / 中了 debuff）。
        ///
        /// 为什么需要这个入口：这些播报原先都是 Console.WriteLine，与战斗叙事
        /// （谁打谁、伤害多少）混在同一个日志框里 —— 打起来之后
        /// 「你获得了木头 x3」「你中了锈蚀」「锈铁傀儡受到 12 点伤害」全挤在一起，
        /// 玩家根本分不清刚才到底发生了什么。分框之后两边各自只说自己那一类事。
        ///
        /// 没有界面（探针 / 读档前初始化 / 调试路径）时退回 Console.WriteLine ——
        /// 信息不会丢，只是没框可放。
        /// </summary>
        public void NotifyInfo(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            if (_screen == null)
            {
                Console.WriteLine(message);
                return;
            }
            _screen.AppendLog(message);
        }


        /// <summary>
        /// 血量条形图（如 `██████----`），10 格宽。
        ///
        /// 使用实心块与 ASCII 横线，避免空心方块在部分终端显示为问号。
        ///
        /// 边界：BaseHp ≤ 0（不该发生）时返回全空条并避免除零；Hp 为负时按 0 算。
        /// </summary>
        private string HealthBar()
        {
            const int cells = 10;
            double ratio = BaseHp <= 0 ? 0 : Math.Clamp(Hp / BaseHp, 0, 1);
            int filled = (int)Math.Round(ratio * cells);
            return new string('█', filled) + new string('-', cells - filled);
        }

        /// <summary>
        /// 探索和战斗共用固定四行，菜单打开时也保留当前属性。
        ///
        /// internal 而不是 private：`Tools.AdvanceEnvironment` 在环境推进之后要立刻刷一次 ——
        /// 否则状态栏里的「水淹洞穴水位 N/15」会显示**推进前**的旧值（实测涨潮者的潮涌
        /// 已经把水位涨上去了，面板还写着 0/15，玩家会以为技能没生效）。
        /// </summary>
        /// <summary>
        /// 后台重绘线程的回调（每 120ms 一次，见 <see cref="ConsoleScreen.StartLiveRefresh"/>）。
        ///
        /// 只重算「会自己随时间变」的东西 —— 目前就是状态栏（放射性区域在后台改血量）
        /// 和信息框（播报排在队列里，RefreshStatus → OnScreenRefresh 时顺带排空）。
        /// 敌人 / Buff / 地图在「玩家卡在输入框」时不会变，重画它们只会白闪。
        ///
        /// ⚠️ 这个方法会在**后台线程**上跑：只许读字段、调 Draw*，不要改游戏状态。
        /// </summary>
        private void RepaintLiveRegions() => RefreshStatus();

        internal void RefreshStatus()
        {
            if (_screen == null) return;

            // 环境的主线程落点也挂在这里，而不是只挂在 DrawScreen 上。
            // 原因（实测踩到）：战斗循环**不是每回合都重画整个界面**，它只刷状态栏 ——
            // 于是放射性区域的后台线程攒下的播报要等到「下一次完整重绘」才出现，
            // 而那个时机可能是十几秒以后。RefreshStatus 是所有「界面要更新」路径的必经点，
            // 挂在这儿才能保证到点就画出来。
            // 幂等：重复调用只会启动一次线程、排空一个空队列。
            CurrentEnvironment?.OnScreenRefresh(this);

            // 第一行现拼：房间类型 + 玩家名（名字会被镜子改成「左旋-张三」，不能缓存整行）
            string location = EscapedThroughWindow ? "窗外" : _lastRoomType.DisplayName();
            Environment env = CurrentEnvironment;
            _screen.DrawStatus(FormatPlayerStatus(location, _screen.StatusWidth));
            RefreshTacticalInfo(env);
        }

        private string FormatPlayerStatus(string location, int width)
        {
            string hp = $"血量:{Hp:F1}/{BaseHp:F1}";
            string bar = " " + HealthBar();
            if (ConsoleScreen.DisplayWidth(hp + bar) <= width) hp += bar;
            else if (ConsoleScreen.DisplayWidth(hp) > width) hp = $"HP:{Hp:0.#}/{BaseHp:0.#}";
            string defense = $"DEF:{Def:F1}  护盾:{Shield:F1}";
            string offense = $"STR:{Str:F1}  ATK:{Atk:F1}";
            if (ConsoleScreen.DisplayWidth(defense) > width) defense = $"DEF:{Def:0.#} 盾:{Shield:0.#}";
            if (ConsoleScreen.DisplayWidth(offense) > width) offense = $"STR:{Str:G4} ATK:{Atk:G4}";
            return $"当前房间:{location}  {RunDisplayName}\n{hp}\n{defense}\n{offense}";
        }

        private int _tacticalInfoPage;

        private void RefreshTacticalInfo(Environment env)
        {
            List<string> lines = [];
            void AddProvider(ITacticalInfoProvider provider)
            {
                if (provider == null) return;
                lines.AddRange(provider.DescribeTacticalInfo(this).Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }

            AddProvider(env);
            foreach (Item item in Accessories.ToArray())
                if (item is ITacticalInfoProvider provider) AddProvider(provider);
            if (lines.Count == 0) lines.Add($"第 {GameProgress.Layer}/{GameProgress.LastLayer} 层");

            int pageCount = (lines.Count + ConsoleScreen.InfoRows - 1) / ConsoleScreen.InfoRows;
            _tacticalInfoPage %= pageCount;
            string title = pageCount > 1 ? $"信息 {_tacticalInfoPage + 1}/{pageCount} (9翻页)" : "信息";
            _screen?.DrawInfo(string.Join("\n", lines.Skip(_tacticalInfoPage * ConsoleScreen.InfoRows).Take(ConsoleScreen.InfoRows)), title);
        }
        /// <summary>
        /// 把战场上的敌人列表喂给左列顶部的「敌人框」。
        ///
        /// 格式：每行 "[i] 僵尸(30.0)"，最多 <see cref="ConsoleScreen.MaxEnemyRows"/> 行；
        /// 不足的行由 DrawEnemies 自己补空。
        /// 先把实际怪物数交给 <see cref="ConsoleScreen.SetEnemyRows"/>：它会调整 EnemyRows
        /// 并重排左列（日志框 / 输入框都会跟着上下移动），然后再画内容 ——
        /// 顺序不能反，否则 SetEnemyRows 里的整屏重排会用「旧 EnemyRows」重画敌人框。
        /// 0 只怪时 SetEnemyRows 会夹到 1 行（空框仍是「这里没有敌人」的提示）。
        /// 行尾的空格要 TrimEnd：Monster.ToString() 结尾自带一个空格（那是给
        /// SelectTarget 的 "0. 僵尸(30.0)   1. ..." 横向排列用的），框内显示不需要它。
        /// </summary>
        /// <summary>
        /// 清空日志区。**每一"屏"提示之前调一次**（Hyberty 2026-11-21）：
        ///   · 战斗：开战前、每个大回合开头；
        ///   · 地图：每次回到方向提示之前。
        ///
        /// 目的：日志区只放**这一屏发生的事**，不让上一屏的旧内容混进来。
        /// 没装分栏界面时什么都不做（战斗/地图也能在没有界面的场合跑，比如探针）。
        /// </summary>
        public void ClearLog() => _screen?.ClearLog();

        /// <summary>切换左列日志框的标题（"战斗" / "背包" / "合成" …）。见 <see cref="ConsoleScreen.SetLogTitle"/>。</summary>
        public void SetLogTitle(string title) => _screen?.SetLogTitle(title);

        /// <summary>
        /// **打开一个面板的统一样式**（Hyberty 2026-11-21 指出的 OOP 问题）。
        ///
        /// 背包、合成、饰品栏是同一类东西：打开 → 操作 → 关闭。
        /// 三者的三条规矩必须完全一致，否则迟早有一条走样：
        ///   ① 打开时把日志框标题换成面板名（玩家知道自己进了哪个界面）；
        ///   ② 返回 true = 真的做了事（消耗行动），false = 只是看了看（回到菜单重选）；
        ///   ③ 面板关闭后恢复战斗标题。
        ///
        /// 抽出来之后，加第四个面板只要 `OpenPanel("新面板", () => XxxMenu())` 一行。
        /// </summary>
        private bool OpenPanel(string title, Func<bool> panel)
        {
            SetLogTitle(title);
            bool consumed = panel();
            SetLogTitle(BattleMenuTitle);
            return consumed;
        }

        /// <summary>战斗菜单时日志框的标题。</summary>
        private string BattleMenuTitle => CurrentRoom?.IsHot == true ? "战斗【高温】" : "战斗";

        private void RefreshEnemyBox(List<Monster> monsters)
        {
            if (_screen == null) return;

            _screen.SetEnemyRows(monsters.Count);

            // 显示格式（`[i] 名字(血) - 意图`）由 MonsterIntents 决定，这里只负责画：
            // 界面不该知道「意图怎么拼词」这件事。
            // 兜底：正常流程里 SetInBattle(true) 会建好 _intents，
            // 但调试路径有可能在没走 SetInBattle 的情况下重画敌人框。
            _intents ??= new MonsterIntents(monsters);
            _screen.DrawEnemies(string.Join("\n", _intents.FormatLines(this, ConsoleScreen.MaxEnemyRows, _screen.LeftWidth - 4)));
        }

        /// <summary>
        /// 进入/离开战斗。战斗状态会影响状态栏内容；离开战斗时顺手清空敌人框。
        ///
        /// 「战斗结束清空敌人框」为什么放在这里 —— Tools.RunBattle 用 try/finally
        /// 保证无论怎么退出都会走 SetInBattle(false)，在 Player 这一侧清空能覆盖
        /// 全部战斗入口（FightRoom / BossRoom / DebugMenu），不必去动 Tools.cs。
        ///
        /// 不清的后果：最后一名敌人被打死那次，OnPlayerTurn 里的 RefreshEnemyBox
        /// 不会再被调用（怪死光后循环直接 break），框里会残留一个 0 血的敌人。
        /// </summary>
        public void SetInBattle(bool v)
        {
            ResetRhythm();
            _tempoHits = 0;
            _tempoAttacked = false;
            _defenseTurns = 0;
            UpdateDefenseRemaining(0, "battle_end");
            Shield = 0;
            _inBattle = v;
            if (v)
            {
                // 战斗计数：Tools.RunBattle 在开战时调用一次 SetInBattle(true)、
                // 在 finally 里调用一次 SetInBattle(false)，所以这里 +1 恰好是「每场战斗一次」。
                // 不要挪到 RunBattle 的循环里（那会按回合累加），也不要挪到 OnEnter
                // （调试战斗 / 将来的其它战斗入口会绕过房间）。
                AddFightCount();
                ApplyEquipmentPassives();

                // 意图编排者：本场战斗每回合由它给全体怪物摇一次意图。
                // 开战时建一个，留到战斗结束 —— 敌人框每回合都要用它格式化。
                _intents = null;      // 先清：下面 RefreshEnemyBox 会重新注入
            }
            else
            {
                _intents = null;
                // 空战斗 = 0 只怪：敌人框缩回 1 行，把省下的纵向空间还给日志
                // （上限与夹取见 ConsoleScreen.SetEnemyRows）。
                _screen?.SetEnemyRows(0);
                _screen?.DrawEnemies("");         // 空串 = 敌人框只剩 1 行空白
            }
            // 进/出战斗都要重算派生值：水量的修正、buff 的修正都得反映进来
            RecomputeStats();
            RefreshStatus();
            RefreshBuffBox();
        }

        /// <summary>
        /// 用分区布局重画「地图」与「状态」两块固定区域。
        /// 注意这里不再清屏：地图固定在屏幕上方，日志在下方滚动，两者互不影响。
        /// </summary>
        private void DrawScreen(ConsoleScreen screen, Room[][] map, IsaacMazeGenerator tmg)
        {
            DiscoveryJournal.DiscoverPlayerState(this);
            // 把玩家坐标一起交过去：131 传送可以把人送到**没有房间**的格子上，
            // 那种格子不画星号的话地图上就找不到自己了（见 IsaacMazeGenerator.ToDisplayString(int,int)）。
            _displayMapGenerator = tmg;
            _displayMapRevealed = HasMapRevealSource;
            DrawPlayerMap(screen, tmg);
            if (PlaytestRecorder.Enabled)
                PlaytestRecorder.Record("PLAYER", new
                {
                    layer = GameProgress.Layer, row = PlayerRow, col = PlayerCol,
                    hp = Hp, maxHp = BaseHp,
                    inventory = Inventory.Select(i => new { i.Id, i.Count, i.Contaminated }).ToArray(),
                    accessories = Accessories.Select(i => new { i.Id, i.Count, i.Contaminated }).ToArray()
                });

            // 辐射热力图（radmap.log）：给独立窗口的脚本读。
            // 放在这里而不是每帧：地图内容只在换房/换层时变，Refresh 内部还会比对内容、没变不写盘。
            RadiationMapExport.Refresh(this, tmg);

            // 只记「在哪个房间」；状态栏首行由 RefreshStatus 现拼（房间 + 玩家名）。
            // 「当前位置」已按要求去掉：地图上玩家所在格子本来就有 * 标记，再报坐标是冗余。
            _lastRoomType = map[PlayerRow][PlayerCol]?.Type ?? RoomType.Blank;

            // 环境的主线程落点：放射性区域在这里启计时线程、并把后台攒的播报画进信息框。
            // 必须放在 RefreshStatus 之前 —— 那一行状态要读环境的「已受几次」。
            CurrentEnvironment?.OnScreenRefresh(this);

            RefreshStatus();
            RefreshBuffBox();
        }

        private IsaacMazeGenerator _displayMapGenerator;
        private bool _displayMapRevealed;
        private bool HasMapRevealSource => Inventory.Concat(Accessories).Any(item => item.Count > 0 && item is IMapRevealSource);

        private void RefreshMapReveal()
        {
            if (_screen == null || _displayMapGenerator == null) return;
            bool reveal = HasMapRevealSource;
            if (reveal == _displayMapRevealed) return;
            _displayMapRevealed = reveal;
            DrawPlayerMap(_screen, _displayMapGenerator);
        }

        private void DrawPlayerMap(ConsoleScreen screen, IsaacMazeGenerator generator)
        {
            string full = generator.ToDisplayString(PlayerRow, PlayerCol, _displayMapRevealed);
            string compact = TerminalPlay.Enabled ? null :
                generator.ToDisplayString(PlayerRow, PlayerCol, _displayMapRevealed, compact: true);
            screen.DrawMap(full, compact);
        }

        /// <summary>
        /// 按地图文本算出一个尺寸合适的分栏界面（**只算尺寸，不装**）。
        ///
        /// 抽出来的原因：正局（<see cref="RunMainLoop"/>）与调试战斗
        /// （<see cref="RunDebugBattleOnScreen"/>）都需要同一套尺寸规则 ——
        /// 各写一遍的话，哪天地图渲染改了列宽，总有一边会错位。
        /// </summary>
        private static ConsoleScreen CreateScreenFor(IsaacMazeGenerator tmg)
        {
            string[] mapLines = tmg.ToDisplayString().TrimEnd('\r', '\n').Split('\n');
            int mapColumns = mapLines.Max(line => line.Length);
            return new ConsoleScreen(mapLines.Length, mapColumns);
        }

        /// <summary>
        /// **调试战斗专用**：装上分栏界面打一场，结束后自动还原输出。
        ///
        /// 为什么调试战斗也要有框：以前它直接往真实控制台打，敌人框 / 状态框 / Buff 框全都没有，
        /// 于是「多怪时敌人框自适应」「Buff 框排版」这些**只能在框里看出来的问题**，
        /// 调试战斗根本验不了 —— 只能开正局碰运气。
        ///
        /// 与正局的区别（都是有意为之）：
        ///   · 不调 SaveSession.Begin —— 调试战斗不是一局，不该被"关窗口自动存档"写进档案；
        ///   · 不解锁配方、不触发房间事件 —— 这里只打一场战斗，不进入地图循环；
        ///   · `pendingEnter` 之类的地图循环逻辑一概不参与，地图只用来撑版面 + 提供环境。
        /// </summary>
        /// <param name="map">调试用的地图（目前是 10×10 生成图，只为版面与环境）</param>
        /// <param name="monsters">这一场的敌人</param>
        /// <param name="env">环境对象（与 <c>map</c> 里房间用的是同一个实例）</param>
        public void RunDebugBattleOnScreen(Room[][] map, IsaacMazeGenerator tmg, List<Monster> monsters, Environment env)
        {
            ConsoleScreen screen = CreateScreenFor(tmg);
            screen.Install();
            _screen = screen;

            // 开后台重绘：调试战斗里也卡在 ReadLine 上，放射性区域照样要能实时掉血
            screen.StartLiveRefresh(RepaintLiveRegions);

            try
            {
                // 先把地图与状态画出来，玩家一进场就能看到框（而不是先看到一片空白）
                DrawScreen(screen, map, tmg);

                // 战斗本体：与正局完全同一条通路（Tools.RunBattle），
                // 所以敌人框 / 状态栏 / Buff 框 / 日志区在这里的行为与正局一致。
                Tools.RunBattle(this, monsters, env);
            }
            finally
            {
                env?.OnLeaveLayer();
                // 与 RunMainLoop 同一顺序：先落标记，再还原输出
                _screen = null;
                screen.Uninstall();
            }
        }

        public void StartGame(Room[][] map, IsaacMazeGenerator tmg)
        {
            // 第十章「进度解锁」：按累计通关次数补背包容量 / 自带玻璃罐 / 初始 DEF·HP / 配方 1。
            // 只在新开局套用 —— 读档走 ContinueGame，那些加成已经在存档的 BaseXxx 里了。
            ProgressUnlocks.ApplyToNewRun(this);
            if (Profile.Current.PendingHybertyDrops > 0)
            {
                AddItem(new HybertyDrop(Profile.Current.PendingHybertyDrops));
                Profile.Current.PendingHybertyDrops = 0;
            }
            if (Profile.Current.PendingNullItems > 0)
            {
                AddItem(new NullItem(Profile.Current.PendingNullItems));
                Profile.Current.PendingNullItems = 0;
            }
            Profile.Save();

            JoinMap(map);
            RunMainLoop(map, tmg, pendingEnter: true, unlockRecipes: true);
        }

        /// <summary>
        /// 读档进入：与 <see cref="StartGame"/> 的差别只有三点。
        ///
        /// 1. **不再解锁配方** —— `AddDefaultRecipes()` 会打印「你成功添加了合成表0!」，
        ///    读档时重跑一遍只是噪音；配方已由 `SaveRestorer` 按存档档位补过。
        /// 2. **不触发房间事件** —— `pendingEnter = false`：读档不是「走进这个房间」，
        ///    否则一读档就又打一场已经打过的战斗、再搜一遍已经搜过的空房间。
        /// 3. **站回存档时的格子**，而不是起始房间。
        /// </summary>
        public void ContinueGame(Room[][] map, IsaacMazeGenerator tmg, int row, int col)
        {
            // 直接落在存档那一格：地图是刚用种子重建的空地图（没有任何 * 标记），
            // 所以不需要「先清标记再补一个」那套麻烦事。
            JoinMap(map, row, col);
            if (CurrentRoom is CraftRoom station) station.RestoreStationRecipes(this);

            // 派生值按「基础值 + 当前环境」重算一次（CONVENTIONS 2.3 的重算制）
            RecomputeStats();

            RunMainLoop(map, tmg, pendingEnter: false, unlockRecipes: false);
        }

        /// <summary>
        /// 主循环本体：新开局与读档共用。
        ///
        /// 两个入口的差异全部收成参数，**循环本身只有一份** ——
        /// 否则以后改循环（加楼层、加存档点）会漏掉其中一条路径。
        /// </summary>
        private void ShowHybertyExplorationConversation(bool firstRoomVisit)
        {
            if (CurrentEnvironment?.Type == EnvType.FoggedCity)
            {
                if (!DialogueProfile.VisitedFoggedCity)
                {
                    DialogueProfile.VisitedFoggedCity = true;
                    if (!IsDebugExploration) Profile.Save();
                }
                return;
            }
            if (!IsAlive || Difficulty.Current != GameDifficulty.Normal)
                return;

            int layer = GameProgress.Layer;
            if (Profile.Clears == 0 && layer == GameProgress.LastLayer && CurrentRoom is StartRoom
                && LastHybertyConversationLayer < layer)
            {
                WriteRoomDialogue(HybertyDialogue.FinalLayer);
                LastHybertyConversationLayer = layer;
                return;
            }

            if (!firstRoomVisit || (LastHybertyConversationLayer != 0 &&
                Random.Shared.NextDouble() >= HybertyDialogue.ExplorationChance))
                return;

            ProfileData memory = DialogueProfile;
            string[] greeting = HybertyDialogue.Greeting(memory.HybertyEncounterCount);
            // 前三次只打招呼。之后每层最多接一段未读剧情，整次相遇只计一次。
            if (memory.HybertyEncounterCount >= 3 && layer > LastHybertyConversationLayer
                && memory.VisitedFoggedCity && memory.SeenHybertyConversations.Add(HybertyDialogue.FoggedCityTopicId))
            {
                greeting = [.. greeting, .. HybertyDialogue.FoggedCityTopic];
            }
            else if (memory.HybertyEncounterCount >= 3 && Profile.Clears == 0 && layer > LastHybertyConversationLayer)
            {
                var candidates = HybertyDialogue.Exploration.Where(dialogue =>
                    layer >= dialogue.EarliestLayer && layer <= dialogue.LatestLayer
                    && !memory.SeenHybertyConversations.Contains(dialogue.Id)).ToArray();
                if (candidates.Length > 0)
                {
                    var selected = candidates[Random.Shared.Next(candidates.Length)];
                    greeting = [.. greeting, .. selected.Lines];
                    memory.SeenHybertyConversations.Add(selected.Id);
                }
            }

            WriteRoomDialogue(greeting);
            LastHybertyConversationLayer = layer;
            memory.HybertyEncounterCount++;
            if (!IsDebugExploration) Profile.Save();
        }

        internal void WriteRoomDialogue(string[] lines)
        {
            CurrentRoom?.ExplorationLog.AddRange(lines);
            HybertyDialogue.Write(lines);
        }

        private void ShowRoomRecord(ConsoleScreen screen)
        {
            var records = CurrentRoom?.ExplorationLog ?? [];
            var lines = screen.WrapLogRows(records.Select(ConsoleScreen.LogRow.Full)).ToArray();
            SetLogTitle("房间记录");
            int page = 0;
            int pageSize = Math.Max(1, screen.LogRows - 2);
            int pageCount = Math.Max(1, (lines.Length + pageSize - 1) / pageSize);
            while (true)
            {
                var rows = lines.Length == 0
                    ? [ConsoleScreen.LogRow.Full("这间房还没有记录。")]
                    : lines.Skip(page * pageSize).Take(pageSize);
                screen.ShowRecordPage(rows, $"{page + 1}/{pageCount}  1.下一页  2.上一页  0.返回");
                string input = TerminalPlay.ReadLine(TerminalPlay.InputMode.ZeroBack);
                if (input == null)
                {
                    _inputClosed = true;
                    break;
                }
                if (input.Trim() == "0") break;
                if (input.Trim() == "1") page = Math.Min(page + 1, pageCount - 1);
                if (input.Trim() == "2") page = Math.Max(0, page - 1);
            }
            ClearLog();
        }

        private void RunMainLoop(Room[][] map, IsaacMazeGenerator tmg, bool pendingEnter, bool unlockRecipes)
        {

            // 分栏界面：尺寸由地图文本决定（行数 = rows*2+1，列数算最长一行）
            ConsoleScreen screen = CreateScreenFor(tmg);
            screen.Install();
            _screen = screen;              // 供 RefreshStatus / ReadInt 使用

            // 开后台重绘（理由见 ConsoleScreen.StartLiveRefresh）：
            // 主线程会一直卡在 ReadLine 上，放射性区域的后台掉血必须自己刷出来。
            screen.StartLiveRefresh(RepaintLiveRegions);

            // 登记「当前对局」，让退出钩子（关窗口 / Ctrl+C）能拿到玩家、地图和生成器
            if (!IsDebugExploration) SaveSession.Begin(this, map, tmg);
            PlaytestRecorder.Record("RUN_START", new { seed = GameProgress.RunSeed, difficulty = Difficulty.Current.ToString(), layer = GameProgress.Layer, lastLayer = GameProgress.LastLayer, environment = tmg.LayerEnvironment?.Type.ToString(), resumed = !unlockRecipes, debug = IsDebugExploration });
            // ⚠️ 开场白「游戏开始！输入方向探索地图。」与「方向：0上 1下 2左 3右，4 退出。」
            //   已删（Hyberty 2026-11-21 的日志清理）。理由：日志现在**每一屏开头都会清空**，
            //   这两行打印在循环之前，第一次清屏就没了 —— 等于白写，还让「4 退出」
            //   永远看不到。操作提示改成每屏都出现的菜单行（见下面的 4/5/6/7）。

            // 开局解锁「配方0」（内容见 AddDefaultRecipes；原先这里括注「热硫 + 玻璃罐」，
            // 早已漏掉水瓶，这次补全配方 0 后更不完整，故去掉括注、只留方法名这一处真相）。
            // 历史：这个方法原先只在一个已删除的调试入口里被调用，主游戏从来没解锁过任何配方，
            // 导致玩家选「4.徒手合成」永远只会看到「你没有任何道具合成!」。
            // 放在 Install 之后，提示才会进日志区（放前面会被 Install 的清屏抹掉）。
            // 读档不重跑（理由见 ContinueGame）。
            if (unlockRecipes)
            {
                AddDefaultRecipes();
            }
            // 这样玩家先看到自己身处何地，再看到房间里发生了什么。
            bool justMoved = false;


            try
            {
                while (IsAlive)
                {
                    // ---- 1. 地图 + 状态（分区绘制，不会影响日志区）----
                    DrawScreen(screen, map, tmg);

                    // 标题说明当前界面；**高温这类整屏不变的机制也拼在这里**（Hyberty 2026-11-21）——
                    // 它不会随清屏消失，玩家随时能看见"这房间不一样"。
                    SetLogTitle(map[PlayerRow][PlayerCol]?.IsHot == true ? "探索【高温】" : "探索");
                    if (!pendingEnter && CurrentRoom is { } retainedRoom)
                        screen.RestoreExplorationLog(retainedRoom.ExplorationLog, keepRecentResult: true);

                    if (justMoved)
                    {
                        justMoved = false;
                    }

                    // ---- 2. 房间事件（宝箱、战斗等）----
                    if (CurrentRoom is StartRoom &&
                        CurrentEnvironment is LostCompound.MapEnvironment.Environments.Mine { EntryOfferResolved: false } mine)
                    {
                        int choice = ReadMenuInt($"井口有把镐子。1. 用当前生命的 {DifficultyValues.MineEntryHpRatio:P0} 交换  0. 离开", true);
                        if (!_inputClosed)
                        {
                            if (choice == 1 && Inventory.Count < InventoryCapacity)
                            {
                                Hp -= Hp * DifficultyValues.MineEntryHpRatio;
                                AddItem(new Pickaxe(1));
                                mine.EntryOfferResolved = true;
                            }
                            else if (choice == 1)
                                Console.WriteLine("背包已满，腾出一格再来换吧。");
                            else
                                mine.EntryOfferResolved = true;
                        }
                    }
                    if (pendingEnter)
                    {
                        pendingEnter = false;
                        bool hasRoomRecord = CurrentRoom?.ExplorationLog.Count > 0;
                        if (PlaytestRecorder.Enabled)
                            PlaytestRecorder.Record("ROOM_ENTER", new { layer = GameProgress.Layer, row = PlayerRow, col = PlayerCol, room = CurrentRoom?.Type.ToString(), cleaned = CurrentRoom?.IsCleaned });
                        bool firstRoomVisit = CurrentRoom is { IsCleaned: false } and (EmptyRoom or FightRoom or TreasureRoom);
                        if (CurrentRoom is { IsHot: true, IsCleaned: false })
                            Console.WriteLine("【高温房间】空气滚烫，水量消耗加快。");
                        // 经 131 传送到空地时这里没有房间，没有事件可触发（星号仍在地图上）。
                        map[PlayerRow][PlayerCol]?.OnEnter(this);
                        if (EscapedThroughWindow)
                        {
                            SetLogTitle("窗外");
                            DrawScreen(screen, map, tmg);
                            if (!TerminalPlay.Enabled) BattleDelay.Tick(1200);
                            break;
                        }
                        if (!hasRoomRecord && CurrentRoom is { } enteredRoom)
                        {
                            string[] recentLog = screen.CaptureLog()
                                .Where(line => !enteredRoom.ExplorationLog.Contains(line)).ToArray();
                            enteredRoom.ExplorationLog.AddRange(recentLog);
                        }
                        OfferFloodedCavernSulphur();
                        ShowHybertyExplorationConversation(firstRoomVisit);
                        if (hasRoomRecord && CurrentRoom is { } revisitedRoom)
                            screen.RestoreExplorationLog(revisitedRoom.ExplorationLog, keepRecentResult: false);

                        // 换层后的那一次存档：等起点房的 OnEnter（开局三选一）走完再存，
                        // 否则会存下「本层开局道具还没发」的状态（见 _saveAfterEnter 的注释）。

                    }

                    // ---- 2.5 换层 / 通关（BossRoom 打完 Boss 时举的牌）----
                    // 放在房间事件之后、画图之前：换完图要立刻画新的那张，
                    // 而不是先画一遍旧图再画新图（会闪一下，而且旧图的房间不该再触发事件）。

                    if (_saveAfterEnter)
                    {
                        _saveAfterEnter = false;
                        SaveCurrentProgress(map, tmg);
                    }
                    if (GameCleared)
                    {
                        if (Difficulty.Current == GameDifficulty.Fatal && !Difficulty.FatalSecondStage)
                        {
                            GameCleared = false;
                            WriteRoomDialogue(HybertyDialogue.FatalTransition);
                            string answer = TerminalPlay.ReadLine();
                            while (answer != null && answer.Trim() != "-1") answer = TerminalPlay.ReadLine();
                            Difficulty.EnterFatalSecondStage();
                            AdvanceLayer(ref map, ref tmg, ref screen, restart: true);
                            pendingEnter = true;
                            continue;
                        }
                        break;      // 通关：退出循环，收尾在 finally 之后处理
                    }
                    if (!IsAlive) break;
                    bool canAdvance = NextLayerRequested || map.SelectMany(row => row).Any(room => room is BossRoom { IsCleaned: true });
                    if (canAdvance) Console.WriteLine($"{(TerminalPlay.SingleKey ? "N" : "-1")}. 前往下一层（也可继续探索或整理背包）");
                    // ---- 3. 事件可能改变了状态（如水量），重画一次 ----
                    DrawScreen(screen, map, tmg);

                    // ★ 刚在房间里死了（战斗 / 环境）就直接收场（Hyberty 2026-11-21）。
                    //   为什么必须在这里判：while 的条件只在**循环顶部**检查，
                    //   而战斗发生在这一轮的中段 —— 不判的话死后还会再画一屏
                    //   「可行动方向 + 4.退出 5.使用道具…」，让玩家对着菜单发呆。
                    if (!IsAlive) break;
                    RemoveSpentIodine();
                    OfferFloodedCavernSulphur();

                    if (Hyberty.CanUseWindowEnding && Profile.Current.HasEncounteredWindowHyberty
                        && CurrentEnvironment?.Type == EnvType.RadioactiveArea)
                    {
                        Console.WriteLine(HybertyDialogue.RetryHint);
                    }

                    ShowAvailableDirections();
                    ShowQuickSlots();
                    Console.WriteLine($"8.快捷合成  {(TerminalPlay.SingleKey ? "R" : "10")}.房间记录  {TerminalPlay.WeaponKey}.武器槽（{MainWeapon?.Name ?? "空手"}）");
                    if (CurrentRoom is MagicRoom) Console.WriteLine($"{(TerminalPlay.SingleKey ? "M" : "11")}. 魔法台（给剑附魔）");

                    // 地图上也能用的三项（原先只有战斗菜单里才有 —— 玩家反馈「发现只有战斗才能
                    // 装配道具 / 合成」，这是真的：OpenItems / CraftMenu / OpenAccessoryMenu
                    // 之前只挂在 OnPlayerTurn 的战斗 switch 里）。
                    // 放这里而不是让它们在别处各调一次：地图循环每回合都会回到这里，
                    // 与方向输入共用同一个 ReadLine，行为统一（输入 5/6/7 不移动，直接 continue）。
                    // 每屏都打一次：日志每屏清空，所以「怎么操作」必须跟着这一屏走。
                    // 「4.退出」原先只在开场白里说一次，现在并到这一行 —— 它是常驻指令，不是一次性说明。
                    // 调试模式下把指令也列出来：这些指令地图上本来就能用
                    // （见下面 `direction is 127 or 128 or 129 or 130` 与 131 两个分支），
                    // 但原先只有战斗菜单会打出来，玩家在地图上看不到 → 以为"只有战斗里能用"。
                    // 注意是**逐条说明**而不是只丢一串编号：光给编号等于没解释
                    // （Hyberty 2026-11-22：「你连功能都不解释了」）。
                    Console.WriteLine("4.退出  5.使用道具  6.合成  7.饰品栏");
                    if (DebugState.Enabled)
                    {
                        Console.WriteLine("调试指令：");
                        Console.WriteLine("  127 超雄模式   128 全配方   129 拿道具   130 添加状态   131 传送");
                        if (TerminalPlay.SingleKey) Console.WriteLine("S 下移 · 1 加回车下移 · 三位调试编号直接执行");
                    }

                    // 方向提示**不再塞进输入框**（输入框只画 ">"，避免提示与回显叠加导致错位）。
                    // 可走方向已经由 ShowAvailableDirections 写进日志了，这里再写一遍只会每回合刷屏；
                    // 「4 退出」这个提示改由进入地图时的开场白说明（见 RunMainLoop 开头）。

                    // 方向菜单前由主线程保存完整快照，退出钩子只读这份数据。
                    SaveSession.MarkSafe(true);
                    string line;
                    try
                    {
                        line = TerminalPlay.ReadLine(TerminalPlay.InputMode.Map);
                    }
                    finally
                    {
                        SaveSession.MarkSafe(false);
                    }

                    if (line == null)
                    {
                        _inputClosed = true;
                        Console.WriteLine("游戏结束，感谢游玩！");
                        break;
                    }

                    {
                        ClearLog();
                        if (!int.TryParse(line, out int direction))
                        {
                            Console.WriteLine("请输入方向或操作编号。");
                            continue;
                        }
                        if (direction == -1 && canAdvance)
                        {
                            ClearNextLayerRequest();
                            AdvanceLayer(ref map, ref tmg, ref screen);
                            pendingEnter = true;
                            continue;
                        }
                        if (direction == 4)
                        {
                            // 主动退出 = 存档并退出。
                            // 为什么这里能存：方向菜单只在「房间事件全部结算完」之后才出现，
                            // 所以此刻既没有进行中的战斗、也没有半截的房间事件 ——
                            // 战斗中途的状态（敌人列表、本回合盾、回合数）没有任何恢复入口。
                            if (!IsDebugExploration) SaveCurrentProgress(map, tmg);
                            Console.WriteLine("游戏结束，感谢游玩！");
                            break;
                        }

                        // 5/6/7：地图上的「非移动动作」。不做任何一格的计算、也不触发房间事件，
                        // 做完直接回到循环顶部重画（玩家的位置没变，pendingEnter 保持 false）。
                        // 5 走的是**战斗外**那条背包路径（Player.ExplainItemsOutsideBattle）：
                        // 声明了 IOutsideBattleUsable 的一次性道具（镜子）会**真的生效并消耗**，
                        // 其余道具只得到一句「只能在战斗中使用」的解释。
                        if (direction is >= TerminalPlay.QuickStart and < TerminalPlay.QuickStart + 3)
                        {
                            ExplainItemsOutsideBattle(direction - TerminalPlay.QuickStart);
                            continue;
                        }
                        if (direction == 5)
                        {
                            ExplainItemsOutsideBattle();
                            continue;
                        }
                        if (direction == 6)
                        {
                            CraftMenu();
                            continue;
                        }
                        if (direction == 7)
                        {
                            OpenAccessoryMenu();
                            continue;
                        }
                        if (direction == 9)
                        {
                            _tacticalInfoPage++;
                            RefreshTacticalInfo(CurrentEnvironment);
                            continue;
                        }
                        if (direction == 8)
                        {
                            CraftOne();
                            continue;
                        }
                        if (direction == 12)
                        {
                            ChooseMainWeapon();
                            continue;
                        }
                        if (direction == 11 && CurrentRoom is MagicRoom)
                        {
                            EnchantSword();
                            continue;
                        }
                        if (direction == 10)
                        {
                            ShowRoomRecord(screen);
                            if (_inputClosed) break;
                            continue;
                        }
                        // 地图上也能用调试指令（Hyberty要求）：255 开调试、129 拿道具、130 挂 buff、127 超雄、128 全配方。
                        // 与战斗里的 case 用同一套 DebugState 守卫。
                        if (direction == 255)
                        {
                            // 已经开着 debug 时再输 255：提示一句就好，**绝不能落进 Move(255)** ——
                            // `Move` 拿到越界枚举值只会回一句「无效方向！」，看起来像「指令失效了」，
                            // 而战斗菜单里输 255 是明确回「已进入 debug 模式」的，两处口径要对齐。
                            if (!DebugState.Enabled)
                            {
                                DebugState.Enable();
                                Console.WriteLine("已开启调试模式。");
                            }
                            else
                            {
                                Console.WriteLine("调试模式已开启。");
                            }
                            DrawScreen(screen, map, tmg);   // 立刻重画：全图可见要马上生效
                            continue;
                        }
                        if (direction is 127 or 128 or 129 or 130 && DebugState.Enabled)
                        {
                            RunMapDebugCommand(direction);
                            DrawScreen(screen, map, tmg);   // 状态可能变了（STR / 配方 / 道具 / buff），立刻刷新
                            continue;
                        }
                        // 131 = TP（Hyberty 2026-11-22）：把玩家瞬移到地图上任意一间房。
                        // 为什么单独一个分支而不是并进上面那行：它要**读一次输入**（选编号）、
                        // 还会改玩家位置，与「改状态后原地重画」的 127~130 不是一类事。
                        // 逻辑本体在 DebugMenu.TeleportPlayer（与 129/130 同一个位置），这里只转发。
                        // 命中后返回 true，调用方照常 pendingEnter=true —— 目标房的事件会真的触发。
                        if (direction == 131 && DebugState.Enabled)
                        {
                            if (DebugMenu.TeleportPlayer(this, map))
                            {
                                // B（Hyberty 2026-11-22）：落到哪就真的踩上哪。
                                // 交给循环顶部：pendingEnter 会补一次 OnEnter（战斗房就是真开打），
                                // 并且重画 —— 这里不必自己 DrawScreen（画了也会立刻被下一屏覆盖，
                                // 而且此刻 _lastRoomType 还是旧房间，状态框会闪一下错的）。
                                pendingEnter = true;
                                justMoved = true;
                            }
                            continue;       // 取消 / 编号非法：什么都不做，重画回菜单
                        }

                        if (Move((Direction)direction))
                        {
                            pendingEnter = true;
                            justMoved = true;
                        }
                    }
                }
            }
            finally
            {
                tmg.LayerEnvironment?.OnLeaveLayer();
                // 先把「当前对局」注销掉，再还原输出：
                // 顺序反过来的话，Uninstall 期间若恰好触发退出钩子，会拿一局已结束的游戏去存档。
                SaveSession.End();

                // 离开地图时把 Console.Out 还给真实输出，否则主菜单的输出会跑进日志区
                screen.Uninstall();
                _screen = null;
            }

            // 玩家死了就删档：这一局已经结束，留着只会让「继续游戏」把尸体读回来。
            // 注意放在 finally **之后**：死亡时循环是靠 IsAlive 退出的，没走 direction==4 那条存档分支。
            //
            // ⚠️ **先判死亡，再判通关**。反过来的话，第 10 层 Boss 战里双方同归于尽时
            //    GameCleared 和 !IsAlive 会同时成立，于是记成「通关」而不是「死亡」——
            //    玩家明明死了却拿了一次通关解锁。死亡的判定优先级应该更高。
            PlaytestRecorder.Record("RUN_END", new { result = !IsAlive ? "death" : GameCleared ? "clear" : "saved_or_exited", layer = GameProgress.Layer, hp = Hp, escaped = EscapedThroughWindow });
            if (IsDebugExploration)
            {
                Console.WriteLine(!IsAlive ? "调试楼层挑战失败。" : GameCleared ? "调试楼层挑战完成。" : "已退出调试楼层。");
                return;
            }
            if (!IsAlive)
            {
                SaveFile.Delete();

                // 死亡次数记在 **profile** 里（不是 save）：save 这一局已经删了，
                // 但「通关/死亡次数」是跨对局的进度，设计文档第十章要靠它解锁东西。
                // 立刻落盘 —— 这里已经是这一局的终点，之后再没有更合适的保存点。
                Profile.AddDeath();
                Profile.Save();

                Console.WriteLine("这一局结束了。");
            }
            else if (GameCleared)
            {
                // 通关与死亡同样「这一局结束」，所以也删档 —— 区别只是记的是通关次数。
                SaveFile.Delete();
                Profile.AddClear();
                if (Difficulty.Current == GameDifficulty.Hard) Profile.Current.HardCleared = true;
                if (Difficulty.Current == GameDifficulty.Fatal) Profile.Current.FatalCleared = true;
                Profile.Current.PendingHybertyDrops += HybertyRewardCount;
                if (Difficulty.Current == GameDifficulty.Fatal) Profile.Current.PendingNullItems++;
                Profile.Save();
                string[] ending = Difficulty.Current switch
                {
                    GameDifficulty.Fatal => HybertyDialogue.FatalEnding,
                    GameDifficulty.Hard => HybertyDialogue.HardEnding,
                    _ => EscapedThroughWindow ? HybertyDialogue.EscapeEnding : HybertyDialogue.NormalEnding,
                };
                PlaytestRecorder.Record("ENDING", ending);
                HybertyDialogue.Write(ending);
                Console.WriteLine("你通关了！这是第 " + Profile.Clears + " 次通关。");
                Console.WriteLine("按回车返回主菜单。");
                TerminalPlay.ReadLine();
            }
        }

        /// <summary>
        /// 换层时让玩家选下一层的环境（已解锁「可自选下一层地图」时才走这里）。
        /// 菜单里 **0 = 随机**；输入流结束（EOF）也按随机处理 —— 不能因为没输入就把换层卡死。
        ///
        /// 清单来自 <see cref="EnvironmentCatalog"/>，与开局选环境是同一份数据源
        /// （未实现的环境不在里面，否则会得到一张「没有环境」的地图）。
        /// </summary>
        private (string Name, EnvType Type) ChooseNextEnvironment(
            int layer, IReadOnlyList<(string Name, EnvType Type)> catalog)
        {
            Console.WriteLine();
            Console.WriteLine("选择第 " + layer + " 层的环境");
            for (int i = 0; i < catalog.Count; i++)
            {
                Console.WriteLine("  " + (i + 1) + ". " + catalog[i].Name);
            }
            Console.WriteLine("  0. 随机");

            while (true)
            {
                int choice = ReadInt("选择环境");
                if (choice == 0)
                {
                    Console.WriteLine("随机决定。");
                    return EnvironmentCatalog.PickRandom(layer, catalog);
                }
                if (choice > 0 && choice <= catalog.Count)
                {
                    return catalog[choice - 1];
                }
                if (_inputClosed)
                {
                    // 没有输入了：按随机处理，别把换层卡在这里
                    return EnvironmentCatalog.PickRandom(layer, catalog);
                }
                Console.WriteLine("选择无效，请输入 0-" + catalog.Count);
            }
        }

        /// <summary>
        /// 换到下一层：加层数、按新层数派生种子、重建地图与环境、把玩家挪到新图起点、存一次档。
        ///
        /// 为什么集中在这里做（而不是让 <see cref="BossRoom"/> 自己建图）：
        /// 换图要同时动地图、生成器、分栏界面三样东西，它们都在 `RunMainLoop` 手里 ——
        /// 房间只负责「举牌」（<see cref="NextLayerRequested"/>），重建由持有者统一做。
        ///
        /// 三件事的顺序不能换：
        ///   ① 先 <see cref="GameProgress.EnterNextLayer"/>（层数 +1），
        ///      ② 再用 <see cref="GameProgress.LayerSeed"/> 取新种子 —— 反了就会拿上一层的种子建新图。
        /// </summary>
        private void AdvanceLayer(ref Room[][] map, ref IsaacMazeGenerator tmg, ref ConsoleScreen screen, bool restart = false)
        {
            tmg.LayerEnvironment?.OnLeaveLayer();
            if (restart) GameProgress.StartRun(Random.Shared.NextInt64(), GameProgress.RollLastLayer(GameDifficulty.Hard));
            else GameProgress.EnterNextLayer();

            // 环境：默认**随机**；若这一层在「可自选」范围内（第十章第 1/3/5/7 次通关解锁，
            // 见 ProgressUnlocks.CanSelfSelectLayer），则让玩家自己挑 —— 菜单里 0 = 仍然随机。
            // ⚠️ 清单必须按**层数**取（EnvironmentCatalog.ForLayer）：
            //    熔岩瀑布固定第 1 层，第 2 层起永远不再出现（Hyberty裁定 2026-11-01）。
            //    这里若直接用 EnvironmentCatalog.All，自选菜单里就又能选到熔岩瀑布了。
            EnvType current = restart ? EnvType.None : tmg.LayerEnvironment?.Type ?? EnvType.None;
            var catalog = EnvironmentCatalog.ForLayer(GameProgress.Layer, current);
            string envName;
            EnvType nextEnvType;
            if (catalog.Count == 0)
            {
                // 兜底：清单被清空（或所有环境都还没实现）时不能 Random.Shared.Next(0)
                // —— Next(0) 返回 0，紧接着 catalog[0] 会越界。用「无环境」继续，别把换层卡死。
                (envName, nextEnvType) = ("无环境", EnvType.None);
            }
            else if (ProgressUnlocks.CanSelfSelectLayer(GameProgress.Layer))
            {
                (envName, nextEnvType) = ChooseNextEnvironment(GameProgress.Layer, catalog);
            }
            else
            {
                (envName, nextEnvType) = EnvironmentCatalog.PickRandom(GameProgress.Layer, catalog);
            }

            IsaacMazeGenerator newTmg =
                new(GameProgress.MapSizeForLayer(GameProgress.Layer).Rows,
                    GameProgress.MapSizeForLayer(GameProgress.Layer).Cols,
                    nextEnvType, GameProgress.LayerSeed, GameProgress.Layer);
            newTmg.Generate();

            // 分栏界面的尺寸是按地图算的（现在都是 10×10，所以尺寸不变），
            // 但仍然按新图重建一份：screen 内部还记着敌人框 / Buff 框的状态。
            screen.Uninstall();
            LoadingAnimation.PlayCentered($"进入第 {GameProgress.Layer} 层 · {envName}", "正在切换环境", "正在生成地图", "正在初始化房间", "正在准备补给", "正在重建界面");
            map = newTmg.Grid;
            tmg = newTmg;
            screen = CreateScreenFor(tmg);
            screen.Install();
            _screen = screen;

            // 换层重建了 screen，后台重绘要重新挂到新实例上
            // （旧的已经在 Uninstall 里停掉了，不会两条线程同时画）
            screen.StartLiveRefresh(RepaintLiveRegions);

            // 坐标回到新图起点（JoinMap 会把 StartRoom 标记为已到达；
            // 起始房间的 OnEnter 由调用方紧接着的 pendingEnter 触发）。
            JoinMap(map);

            // 换层 = 换了环境，**必须重算派生值**：新环境的 StrModifier（如熔岩瀑布缺水扣 STR）
            // 只在 RecomputeStats 里被读进去，不重算的话新层的环境加成一整层都不生效，
            // 要等到下一场战斗的 OnTurnStart 才补上（ContinueGame 里也是这么做的）。
            RecomputeStats();

            // 普通模式回满生命，困难模式恢复最大生命的 50%。
            // 只显示实际恢复的血量，血满时就是 0。
            double actualHeal = Heal(BaseHp * (Difficulty.IsHard ? 0.5 : 1.0));

            // 存档会话里存的是「当前这一局的玩家 + 地图 + 生成器」，换图后必须重新登记，
            // 否则关窗口时钩子会拿着上一层的图去存档。
            if (!IsDebugExploration) SaveSession.Begin(this, map, tmg);
            PlaytestRecorder.Record("LAYER_START", new { layer = GameProgress.Layer, lastLayer = GameProgress.LastLayer, environment = envName });

            Console.WriteLine();
            Console.WriteLine("===== 第 " + GameProgress.Layer + " 层 · " + envName + " =====");
            Console.WriteLine("你恢复了 " + actualHeal + " 点生命。");
            if (GameProgress.Layer == 2 && !Difficulty.IsHard)
            {
                int choice = ReadInt("阶梯旁还有一份补给。0.跳过  1.药×1  2.水瓶×1  3.木头×3");
                Item supply = choice switch
                {
                    1 => new Medicine(1),
                    2 => new WaterBottle(1),
                    3 => new Wood(3),
                    _ => null
                };
                if (supply != null && IsAlive) AddItem(supply);
            }

            // 不在这里 RefreshStatus()：状态栏首行用的是 _lastRoomType，此刻它还是**上一层**的房间
            // （新图刚重建、还没走 DrawScreen）。主循环紧接着就会 DrawScreen，一并刷对。
            // 提前刷一次只会让新 screen 先画出「当前房间:Boss」，下一轮再改正（闪一下）。

            // 换层要存一次（否则刚打完 Boss 的一层白打），但**不能在这里存**：
            // 新层的起点房还没走 OnEnter，`StartRoom.StartItemsGiven` 仍是 false ——
            // 此刻存档、随后进程被杀，读档会读到一个「开局三选一还没发」的状态，
            // 而读档路径的 pendingEnter 是 false，不会补发，玩家就少了一轮开局道具。
            // 所以只举一个「走完起点房就存」的牌子，由 RunMainLoop 在 OnEnter 之后执行。
            _saveAfterEnter = !IsDebugExploration;
        }

        /// <summary>
        /// 地图上执行调试指令（与战斗菜单里的 127/128/129/130 同一套行为）。
        ///
        /// 为什么抽出来：两个入口（地图方向菜单 / 战斗菜单）都调它，避免两处各写一份。
        /// 守卫在外层（`case ... when DebugState.Enabled` / `if (DebugState.Enabled)`），
        /// 这里只负责执行 —— 所以不重复判开关，否则「为什么按了没反应」会多一个来源。
        ///
        /// 129 / 130 把 <c>this</c> 交给 DebugMenu：逻辑收在那边，本类只做转发
        /// （它自己的注释里写着这条规矩）。131 TP 同理，见 <see cref="DebugMenu.TeleportPlayer"/>。
        /// </summary>
        private void RunMapDebugCommand(int code)
        {
            switch (code)
            {
                case 127:
                    // 时长必须传 Buff.Permanent（-1 哨兵）：传负数会被 Math.Max(turns,0) 夹成 0，
                    // buff 挂上就判定到期、当场被清掉（这个坑在战斗里修过一次）。
                    AddBuff(new SuperMaleBuff(1, Buff.Permanent, true));
                    Console.WriteLine($"超雄模式已开启（永久，跨战斗保留）。当前 STR {Str:G4}");
                    break;
                case 128:
                    UnlockAllRecipes();
                    break;
                case 129:
                    DebugMenu.GiveItems(this);
                    break;
                case 130:
                    DebugMenu.AddBuffTo(this);
                    break;
            }
        }

        /// <summary>
        /// 存档当前进度。只在**活着、且不在战斗中**时调用（调用点是方向菜单的「4 退出」）。
        ///
        /// 这里只做「采集 + 写入」两件事，具体怎么采集在 <see cref="SaveCollector"/>，
        /// 怎么落盘在 <see cref="SaveFile"/> —— 本方法不认识 JSON、也不认识文件路径。
        /// </summary>
        private void SaveCurrentProgress(Room[][] map, IsaacMazeGenerator tmg)
        {
            if (IsDebugExploration || !IsAlive || map == null)
            {
                return;
            }

            SaveData data = SaveCollector.Capture(this, map, tmg);
            if (SaveFile.Save(data))
            {
                Console.WriteLine("已保存当前进度，下次可以从主菜单「继续游戏」。");
            }
            // 失败时 SaveFile 已经打印了原因，这里不重复刷屏
        }
    }
}
