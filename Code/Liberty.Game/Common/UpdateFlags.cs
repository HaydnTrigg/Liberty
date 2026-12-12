namespace Liberty.Game.Common;

[global::System.Flags]
public enum UpdateFlags : uint
{
    Default = 0,

    NoDynamics = 0x1,

    NoScanner = 0x4,

    NoBehavior = 0x8,

    NoActions = 0x10,

    NoCountermeasureAi = 0x20,

    Dumb = NoDynamics | NoScanner | NoBehavior | NoActions | NoCountermeasureAi,
}
