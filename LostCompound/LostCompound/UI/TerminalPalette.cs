using System.Text.RegularExpressions;

namespace LostCompound.UI;

/// <summary>终端显示的配色规则，只在绘制时插入 ANSI 颜色，不修改游戏文本。</summary>
internal static partial class TerminalPalette
{
    private static bool Plain => TerminalPlay.Enabled || Console.IsOutputRedirected || !Save.Profile.Current.Settings.Highlight;
    internal enum Tone { Default, Damage, Defense, Recovery, Loot, Warning, Debuff, Accent, White, Rule, Muted, Life, Critical, Offense }

    private static string Code(Tone tone) => tone switch
    {
        Tone.Life => "38;2;235;91;99",
        Tone.Critical => "1;38;2;255;70;70",
        Tone.Damage => "38;2;244;136;127",
        Tone.Debuff => "38;2;206;155;245",
        Tone.Offense => "38;2;247;164;97",
        Tone.Defense => "38;2;116;183;255",
        Tone.Accent => "38;2;121;207;194",
        Tone.Recovery => "38;2;151;207;166",
        Tone.Loot or Tone.Warning => "38;2;225;190;126",
        Tone.White => "38;2;229;229;229",
        Tone.Muted => "38;2;161;161;161",
        Tone.Rule => "38;2;79;79;79",
        _ => "39"
    };

    internal static void MenuHeading(string title, string detail)
    {
        Console.WriteLine($"\n  {Paint(title, Tone.White)}    {Paint(detail, Tone.Muted)}");
        int width = TerminalPlay.Interactive ? Math.Clamp(Console.WindowWidth - 5, 1, 48) : 48;
        Console.WriteLine("  " + Paint(new string('─', width), Tone.Rule));
    }

    internal static void MenuRow(int key, string label, bool primary = false, string value = null)
    {
        string prefix = Paint($"[{key}]".PadRight(6), primary ? Tone.Accent : Tone.Muted);
        string suffix = value == null ? "" : new string(' ', Math.Max(2, 18 - ConsoleScreen.DisplayWidth(label)))
            + Paint(value, value == "关闭" ? Tone.Muted : Tone.Accent);
        Console.WriteLine("  " + prefix + label + suffix);
    }

    internal static string Paint(string text, Tone tone)
    {
        if (tone == Tone.Default || string.IsNullOrEmpty(text) || Plain)
            return text;
        return PaintAnsi(text, tone);
    }

    private static string PaintAnsi(string text, Tone tone)
    {
        if (tone == Tone.Default || text.Length == 0) return text;
        string reset = tone == Tone.Critical ? "\u001b[22;39m" : "\u001b[39m";
        return $"\u001b[{Code(tone)}m{text}{reset}";
    }

    internal static string Log(string source, int start, int length)
    {
        if (length == 0 || Plain)
            return source.Substring(start, length);

        if (source.StartsWith("> ", StringComparison.Ordinal))
            return Selected(source.Substring(start, length));
        return ColorLogSlice(source, start, length);
    }

    internal static string Selected(string text) => Plain ? text : $"\u001b[7m{text}\u001b[27m";

    internal static string EnemyBar(string text)
    {
        int bar = text.IndexOf('━');
        if (bar < 0 || Plain) return text;
        int end = text.IndexOf('─', bar);
        if (end < 0) end = text.Length;
        return text[..bar] + Paint(text[bar..end], Tone.Life) + Paint(text[end..], Tone.Rule);
    }

    // 用完整原文识别数值，再裁到可见行，避免换行后丢失语义。
    private static string ColorLogSlice(string source, int start, int length)
    {
        int end = start + length;
        if (source.StartsWith("Hyberty：", StringComparison.Ordinal) ||
            source.StartsWith("Hyberty 的留言", StringComparison.Ordinal))
            return source.Substring(start, length);
        int cursor = start;
        System.Text.StringBuilder result = null;
        foreach (Match match in Highlights().Matches(source))
        {
            Group value = match.Groups["value"];
            int from = Math.Max(start, value.Index);
            int to = Math.Min(end, value.Index + value.Length);
            if (from >= to) continue;
            Tone tone = match.Groups["offense"].Success ? Tone.Offense
                : match.Groups["shield"].Success ? Tone.Defense
                : match.Groups["heal"].Success ? Tone.Recovery
                : match.Groups["loot"].Success ? Tone.Loot
                : match.Groups["cursor"].Success ? Tone.Accent
                : match.Groups["status"].Success ? Tone.Debuff
                : match.Groups["warning"].Success ? Tone.Warning
                : Tone.Damage;
            result ??= new();
            result.Append(source, cursor, from - cursor);
            result.Append(PaintAnsi(source[from..to], tone));
            cursor = to;
        }
        return result == null ? source.Substring(start, length)
            : result.Append(source, cursor, end - cursor).ToString();
    }

    private const string Number = @"(?<value>[+−-]?\d+(?:\.\d+)?%?)";
    [GeneratedRegex(
        @"(?<offense>STR|ATK)\s*[:：]?\s*" + Number +
        @"|(?<shield>护盾挡下|护盾吸收|减免|DEF|护盾|格挡|防御|盾|防)\s*[:：]?\s*" + Number +
        @"|(?<shield>" + Number + @")\s*(?:点)?(?:护盾|盾|格挡)" +
        @"|(?<heal>恢复|回复|治疗|回血|回)\s*[:：]?\s*" + Number +
        @"|(?<heal>(?<value>可击杀))" +
        @"|(?<loot>获得(?:了)?\s+)(?<value>[^，。\n]+?)(?=\s+[x×]\d+)" +
        @"|(?<cursor>^(?<value>>)(?= )|(?<value>\[(?:[CQFGERWASDMN]|空格|\d+)\]))" +
        @"|(?<status>锐化|易伤|流血|中毒|锈蚀)\s*" + Number +
        @"|(?<warning>(?<value>背包已满|材料不足|高温房间|告急|致死))" +
        @"|(?<value>你死了|死亡|处决)" +
        @"|(?:普攻|打|预计掉血|扣除|扣|损失|受到|伤害)\s*[:：]?\s*" + Number +
        @"|" + Number + @"(?=\s*点(?:流血|碱中毒|机制|反弹)?伤害)" +
        @"|(?<value>[−-]\d+(?:\.\d+)?)(?= HP)")]
    private static partial Regex Highlights();

    internal static string Box(string title, string text)
    {
        if (string.IsNullOrWhiteSpace(text) || Plain) return text;
        if (title == "地图")
            return MapSymbol().Replace(text, m => Paint(m.Value, m.Value switch
            {
                "*" => Tone.Accent,
                "B" or "F" => Tone.Damage,
                "T" => Tone.Loot,
                "M" => Tone.Debuff,
                "C" => Tone.Recovery,
                "+" or "-" or "|" => Tone.Muted,
                _ => Tone.White
            }));
        if (title == "状态" && Health().Match(text) is { Success: true } hp)
        {
            var current = hp.Groups[1];
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            bool low = double.Parse(current.Value, culture) <= double.Parse(hp.Groups[2].Value, culture) * 0.3;
            var color = low ? Tone.Critical : Tone.Life;
            var rest = text[(current.Index + current.Length)..];
            rest = ColorLogSlice(rest, 0, rest.Length);
            rest = BarRuns().Replace(rest, run => run.Value[0] switch
            {
                '█' => $"\u001b[{Code(Tone.Defense)};{Code(color).Replace("38;", "48;")}m{new string('▀', run.Length)}\u001b[22;39;49m",
                '▀' => PaintAnsi(run.Value, Tone.Defense),
                '─' => PaintAnsi(run.Value, Tone.Rule),
                _ => PaintAnsi(run.Value, color)
            });
            return text[..current.Index] + PaintAnsi(current.Value, color) + rest;
        }
        if (title is "状态" or "敌人" || title.StartsWith("信息", StringComparison.Ordinal))
            return ColorLogSlice(text, 0, text.Length);
        return text;
    }

    [GeneratedRegex("█+|▀+|▄+|━+|─+")]
    private static partial Regex BarRuns();

    internal static string Buff(string text, Tone tone)
    {
        if (Plain || tone == Tone.Default) return text;
        return BuffValue().Replace(text, m => PaintAnsi(m.Value, tone));
    }

    [GeneratedRegex(@"^(?:血量|HP)[: ]+(\d+(?:\.\d+)?)/(\d+(?:\.\d+)?)")]
    private static partial Regex Health();

    [GeneratedRegex(@"[+−-]?\d+(?:\.\d+)?(?:E[+-]?\d+)?%?|永久")]
    private static partial Regex BuffValue();

    [GeneratedRegex(@"[\*BFTECSM+|?-]")]
    private static partial Regex MapSymbol();
}
