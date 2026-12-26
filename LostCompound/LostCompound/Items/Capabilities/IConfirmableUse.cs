using LostCompound.Tools.Players;

namespace LostCompound.Items.Capabilities;

public interface IConfirmableUse
{
    string ConfirmationMessage(Player player);
}
