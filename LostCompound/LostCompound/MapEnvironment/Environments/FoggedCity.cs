// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools;
using LostCompound.Items.Consumables;

namespace LostCompound.MapEnvironment.Environments;

public sealed class FoggedCity() : Environment(EnvType.FoggedCity)
{
    public override double MonsterHealthMultiplier => 1.0;
    public override double IncomingDamageMultiplier => DifficultyValues.FoggedCityDamageMultiplier;
    public override int ExtraActionsPerTurn => 1;

    public override void OnBattleTurn(bool hotRoom) { }

    public override EmptyRoomEvent RollEmptyRoomEvent() =>
        Random.Shared.NextDouble() < DifficultyValues.CityCoffeeChance
            ? new EmptyRoomEvent { Items = [new Coffee(1)] }
            : new EmptyRoomEvent { Message = "你搜了一圈，没找到东西。" };

    public override string DescribeStatus() => $"雾都城市：每回合多一次行动，受到伤害 +{IncomingDamageMultiplier - 1:P0}";
    public override string DescribeTacticalInfo(LostCompound.Tools.Players.Player player) =>
        $"额外行动：{ExtraActionsPerTurn} 次\n受伤增加：{IncomingDamageMultiplier - 1:P0}";
}
