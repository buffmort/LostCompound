using LostCompound.Tools.Players;

namespace LostCompound.Tools;

/// <summary>提供信息栏的实时文本，每行一条；调用方负责分页与绘制。</summary>
public interface ITacticalInfoProvider
{
    string DescribeTacticalInfo(Player player);
}
