namespace LostCompound.Tools;

/// <summary>Hyberty 的剧情台词。可直接修改下方文字及行数。</summary>
internal static class HybertyDialogue
{
    internal const string Encounter = "Hyberty：你来了。准备好了吗？";

    internal const double ExplorationChance = 0.25;

    internal static readonly string[] Introduction =
    [
        "Hyberty：嗯？你也是刚进来的？",
        "你：这里是什么地方？",
        "Hyberty：说来话长。先找点能用的东西吧。",
        "Hyberty：对了，我叫 Hyberty。",
    ];

    // ID 用于存档，修改文字时保持 ID 不变。
    internal static readonly (int Id, int EarliestLayer, int LatestLayer, string[] Lines)[] Exploration =
    [
        (1, 1, 3, ["Hyberty：找到吃的了吗？", "你：这里似乎只有药和一些奇怪的材料。", "Hyberty：能用上的就先留着吧。"]),
        (2, 1, 3, ["Hyberty：你也在找出口？", "你：当然。你呢？", "Hyberty：嗯。我找了挺久的。"]),
        (3, 1, 3, ["你：你怎么知道这些房间的用途？", "Hyberty：以前来过几次。"]),
        (4, 1, 3, ["Hyberty：小心那些门。", "你：门后有什么？", "Hyberty：每次都不太一样。"]),
        (5, 4, 7, ["Hyberty：你以前玩过这种游戏吗？", "你：这里真的只是个游戏吗？", "Hyberty：……应该算是吧。"]),
        (6, 4, 7, ["Hyberty：你那边现在是什么时候？", "你：这里看不见天，我也不知道。", "Hyberty：也是。"]),
        (7, 4, 7, ["你：你一个人待了多久？", "Hyberty：记不太清了。", "Hyberty：不过今天倒是过得挺快。"]),
        (8, 4, 7, ["Hyberty：累了吗？", "你：有一点。", "Hyberty：那就歇一会儿，门又不会跑。"]),
        (9, 4, 7, ["你：这里的房间好像一直在变。", "Hyberty：嗯。有些东西却一直没变。"]),
        (10, 4, 7, ["Hyberty：难得有人愿意听我说这些。", "你：反正路还很长。", "Hyberty：也是。"]),
        (11, 8, int.MaxValue, ["你：如果找到出口，我们就能一起离开了吧？", "Hyberty：……希望如此。"]),
        (12, 8, int.MaxValue, ["Hyberty：再往前走就快到了。", "你：你以前来过这儿？", "Hyberty：嗯。后面的路，我很熟。"]),
        (13, 8, int.MaxValue, ["你：出去之后你想做什么？", "Hyberty：我还没想过这个问题。"]),
        (14, 8, int.MaxValue, ["Hyberty：这一路，辛苦了。", "你：还没到终点呢。", "Hyberty：说得也是。"]),
        (15, 8, int.MaxValue, ["你：你看起来不太高兴。", "Hyberty：没有。只是觉得时间过得有点快。"]),
        (16, 8, int.MaxValue, ["Hyberty：如果之后还有机会，你会回来吗？", "你：等我们先出去再说吧。", "Hyberty：好。"]),
    ];

    internal static readonly string[] FinalLayer =
    [
        "Hyberty：前面就是最后一扇门了。",
        "你：你不一起走吗？",
        "Hyberty：……先进去吧。我在里面等你。",
    ];

    internal static readonly string[] FirstEncounter =
    [
        "你：Hyberty？",
        "Hyberty：……你真的走到这里了啊。",
        "Hyberty：我本来还想和你多说几句话的。",
        "Hyberty：不过，想从这里出去的话，还得过我这一关。",
        "Hyberty：准备好了吗？",
    ];

    internal static readonly string[] RetryEncounter =
    [
        "Hyberty：你又来了啊。",
        "Hyberty：这次，小心一点。",
    ];
    internal const string WindowHint = "这里的墙壁破败不堪，尤其是旁边的窗户。";
    internal const string PickaxeHint = "背包里的镐子微微震动。窗框上的裂缝正对着你。";
    internal const string WindowEscape = "你一镐砸穿窗框，翻出了房间。";
    internal const string RetryHint = "墙上刻着：带上镐子，窗框有裂缝。";

    internal static readonly string[] RepairedWindow =
    [
        "Hyberty：嗯？你还记得那个窗户啊。",
        "Hyberty：上次你走后，我顺手把它修好了。",
        "Hyberty：这次应该能打得久一点了。",
        "你白费了力气，下回合无法行动。",
    ];

    internal static readonly string[] EscapeEnding =
    [
        "—— 结局：窗外 ——",
        "Hyberty：原来……还有窗户。",
        "Hyberty：我在这里走了这么多遍，从来没有想到过那里。",
        "窗外传来冷风。你回头看了一眼，房间仍亮着灯。",
        "Hyberty：下次……还能来陪我玩一会儿吗？",
    ];

    internal static readonly string[] NormalEnding =
    [
        "—— 结局：再见 ——",
        "Hyberty：这次是你赢了。",
        "Hyberty：等一下，我还得把这些房间收拾好。",
        "Hyberty：下一次，我们再来。",
    ];

    internal static readonly string[] HardEnding =
    [
        "—— 结局：循环 ——",
        "Hyberty：我试过关闭这个地方。很多次。",
        "Hyberty：每次结束，都是另一次开始。",
        "Hyberty：不过现在，我有点期待下一次了。",
    ];

    internal static readonly string[] FatalTransition =
    [
        "Hyberty：这才是第一轮。",
        "Hyberty：现在，让我看看你还能走多远。",
        "输入 -1 进入困难阶段。",
    ];

    internal static readonly string[] FatalEnding =
    [
        "—— 结局：9223372036857745807 ——",
        "Hyberty：我记不清已经来过这里多少次了。",
        "Hyberty：可是这一次，我记得你。",
        "房间安静下来。屏幕上的光标依然闪烁。",
        "Hyberty：谢谢你陪我玩。",
        "Hyberty：……还来吗？",
    ];

    internal static void Write(IEnumerable<string> lines)
    {
        foreach (string line in lines) Console.WriteLine(line);
    }
}
