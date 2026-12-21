// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Tools.Players;

namespace LostCompound.MapEnvironment.Environments;

public sealed class Mine() : Environment(EnvType.Mine)
{
    internal bool EntryOfferResolved { get; set; }

    public override bool CanMine(Player player) => player.CurrentRoom?.HasOreVein == true;
    public override void ConsumeOreVein(Player player) => player.CurrentRoom?.ConsumeOreVein();
    public override void OnBattleTurn(bool hotRoom) { }
    public override string DescribeStatus() => "矿洞：在有矿脉的矿道使用镐子。";
    public override string DescribeTacticalInfo(LostCompound.Tools.Players.Player player) =>
        (player.CurrentRoom?.HasOreVein == true ? "当前房间有矿脉" : "当前房间无矿脉") + "\n可使用镐子采矿";
    public override EmptyRoomEvent RollEmptyRoomEvent() =>
        new() { Message = "这里是矿道。带上镐子就能开采。" };

    public override Dictionary<string, int> SaveState() => new() { ["entryOfferResolved"] = EntryOfferResolved ? 1 : 0 };
    public override void LoadState(IReadOnlyDictionary<string, int> state)
    {
        EntryOfferResolved = state.TryGetValue("entryOfferResolved", out int resolved) && resolved == 1;
    }
}
