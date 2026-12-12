namespace Liberty.Game.Content.MissionScripts;

public sealed class ActionType
{
    public string? Name { get; init; }

    public global::System.Func<MissionBase?, TriggerAction?>? Create { get; init; }
}
