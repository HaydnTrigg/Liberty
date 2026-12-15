namespace Liberty.Game.Common.Ai;

public enum DockStep
{
    Inactive,

    Goto,

    EntryPoint,

    Request,

    AwaitingAnswer,

    EntryHardpoint,

    Approach,

    Spline,

    Docking,

    InLane,

    Retry,

    Done,

    Failed,
}
