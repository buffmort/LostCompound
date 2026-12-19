// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items;

namespace LostCompound.Items.Capabilities
{
    public interface IChangeable
    {
        bool ShouldRemove();
        Item Become();
    }
}
