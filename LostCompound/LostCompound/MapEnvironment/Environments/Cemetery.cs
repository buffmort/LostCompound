// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items.Consumables;
using LostCompound.Tools;

namespace LostCompound.MapEnvironment.Environments;

public sealed class Cemetery() : Environment(EnvType.Cemetery)
{
    private int _fear = 20;
    public override double StrModifier => _fear * 0.1;
    public override bool IsFatalToPlayer => _fear > 100;
    public override string FatalMessage => "恐惧超过了 100，你再也走不出墓地了。";

    public override void OnBattleTurn(bool hotRoom) => ChangeFear(DifficultyValues.CemeteryFearPerTurn);
    internal void OnPlayerAttacked() => ChangeFear(DifficultyValues.CemeteryFearPerAttack);
    internal void OnPlayerAttack() => ChangeFear(-DifficultyValues.CemeteryFearPerAttack);
    internal void OnUndamagedTurn() => ChangeFear(-DifficultyValues.CemeteryCalmPerTurn);

    private void ChangeFear(int amount) => _fear = Math.Max(0, _fear + amount);

    public override string DescribeStatus() => $"墓地恐惧：{_fear}/100 · 力量 +{StrModifier:F1}";
    public override string DescribeTacticalInfo(LostCompound.Tools.Players.Player player) =>
        DescribeStatus() + "\n恐惧超过 100 时死亡";
    public override Dictionary<string, int> SaveState() => new() { ["fear"] = _fear };

    public override void LoadState(IReadOnlyDictionary<string, int> state)
    {
        if (state.TryGetValue("fear", out int fear)) _fear = Math.Clamp(fear, 0, 101);
    }

    public override EmptyRoomEvent RollEmptyRoomEvent() =>
        Random.Shared.NextDouble() < 0.5
            ? new EmptyRoomEvent { Items = [new WhitePhosphorus(1)] }
            : new EmptyRoomEvent { Message = "你找了一圈，什么也没发现。" };
}
