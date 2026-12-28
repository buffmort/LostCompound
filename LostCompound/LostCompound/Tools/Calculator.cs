// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Tools
{
    public static class Calculator
    {
        public static double CalculateAttack(double str, double atk) => 2 + str * Math.Sqrt(atk);

        /// <summary>先按难度扣除 DEF 减免，最低 1 点。玩家另有 50% 减伤上限。</summary>
        public static double ApplyDefense(double def, double dmg) =>
            Math.Max(dmg - DifficultyValues.DefCoefficient * def, 1);
    }
}
