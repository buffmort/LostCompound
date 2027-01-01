namespace LostCompound.Tools;

/// <summary>Hyberty 的剧情台词。可直接修改下方文字及行数。</summary>
internal static class HybertyDialogue
{
    internal const string Encounter = "Hyberty：这回你先出手吧。";

    internal const double ExplorationChance = 0.25;
    internal const int LineDelayMs = 1000;

    internal static readonly string[] Introduction =
    [
        "???：嘘，先别动。",
        "你：怎么了？你是谁？",
        "???：……还好，只有你一个。",
        "Hyberty：我叫 Hyberty。你也在找出口吗？",
    ];

    // 第 2–15 次按顺序播放，熟悉之后只循环短招呼。
    private static readonly string[] Reunions =
    [
        // 第 2–10 次
        "Hi，又见到你了。",
        "你好呀，你还在找东西吗？",
        "又碰上了。那边好走吗？",
        "嗨，你这回打算往哪儿走？",
        "来啦。捡到什么好东西没？",
        "哎，你也走这边啊。",
        "早啊……现在算早上吗？",
        "我刚还在猜你会从哪扇门进来。",
        "我就知道你会来。",
        // 第 11–15 次
        "来啦？",
        "又见面了。",
        "嘿。",
        "这边！",
        "嗨。",
    ];

    private static readonly string[] FamiliarGreetings =
    [
        "o/",
        "你好",
        "哟",
        "早",
        "嘿",
        "在呢",
        "嗯？",
        "来了",
        "又是你",
        "走吧",
    ];

    internal static string[] Greeting(int completed)
    {
        if (completed == 0) return Introduction;
        int index = completed - 1;
        string greeting = index < Reunions.Length
            ? Reunions[index]
            : FamiliarGreetings[(index - Reunions.Length) % FamiliarGreetings.Length];
        return [$"Hyberty：{greeting}"];
    }

    internal static string[] Recall(Save.ProfileData memory)
    {
        bool fresh(int id) => memory.SeenHybertyConversations.Add(id);
        if (memory.SameKillerDeaths >= 3 && memory.LastKiller == Monsters.MonsterType.SandBurial && fresh(18))
            return [
                "Hyberty：手伸一下。",
                "你：干嘛？",
                "Hyberty：……嗯，还有沙子。",
                "你：你怎么知道我又去沙漠了？",
                "Hyberty：前两回你也没洗干净。"
            ];
        if (memory.SameKillerDeaths >= 2 && memory.LastKiller == Monsters.MonsterType.DirectorCui && fresh(19))
            return [
                "Hyberty：又是他？",
                "你：我还没说是谁呢。",
                "Hyberty：你刚见我就喊了声老师好。",
                "你：……有吗？",
                "Hyberty：有。上回也是。"
            ];
        if (memory.Clears > 0 && fresh(20))
            return [
                "Hyberty：你怎么又回来了？",
                "你：回来看看。",
                "Hyberty：这儿有什么好看的？",
                "你：看看你啊。",
                "Hyberty：……哦。",
                "Hyberty：那你多待会儿呗。"
            ];
        if (memory.SameKillerDeaths >= 2 && memory.LastKiller is not
            (null or Monsters.MonsterType.SandBurial or Monsters.MonsterType.DirectorCui) && fresh(21))
            return [
                "Hyberty：这回换条路走吧。",
                "你：上回你也是这么说的。",
                "Hyberty：对啊。你听了吗？"
            ];
        if (memory.Deaths == 1 && memory.Clears == 0 && fresh(22))
            return [
                "Hyberty：哎，等一下。",
                "你：怎么了？",
                "Hyberty：没事。刚才隔得远，没敢认。",
                "你：才多久啊，就不认识我了？",
                "Hyberty：……我以为见不到你了。"
            ];
        return null;
    }

    internal const int FoggedCityTopicId = 17;
    internal static readonly string[] FoggedCityTopic =
    [
        "你：说起来，我怎么从来没在雾都见过你？",
        "Hyberty：我不去那儿。",
        "你：因为那边的雾？",
        "Hyberty：……你去过恒水中学吗？",
        "Hyberty：我都出来这么久了，有时候一睁眼，还以为自己趴在那张课桌上。",
        "Hyberty：光是想起来我就恶心。",
        "你：那要是出口就在那儿呢？",
        "Hyberty：那我就不出去了。",
    ];

    // ID 用于档案去重，修改文字时保持 ID 不变。
    internal static readonly (int Id, int EarliestLayer, int LatestLayer, string[] Lines)[] Exploration =
    [
        (1, 1, 3, ["你：玻璃罐有用吗？", "Hyberty：有啊，做个水瓶。碰上岩浆怪就往它身上泼。"]),
        (2, 1, 3, ["你：你来这儿多久了？", "Hyberty：刚来的时候，我每天都在墙上划一道。", "你：后来呢？", "Hyberty：墙没了。"]),
        (3, 1, 3, ["你：你怎么知道那儿有个宝箱？", "Hyberty：我在那儿摔过一跤。", "你：就记住了？", "Hyberty：摔了三回。"]),
        (4, 1, 3, ["Hyberty：等一下。", "你：怎么了？", "Hyberty：刚才那扇门是往左开的吧？", "你：右边啊。", "Hyberty：哦，又换了。"]),
        (5, 4, 7, ["Hyberty：你平时也玩这种游戏吗？", "你：哪种？", "Hyberty：死了就得从头来的那种。"]),
        (6, 4, 7, ["Hyberty：你那边天黑了吗？", "你：我这边？", "Hyberty：……我是说，你进来的时候。"]),
        (7, 4, 7, ["你：你一个人在这儿都干嘛？", "Hyberty：猜门后面有什么。", "你：猜对了呢？", "Hyberty：就去猜下一扇。"]),
        (8, 4, 7, ["Hyberty：歇会儿吧。", "你：我还走得动。", "Hyberty：我走不动了。"]),
        (9, 4, 7, ["你：这条路是不是走过了？", "Hyberty：嗯。你看，墙上还有你的手印。", "你：那你怎么不早说？", "Hyberty：我以为你想回来看看。"]),
        (10, 4, 7, ["Hyberty：你见过龙吗？", "你：你见过？", "Hyberty：嗯。", "你：长什么样？", "Hyberty：没看清。我跑得快。"]),
        (11, 8, int.MaxValue, ["你：出去的时候，你走前面呗。", "Hyberty：为什么？", "你：我有点怕。", "Hyberty：才不要。"]),
        (12, 8, int.MaxValue, ["Hyberty：前面那段路，我闭着眼都能走。", "你：那你闭上试试。", "Hyberty：……你先走。"]),
        (13, 8, int.MaxValue, ["你：出去以后，你最想干什么？", "Hyberty：听听街上的声音。", "你：就这？", "Hyberty：嗯。这里没有声音。"]),
        (14, 8, int.MaxValue, ["Hyberty：你现在开门都不问我了。", "你：问你什么？", "Hyberty：这扇能开吗？", "你：那这扇能开吗？", "Hyberty：能啊。"]),
        (15, 8, int.MaxValue, ["你：你怎么突然不说话了？", "Hyberty：我在想，等会儿见了你该说什么。", "你：咱俩不是正聊着吗？", "Hyberty：嗯。"]),
        (16, 8, int.MaxValue, ["Hyberty：出去以后，你还会回来吗？", "你：你还在这儿吗？", "Hyberty：我在。"]),
    ];

    internal static readonly string[] FinalLayer =
    [
        "Hyberty：再往前，就剩最后一扇门了。",
        "你：你不走了？",
        "Hyberty：有件事得当面跟你说。一会见。",
    ];

    internal static readonly string[] FirstEncounter =
    [
        "你：Hyberty？",
        "Hyberty：是我。",
        "你：你怎么在这儿？",
        "Hyberty：想从这里出去的话，还得过我这一关。",
        "Hyberty：准备好了吗？",
    ];

    internal static readonly string[] RetryEncounter =
    [
        "Hyberty：我就知道你会回来。",
        "Hyberty：这回打算怎么出去？",
    ];
    internal const string WindowHint = "窗框裂开了一道缝。要是有把镐子，或许能砸开它。";
    internal const string PickaxeHint = "窗框上有道裂缝。打开背包，选镐子试试。";
    internal const string WindowCracked = "窗框松动了！下回合再用一次镐子，趁它还没合上。";
    internal const string WindowWait = "镐头卡住了，得等到下回合才能再撬。";
    internal const string WindowEscape = "你一镐砸开窗框，翻了出去。";
    internal const string RetryHint = "墙上刻着一行小字：带上镐子，往窗框的裂缝里砸。";
    internal const string FloodedCavernInventoryFull = "我给你留了个热硫罐。背包满了，腾个位置再来拿吧。";

    internal static string FloodedCavernGift(int turns) =>
        $"这里涨水很快。我给你留了个热硫罐，能堵住出水口 {turns} 回合。……留到碰见涨潮者再砸吧。";

    internal static readonly string[] RepairedWindow =
    [
        "Hyberty：嗯？你还记得那个窗户啊。",
        "Hyberty：上次你走后，我顺手把它修好了。",
        "Hyberty：这次应该能打得久一点了。",
        "镐子完好。你震得手臂发麻，下回合无法行动。",
    ];

    internal static readonly string[] EscapeEnding =
    [
        "—— 结局：窗外 ——",
        "Hyberty：哎，等等！",
        "你回过头。Hyberty 扶着窗框，探出半个身子。",
        "Hyberty：外面……冷吗？",
        "Hyberty：下次来陪我玩，跟我说说外面什么样吧。",
    ];

    internal static readonly string[] NormalEnding =
    [
        "—— 结局：再见 ——",
        "Hyberty：这次是你赢了。",
        "Hyberty：刚才那招，我还真没想好怎么接。",
        "Hyberty：下次再打一场？",
    ];

    internal static readonly string[] HardEnding =
    [
        "—— 结局：循环 ——",
        "Hyberty：你看，门又开了。",
        "Hyberty：我试过把这里关掉。",
        "Hyberty：可我一睁眼，又是这扇门。",
        "Hyberty：这回门后面会是你吗？",
    ];

    internal static readonly string[] FatalTransition =
    [
        "Hyberty：你看，房间又换位置了。",
        "Hyberty：这回我可要认真打了。",
        "输入 -1，进入困难阶段。",
    ];

    internal static readonly string[] FatalEnding =
    [
        "—— 第9223372036857745807 ——",
        "Hyberty：以前到了这里，我总会忘掉点什么。",
        "Hyberty：这次……我还记得你。",
        "光标闪了几下。",
        "Hyberty：谢谢你陪我玩。",
        "Hyberty：你还在吗？",
    ];

    internal static void Write(IEnumerable<string> lines)
    {
        foreach (string line in lines) WriteLine(line);
    }

    internal static void WriteLine(string line)
    {
        Console.WriteLine(line);
        if (!UI.TerminalPlay.Enabled) BattleDelay.Dialogue(LineDelayMs);
    }
}
