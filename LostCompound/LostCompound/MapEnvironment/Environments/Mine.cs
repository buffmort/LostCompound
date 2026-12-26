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
    public override string DescribeStatus() => "矿洞：在有矿脉的房间使用镐子。";
    public override string DescribeTacticalInfo(LostCompound.Tools.Players.Player player) =>
        player.CurrentRoom?.HasOreVein == true ? "发现矿脉。打开背包，使用镐子开采。" : "这里没有矿脉，去其他房间找找吧。";
    public override EmptyRoomEvent RollEmptyRoomEvent() =>
        new() { Message = "这里是矿道。找到矿脉后，用镐子开采。" };

    public override Dictionary<string, int> SaveState()
    {
        var state = base.SaveState();
        state["entryOfferResolved"] = EntryOfferResolved ? 1 : 0;
        return state;
    }

    public override void LoadState(IReadOnlyDictionary<string, int> state)
    {
        base.LoadState(state);
        EntryOfferResolved = state.TryGetValue("entryOfferResolved", out int resolved) && resolved == 1;
    }
}
