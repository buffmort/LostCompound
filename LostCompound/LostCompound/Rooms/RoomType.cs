// 作者：Hyberty
// 联系方式：3455714242@qq.com

namespace LostCompound.Rooms
{
    // 成员名改为 PascalCase；声明顺序与原来保持一致，从而各成员的整数值不变。
    // Treasure 追加在末尾，不影响已有成员的数值。
    public enum RoomType
    {
        Start, Blank, Fight, Empty, Craft, Boss, Treasure, Magic
    }

    internal static class RoomTypeExtensions
    {
        internal static string DisplayName(this RoomType type) => type switch
        {
            RoomType.Start => "起点",
            RoomType.Blank => "空地",
            RoomType.Fight => "战斗房",
            RoomType.Empty => "空房",
            RoomType.Craft => "合成房",
            RoomType.Magic => "魔法房",
            RoomType.Boss => "首领房",
            RoomType.Treasure => "宝箱房",
            _ => type.ToString(),
        };
    }
}
