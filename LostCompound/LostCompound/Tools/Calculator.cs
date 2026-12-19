// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Tools
{
    public static class Calculator
    {
        public static double CalculateAttack(double str, double atk) => 2 + str * Math.Sqrt(atk);

        /// <summary>
        /// 普通模式的 DEF 减免系数（设计文档 7.2：RealDmg = Basic - 0.5（困难 1）× def）。
        ///
        /// ⚠️ 别再直接用这个常量：它只是**普通档的取值**，留着是为了让「0.5 这个数是什么」
        ///    在这个文件里还能被搜到。真正的取值在 <see cref="DifficultyValues.DefCoefficient"/>，
        ///    困难模式下是 1.0。
        /// </summary>
        public const double DefCoefficient = 0.5;

        /// <summary>
        /// 伤害过 DEF 减免：<c>RealDmg = max(dmg - 系数 × def, 1)</c>。
        ///
        /// 系数按难度取（普通 0.5 / 困难 1.0），见 <see cref="DifficultyValues.DefCoefficient"/>。
        ///
        /// 「最低取 1」是设计文档 7.2 的硬规则，与系数无关 —— 换成 0.5 之后这一条**仍然生效**，
        /// 只是更难被夹到（0.5 × def 的减免量本来就小）。Hyberty 的例外（到最低时反造成
        /// 玩家最大生命值 5%）属于 Hyberty 战自己的规则，不在本方法里。
        /// </summary>
        public static double ApplyDefense(double def, double dmg) =>
            Math.Max(dmg - DifficultyValues.DefCoefficient * def, 1);
    }
}
