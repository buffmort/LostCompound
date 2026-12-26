namespace LostCompound.Tools;

/// <summary>Hyberty 的剧情台词。可直接修改下方文字及行数。</summary>
internal static class HybertyDialogue
{
    internal const string Encounter = "Hyberty：这回你先出手吧。";

    internal const double ExplorationChance = 0.25;
    internal const int LineDelayMs = 700;

    internal static readonly string[] Introduction =
    [
        "???：嘘，先别动。",
        "你：怎么了？",
        "???：我听听……好，只有你一个。",
        "???：我叫 Hyberty。你也在找出口吗？",
    ];

    // ID 用于存档，修改文字时保持 ID 不变。
    internal static readonly (int Id, int EarliestLayer, int LatestLayer, string[] Lines)[] Exploration =
    [
        (1, 1, 3, ["你：玻璃罐能用来干什么？", "Hyberty：做个水瓶吧。碰上岩浆怪，往它身上一泼。"]),
        (2, 1, 3, ["你：你找了多久？", "Hyberty：刚来的时候，我还在墙上划过道儿。", "你：后来呢？", "Hyberty：后来连那面墙都找不到了。"]),
        (3, 1, 3, ["你：你怎么知道宝箱都放在哪儿？", "Hyberty：我以前走得急，老被它们绊倒。"]),
        (4, 1, 3, ["Hyberty：等一下。", "你：怎么了？", "Hyberty：没事，刚才那扇门，我记得是往左开的。"]),
        (5, 4, 7, ["Hyberty：你平时也玩这种游戏吗？", "你：哪种？", "Hyberty：走错一步，就得从头再来的那种。"]),
        (6, 4, 7, ["Hyberty：你那边天黑了吗？", "你：你那边？", "Hyberty：……我想问，你进来的时候天黑了吗？"]),
        (7, 4, 7, ["你：一个人在这儿，你都干些什么？", "Hyberty：猜下一扇门后面有什么。", "你：猜对了呢？", "Hyberty：以前没人知道。现在可以跟你显摆了。"]),
        (8, 4, 7, ["Hyberty：歇会儿吧。", "你：你也累了？", "Hyberty：我想听听你刚才没讲完的事。"]),
        (9, 4, 7, ["你：这条路咱们是不是走过了？", "Hyberty：你看，墙上还有你刚才蹭掉的那块灰。", "你：那你怎么不早说？", "Hyberty：我以为你想回来看看。"]),
        (10, 4, 7, ["Hyberty：刚才我说到哪儿了？", "你：说到你第一次见到龙。", "Hyberty：你还记得啊。"]),
        (11, 8, int.MaxValue, ["你：出去的时候，你走前面。", "Hyberty：为什么？", "你：这一路都是你带的。", "Hyberty：最后几步，你自己走吧。"]),
        (12, 8, int.MaxValue, ["Hyberty：前面那段路，我闭着眼都能走。", "你：那你闭上试试。", "Hyberty：……还是看着你走吧。"]),
        (13, 8, int.MaxValue, ["你：出去以后，你最想干什么？", "Hyberty：听听街上的声音。", "你：就这？", "Hyberty：嗯。这里一安静，我就只能听见自己的声音。"]),
        (14, 8, int.MaxValue, ["Hyberty：你还记得刚进来那会儿吗？", "你：怎么了？", "Hyberty：那时候你每开一扇门，都要先问我一声。"]),
        (15, 8, int.MaxValue, ["你：你怎么突然不说话了？", "Hyberty：我在想，等会儿见了面，第一句该说什么。"]),
        (16, 8, int.MaxValue, ["Hyberty：要是出去以后还能回来，你会来吗？", "你：你也会在这儿？", "Hyberty：我在。"]),
    ];

    internal static readonly string[] FinalLayer =
    [
        "Hyberty：再往前，就剩最后一扇门了。",
        "你：你怎么停下了？",
        "Hyberty：有件事得当面跟你说。我在门里等你。",
    ];

    internal static readonly string[] FirstEncounter =
    [
        "你：Hyberty？",
        "Hyberty：是我。",
        "你：你站那儿干什么？",
        "Hyberty：不过，想从这里出去的话，还得过我这一关。",
        "Hyberty：准备好了吗？",
    ];

    internal static readonly string[] RetryEncounter =
    [
        "Hyberty：我就知道你会回来。",
        "Hyberty：这次想好怎么出去了？",
    ];
    internal const string WindowHint = "窗框裂开了一道缝。要是有把镐子，或许能砸开它。";
    internal const string PickaxeHint = "窗框上有道裂缝。打开背包，选镐子试试。";
    internal const string WindowEscape = "你一镐砸开窗框，翻了出去。";
    internal const string RetryHint = "墙上刻着一行小字：带上镐子，往窗框的裂缝里砸。";
    internal const string FloodedCavernInventoryFull = "我给你留了份热硫。背包满了，腾个位置再来拿吧。";

    internal static string FloodedCavernGift(int turns) =>
        $"水快漫上来了。打起来就用热硫，选个敌人，能堵住出水口 {turns} 回合。趁热用，放久了就没了。";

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
        "Hyberty：……你等等！",
        "你回过头。Hyberty 扶着窗框，探出半个身子。",
        "Hyberty：外面……冷吗？",
        "Hyberty：下次再来陪我玩吧。到时候，你跟我说说外面是什么样。",
    ];

    internal static readonly string[] NormalEnding =
    [
        "—— 结局：再见 ——",
        "Hyberty：这次是你赢了。",
        "Hyberty：你刚才那一招，我得好好想想怎么接。",
        "Hyberty：下次见面，再打一场吧。",
    ];

    internal static readonly string[] HardEnding =
    [
        "—— 结局：循环 ——",
        "Hyberty：你听，门又开了。",
        "Hyberty：我试过把这里关掉。每次一睁眼，还是这扇门。",
        "Hyberty：这回我倒想看看，门后面是不是你。",
    ];

    internal static readonly string[] FatalTransition =
    [
        "Hyberty：听见了吗？房间又在挪地方了。",
        "Hyberty：这回我可要认真打了。",
        "输入 -1，进入困难阶段。",
    ];

    internal static readonly string[] FatalEnding =
    [
        "—— 结局：9223372036857745807 ——",
        "Hyberty：以前到了这里，我总会忘掉点什么。",
        "Hyberty：这次……我还记得你。",
        "房间里静了下来。光标闪了几下。",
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
        if (!UI.TerminalPlay.Enabled) BattleDelay.Tick(LineDelayMs);
    }
}
