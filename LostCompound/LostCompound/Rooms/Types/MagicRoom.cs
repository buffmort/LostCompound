using LostCompound.Tools.Players;

namespace LostCompound.Rooms.Types;

public sealed class MagicRoom(MapEnvironment.Environment environment) : Room(RoomType.Magic, environment)
{
    public override void OnEnter(Player p)
    {
        IsCleaned = true;
        Console.WriteLine("台面上刻着一道剑形的凹槽。你可以在这里给剑附魔。");
    }
}
