namespace Liberty.Game.Common;

public readonly record struct ControlExclusion(bool Behavior, bool Scripted, bool Player)
{
    public static ControlExclusion All => new(true, true, true);

    public static ControlExclusion None => default;

    public bool Any => Behavior || Scripted || Player;
}
