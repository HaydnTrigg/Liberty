namespace Liberty.Game.Common;

[global::System.Flags]
public enum ControlExclusion : uint
{
    None = 0,
    Behavior = 0x1,
    Reserved = 0x2,
    Player = 0x4,
    All = Behavior | Reserved | Player,
}
