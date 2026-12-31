using System.Text.RegularExpressions;

namespace LostCompound.UI;

/// <summary>终端显示的配色规则，只在绘制时插入 ANSI 颜色，不修改游戏文本。</summary>
internal static partial class TerminalPalette
{
    internal enum Tone { Default, Damage, Defense, Recovery, Loot, Warning, Debuff, Accent, White }

    private static string Code(Tone tone) => tone switch
    {
        Tone.Damage => "91",
        Tone.Defense => "94",
        Tone.Recovery => "92",
        Tone.Loot => "93",
        Tone.Warning => "33",
        Tone.Debuff => "95",
        Tone.Accent => "96",
        Tone.White => "97",
        _ => "39"
    };

    internal static string Paint(string text, Tone tone)
    {
        if (tone == Tone.Default || string.IsNullOrEmpty(text) || TerminalPlay.Enabled || Console.IsOutputRedirected)
            return text;
        return PaintAnsi(text, tone);
    }

    private static string PaintAnsi(string text, Tone tone) =>
        tone == Tone.Default || text.Length == 0 ? text : $"\u001b[{Code(tone)}m{text}\u001b[39m";

    internal static string Log(string source, int start, int length)
    {
        if (length == 0 || TerminalPlay.Enabled || Console.IsOutputRedirected)
            return source.Substring(start, length);

        return ColorLogSlice(source, start, length);
    }

    // 整条日志决定主色，减免明细只在其与当前显示行重叠的范围内变蓝。
    private static string ColorLogSlice(string source, int start, int length)
    {
        Tone tone = LogTone(source);
        if (tone != Tone.Damage) return PaintAnsi(source.Substring(start, length), tone);

        int end = start + length;
        int cursor = start;
        var result = new System.Text.StringBuilder();
        foreach (Match detail in DefenseDetail().Matches(source))
        {
            int from = Math.Max(start, detail.Index);
            int to = Math.Min(end, detail.Index + detail.Length);
            if (from >= to) continue;
            result.Append(PaintAnsi(source[cursor..from], Tone.Damage));
            result.Append(PaintAnsi(source[from..to], Tone.Defense));
            cursor = to;
        }
        result.Append(PaintAnsi(source[cursor..end], Tone.Damage));
        return result.ToString();
    }

    private static Tone LogTone(string text)
    {
        if (text.StartsWith("普攻 [") && text.EndsWith("可击杀")) return Tone.Recovery;
        if (text.StartsWith("▶ ")) return Tone.Accent;
        if (Has(text, "护盾全部挡下", "挡下了攻击", "挡下了伤害", "挡下了这次攻击", "完全挡下", "护盾完全吸收", "碘片挡下", "免疫伤害", "共 0.0 点伤害"))
            return Tone.Defense;

        if (DamageText().IsMatch(text)) return Tone.Damage;
        if (Has(text, "护盾", "格挡", "抵挡", "挡下", "减免", "防御增加", "架起防御")) return Tone.Defense;
        if (Has(text, "背包已满", "丢弃", "告急", "逼近极限", "枯竭", "无法", "没有这个", "材料不足", "输入无效", "请选择", "高温房间"))
            return Tone.Warning;
        if (Has(text, "死亡", "你死了", "处决", "死了。")) return Tone.Damage;
        if (Has(text, "回复", "恢复", "回满", "治疗", "净化", "解锁", "获得了增益")) return Tone.Recovery;
        if (Has(text, "中了 ", "开始流血", "击晕", "回合无法行动", "负面状态", "缺氧", "锈蚀", "污染")) return Tone.Debuff;
        if (Has(text, "获得 ", "获得了", "装备 ", "卸下 ", "掉落", "合成成功")) return Tone.Loot;
        if (text.StartsWith("=====") || text.StartsWith("Hyberty：") || text.StartsWith("Hyberty 的留言") || Has(text, "首领现身", "通关", "战斗结束"))
            return Tone.Accent;

        return Tone.Default;
    }

    internal static string Box(string title, string text)
    {
        if (string.IsNullOrWhiteSpace(text) || TerminalPlay.Enabled || Console.IsOutputRedirected) return text;
        if (title == "地图")
            return MapSymbol().Replace(text, m => Paint(m.Value, m.Value switch
            {
                "*" => Tone.Accent,
                "B" => Tone.Debuff,
                "F" => Tone.Damage,
                "T" => Tone.Loot,
                "C" => Tone.Recovery,
                "S" => Tone.Accent,
                _ => Tone.White
            }));
        if (title == "状态")
        {
            if (text.StartsWith("血量:") && (text.Contains('█') || text.EndsWith("----------")))
                return Paint(text, text.Count(c => c == '█') <= 3 ? Tone.Damage : Tone.Recovery);
            return StatusDefense().Replace(text, m => Paint(m.Value, Tone.Defense));
        }
        if (title == "敌人")
        {
            int intent = text.IndexOf(" - ", StringComparison.Ordinal);
            string stats = intent < 0 ? text : text[..intent];
            stats = EnemyShield().Replace(stats, m => Paint(m.Value, Tone.Defense));
            if (intent < 0) return stats;
            string action = text[(intent + 3)..];
            Tone tone = Has(action, "盾", "格挡", "防御") ? Tone.Defense
                : Has(action, "恢复", "净化", "治疗") ? Tone.Recovery
                : Has(action, "流血", "跳过", "污染", "燃烧", "debuff") ? Tone.Debuff
                : Has(action, "打", "攻击", "处决", "扣除", "伤害") ? Tone.Damage : Tone.Default;
            return stats + " - " + Paint(action, tone);
        }
        if (title.StartsWith("信息", StringComparison.Ordinal))
        {
            if (Has(text, "高温", "恐惧", "致死", "死亡", "辐射", "逼近", "水位")) return Paint(text, Tone.Warning);
            if (Has(text, "水量", "水瓶", "堵住")) return Paint(text, Tone.Defense);
        }
        return text;
    }

    private static bool Has(string text, params string[] terms) => terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"[-\d.]+\s*点(?:流血|碱中毒|机制|反弹)?伤害|扣(?:除)?\s*[-\d.]+\s*点(?:血|生命)|损失\s*[-\d.]+\s*点(?:血|生命)|辐射：你受到|生命扣除")]
    private static partial Regex DamageText();

    [GeneratedRegex(@"DEF\s*[-\d.]+\s*减免\s*[-\d.]+|护盾挡下\s*[-\d.]+|护盾(?:吸收|减免)\s*[-\d.]+")]
    private static partial Regex DefenseDetail();

    [GeneratedRegex(@"(?:DEF|防御|护盾|盾):\s*[-\d.]+")]
    private static partial Regex StatusDefense();

    [GeneratedRegex(@"盾\s*[-\d.]+")]
    private static partial Regex EnemyShield();

    [GeneratedRegex(@"[\*BFTECS]")]
    private static partial Regex MapSymbol();
}
