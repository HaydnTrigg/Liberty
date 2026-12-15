namespace Liberty.Game.Content.Missions;

public static class NavPathState
{
    public static readonly ObjectiveState Current = new() { Kind = ObjectiveKind.Step };

    public static readonly ObjectiveState Next = new() { Kind = ObjectiveKind.Hidden };

    public static readonly ObjectiveState NewPath = new() { Kind = ObjectiveKind.Step, Queued = true, Logged = true };

    public static readonly ObjectiveState Arrived = new() { Kind = ObjectiveKind.Step, Queued = true };

    public static readonly ObjectiveState First = new() { Kind = ObjectiveKind.Listed };
}
