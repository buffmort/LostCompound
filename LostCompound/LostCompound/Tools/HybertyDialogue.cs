namespace LostCompound.Tools;

/// <summary>Hyberty 的剧情台词。可直接修改下方文字及行数。</summary>
internal static class HybertyDialogue
{
    internal const string Encounter = "Hyberty：又有人走到这里了。";
    internal const string WindowHint = "这里的墙壁破败不堪，尤其是旁边的窗户。";
    internal const string PickaxeHint = "背包里的镐子微微震动。窗框上的裂缝正对着你。";
    internal const string WindowEscape = "你一镐砸穿窗框，翻出了房间。";
    internal const string RetryHint = "墙上刻着：带上镐子，窗框有裂缝。";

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
