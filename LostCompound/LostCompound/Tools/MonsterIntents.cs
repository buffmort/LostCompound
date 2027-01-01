// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Monsters;
using LostCompound.Monsters.Capabilities;
using LostCompound.Tools.Players;

namespace LostCompound.Tools
{
    /// <summary>
    /// **怪物意图的编排者**：每回合开局把全体怪物的意图摇一遍。
    ///
    /// 为什么单独一个类，而不是在 Tools.RunBattle 里 `foreach (m in monsters) m.PlanIntent(p)`：
    ///   · 战斗循环的职责是「推进流程」，不该知道「意图怎么摇、什么时候摇、要不要摇」。
    ///     写在循环里的话，以后加「先攻排序」「意图锁定」「某些怪不参与摇」这类规则，
    ///     全都要往那个已经很长的循环里塞 if。
    ///   · 抽出来之后，循环里只剩一句 `intents.BeginRound(p)`，
    ///     规则的增删都改这一个文件，不动流程。
    ///
    /// 时机：必须在**玩家行动之前**（否则意图没法用于决策），
    /// 且必须在**环境推进之后**（缺水扣 STR 会改伤害，先推进再摇才准）。
    /// </summary>
    public sealed class MonsterIntents
    {
        private readonly IReadOnlyList<Monster> _monsters;
        private readonly Dictionary<Monster, double> _peakHp = new();

        internal (string Name, double Hp, double Peak)[] HealthRows()
        {
            // 召唤物和中途成长的敌人按本场已见的最高生命绘制。
            return _monsters.Where(m => m is { IsAlive: true }).Select(m =>
            {
                double peak = Math.Max(m.Hp, _peakHp.GetValueOrDefault(m));
                _peakHp[m] = peak;
                return (m.Name, m.Hp, peak);
            }).ToArray();
        }

        /// <summary>
        /// 本场战斗的存活怪物（只读快照）。
        /// 给「站在战场外面却要读怪物」的东西用 —— 目前是 `RadioactiveArea` 读秒针虫。
        /// 拿不到 (null) 的意思就是「现在没在打」，那边的加速自然也就不生效。
        /// </summary>
        public IReadOnlyList<Monster> Monsters => _monsters;

        public MonsterIntents(IReadOnlyList<Monster> monsters)        {
            _monsters = monsters ?? [];
        }

        /// <summary>
        /// 新一轮开始：给所有活着的怪物摇出本回合意图。
        /// 死掉的跳过 —— 它们的意图没人看，摇了也只是浪费一次随机数。
        /// </summary>
        public void BeginRound(Player p)
        {
            for (int i = 0; i < _monsters.Count; i++)
            {
                Monster m = _monsters[i];
                if (m == null || !m.IsAlive) continue;
                m.PlanIntent(p);
            }
        }

        /// <summary>
        /// 把当前意图拍成「敌人框里显示的那几行」。
        ///
        /// 放在这里而不是 Player.UI：显示格式（`名字(血) - 意图`）属于「意图」这件事，
        /// 界面只负责把字符串画进框里。以后想改成分行显示、加颜色、加图标，
        /// 都只改这一个方法。
        /// </summary>
        public List<string> FormatLines(Player p, int maxRows, int width = int.MaxValue)
        {
            List<string> lines = [];
            double shield = p.Shield;
            int shown = 0;
            int targetIndex = 0;
            bool table = width != int.MaxValue && !UI.TerminalPlay.Enabled;
            bool preview = Save.Profile.Current.Settings.DamagePreview;
            Monster swallowed = null;

            for (int i = 0; i < _monsters.Count && shown < maxRows; i++)
            {
                Monster m = _monsters[i];
                if (m == null || !m.IsAlive) continue;

                string line = "[" + i + "] " + m.ToString().TrimEnd();

                // 护盾：> 0 才显示。
                // 为什么必须显示（Hyberty 2026-11-22）：盾是「这一刀会不会被吃掉」的唯一线索，
                // 而 Monster.ToString() 只给「名字(血)」。显示护盾方便玩家判断能否补刀。
                // 放在名字后面而不是意图后面：护盾是**怪自己现在的状态**，
                // 与「这回合要干什么」是两回事，混进意图尾巴会被误读成「打 10 并加 5 盾」。
                if (m.Shield > 0) line += " 盾 " + m.Shield.ToString("F1");

                // 空串 = 这只怪还没接意图，就不加尾巴（不留一个孤零零的破折号）
                bool eaten = m == swallowed;
                if (m is Monsters.Boss.SandBurial { SkipTurn: 0, Prey: { } prey }) swallowed = prey;
                string intent = eaten ? "将被吞噬" : m.SkipTurn > 0 ? "跳过" : m.IntentText(p);
                if (!eaten && preview && m.SkipTurn <= 0 && m.PreviewStrike(p) is { Hits: > 0 } strike)
                {
                    double loss = p.PreviewHpLoss(strike, ref shield);
                    string estimate = table ? $"→扣{loss:0.#}" : $" → 预计掉血 {loss:0.#}";
                    int suffix = intent.IndexOf(" + ", StringComparison.Ordinal);
                    if (suffix < 0) suffix = intent.IndexOf(" · ", StringComparison.Ordinal);
                    intent = suffix < 0 ? intent + estimate : intent.Insert(suffix, estimate);
                    if (!table && UI.ConsoleScreen.DisplayWidth(line + " - " + intent) > width)
                    {
                        intent = intent.Replace(estimate, $"→扣{loss:0.#}").Replace("打 ", "打");
                        if (UI.ConsoleScreen.DisplayWidth(line + " - " + intent) > width)
                            intent = $"扣{loss:0.#} " + m.IntentText(p);
                    }
                }
                if (table)
                {
                    bool targetable = m is not ICannotBeTargeted;
                    string index = targetable ? $"[{targetIndex++}]" : "[-]";
                    string stats = $"{index} {m.Name} {m.Hp:0.#}HP";
                    if (width >= 56)
                        stats = $"{index} {m.Name}{new string(' ', Math.Max(1, 12 - UI.ConsoleScreen.DisplayWidth(m.Name)))}{m.Hp,5:0.#} HP";
                    if (m.Shield > 0) stats += $" 盾{m.Shield:0.#}";
                    string hit = "";
                    if (preview && targetable)
                    {
                        double damage = p.PreviewAttack(m);
                        hit = damage >= m.Hp ? "可击杀" : width >= 60 ? $"我方普攻 {damage,5:0.#}" : $"普攻 {damage:0.#}";
                    }
                    if (UI.ConsoleScreen.DisplayWidth(stats + intent + hit) + 3 > width)
                        intent = intent.Replace("打 ", "打").Replace(" + ", "+").Replace(" · ", "·");
                    if (intent.Length > 0 && UI.ConsoleScreen.DisplayWidth(stats + intent + hit) + 8 <= width)
                        intent = "意图 " + intent;
                    int space = width - 1 - UI.ConsoleScreen.DisplayWidth(stats + intent + hit);
                    int gap = Math.Clamp((width >= 56 ? 28 : 20) - UI.ConsoleScreen.DisplayWidth(stats), 1, Math.Max(1, space - 1));
                    line = stats + new string(' ', gap) + intent;
                    if (hit.Length > 0) line += new string(' ', Math.Clamp(space - gap, 1, 6)) + hit;
                    if (space < 2)
                    {
                        line = stats;
                        string details = intent + (hit.Length > 0 ? "  " + hit : "");
                        if (UI.ConsoleScreen.DisplayWidth(details) <= width)
                        {
                            lines.Add(line);
                            line = details.TrimStart();
                        }
                        else line += " " + details;
                    }
                }
                else if (!string.IsNullOrEmpty(intent)) line += " - " + intent;

                lines.Add(line);
                shown++;
            }

            return lines;
        }
    }
}
