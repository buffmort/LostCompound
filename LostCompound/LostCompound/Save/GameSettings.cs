namespace LostCompound.Save;

public enum DisplaySpeed { Normal, Fast, Instant, Slow }

public sealed class GameSettings
{
    public DisplaySpeed BattleSpeed { get; set; }
    public DisplaySpeed DialogueSpeed { get; set; }
    public bool DamagePreview { get; set; } = true;
    public bool Highlight { get; set; } = true;
    public bool ShowQuickSlots { get; set; } = true;
    public bool SingleKey { get; set; } = true;

    internal int Delay(int milliseconds, bool dialogue) =>
        (dialogue ? DialogueSpeed : BattleSpeed) switch
        {
            DisplaySpeed.Slow => milliseconds * 2,
            DisplaySpeed.Fast => milliseconds / 2,
            DisplaySpeed.Instant => 0,
            _ => milliseconds
        };
}
